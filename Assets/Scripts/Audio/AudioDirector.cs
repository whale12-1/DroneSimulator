using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Единый событийный маппинг боя: слушает GameEvents и проигрывает нужный cue
/// через AudioService. Геймплейные скрипты не держат AudioClip — только события.
///
/// Живёт на корне AudioService (DontDestroyOnLoad), создаётся в AudioService.Awake.
/// </summary>
public class AudioDirector : MonoBehaviour
{
    private const string ForestScene = "FirstMission(Forest)";
    private const string TrainingScene = "PreparingDemo";
    private const string BunkerScene = "Bunker(main)";
    private const float AmbienceFade = 2f;

    // Дальние взрывы в бункере: «где-то наверху идёт бой», поэтому интервал
    // случайный и с ощутимой паузой — иначе звук превращается в метроном.
    private const float BunkerExplosionMinDelay = 18f;
    private const float BunkerExplosionMaxDelay = 45f;

    private SoundLibrary library;

    private AudioLoop ambienceLoop;
    private string ambienceSceneName;
    private DroneManager droneManager;
    private Coroutine bunkerExplosionRoutine;

    // Счётчики для проверки в Play Mode / отладки: показывают, что события дошли,
    // даже если у cue ещё нет сэмплов (тогда звук просто не играет).
    public int ModuleHitCount { get; private set; }
    public int ModuleBreakCount { get; private set; }
    public int AmmoDetonationCount { get; private set; }
    public int DroneSwitchCount { get; private set; }
    public int BunkerExplosionCount { get; private set; }
    public string LastEvent { get; private set; } = "none";
    public string AmbienceScene => ambienceSceneName;

    public void Initialize()
    {
        library = SoundLibrary.LoadDefault();
    }

    private void OnEnable()
    {
        GameEvents.ModuleHit += HandleModuleHit;
        GameEvents.ModuleDestroyed += HandleModuleDestroyed;
        GameEvents.AmmoDetonation += HandleAmmoDetonation;
        GameEvents.DroneSwitched += HandleDroneSwitched;
        GameEvents.DroneExploded += HandleDroneExploded;
        GameEvents.RadioMessage += HandleRadioMessage;
        GameEvents.TrainingChapterStarted += HandleTrainingChapterStarted;
        GameEvents.TrainingCompleted += HandleTrainingCompleted;

        GameStateMachine.StateChanged += HandleStateChanged;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TrainingGate.OnGatePassed += HandleGatePassed;
    }

    private void OnDisable()
    {
        GameEvents.ModuleHit -= HandleModuleHit;
        GameEvents.ModuleDestroyed -= HandleModuleDestroyed;
        GameEvents.AmmoDetonation -= HandleAmmoDetonation;
        GameEvents.DroneSwitched -= HandleDroneSwitched;
        GameEvents.DroneExploded -= HandleDroneExploded;
        GameEvents.RadioMessage -= HandleRadioMessage;
        GameEvents.TrainingChapterStarted -= HandleTrainingChapterStarted;
        GameEvents.TrainingCompleted -= HandleTrainingCompleted;

        GameStateMachine.StateChanged -= HandleStateChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        TrainingGate.OnGatePassed -= HandleGatePassed;

        UnbindDroneManager();
        StopBunkerExplosions();
        StopAmbience(0f);
    }

    private void HandleModuleHit(VehicleModule module, float damage, Vector3 point, bool isSplash)
    {
        ModuleHitCount++;

        if (module == null) return;

        LastEvent = module.IsJetDeflector ? "ModuleHit:Cage" : "ModuleHit:Armor";

        VehicleAudioSet set = ResolveSet(module.transform);
        if (set == null) return;

        // Мангал/решётка звучит иначе, чем броня — это ключевая механика миссии.
        AudioCue cue = module.IsJetDeflector ? set.hitCage : set.hitArmor;
        Play3D(cue, point != Vector3.zero ? point : module.transform.position);
    }

    private void HandleModuleDestroyed(VehicleModule module)
    {
        ModuleBreakCount++;

        if (module == null) return;

        LastEvent = "ModuleDestroyed:" + module.moduleType;

        VehicleAudioSet set = ResolveSet(module.transform);
        if (set == null) return;

        Play3D(set.moduleBreak, module.transform.position);
    }

    private void HandleAmmoDetonation(VehicleHealth vehicle, Vector3 point)
    {
        AmmoDetonationCount++;

        if (vehicle == null) return;

        LastEvent = "AmmoDetonation";

        VehicleAudioSet set = ResolveSet(vehicle.transform);
        if (set == null) return;

        Vector3 position = point != Vector3.zero ? point : vehicle.transform.position + Vector3.up * 1.2f;
        Play3D(set.ammoDetonation, position);
    }

    private void HandleDroneSwitched(GameObject drone)
    {
        DroneSwitchCount++;
        LastEvent = "DroneSwitched";

        if (library == null) library = SoundLibrary.LoadDefault();
        if (library == null || library.RadioSwitch == null) return;

        AudioService service = AudioService.Instance;
        if (service != null) service.Play2D(library.RadioSwitch);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyAmbience(scene.name);
        RestartBunkerExplosions(scene.name);
        BindDroneManager();
    }

    private void HandleStateChanged(GameState previous, GameState next)
    {
        if (next != GameState.Debrief) return;
        if (MissionContext.LastResult == MissionResult.None) return;

        LastEvent = "Debrief:" + MissionContext.LastResult;

        AudioCue cue = MissionContext.LastResult == MissionResult.Success
            ? (library != null ? library.MissionSuccess : null)
            : (library != null ? library.MissionFail : null);

        Play2D(cue);
    }

    private void HandleDroneExploded(Vector3 position, MonoBehaviour drone)
    {
        LastEvent = "DroneExploded";
        Play2D(library != null ? library.DroneLost : null);
    }

    private void HandleRadioMessage()
    {
        LastEvent = "RadioMessage";
        Play2D(library != null ? library.RadioBeep : null);
    }

    private void HandleTrainingChapterStarted()
    {
        LastEvent = "TrainingChapter";
        Play2D(library != null ? library.ChapterStart : null);
    }

    private void HandleTrainingCompleted()
    {
        LastEvent = "TrainingComplete";
        Play2D(library != null ? library.TrainingComplete : null);
    }

    private void HandleGatePassed(TrainingGate gate)
    {
        if (gate == null) return;

        LastEvent = "RingPass";
        Play3D(library != null ? library.RingPass : null, gate.transform.position);
    }

    private void HandleOutOfBoundsStarted()
    {
        LastEvent = "OutOfBounds:Start";
        Play2D(library != null ? library.SignalLost : null);
    }

    private void HandleOutOfBoundsEnded()
    {
        LastEvent = "OutOfBounds:End";
        Play2D(library != null ? library.SignalRestored : null);
    }

    // ------------------------------------------------------------ Эмбиент

    private void ApplyAmbience(string sceneName)
    {
        AudioCue cue = ResolveAmbienceCue(sceneName);
        LastEvent = "Ambience:" + (cue != null ? cue.name : "none");

        // Нужный эмбиент уже играет — не перезапускаем и не плодим голоса.
        if (ambienceLoop != null && ambienceLoop.IsPlaying && ambienceSceneName == sceneName && ambienceLoop.Cue == cue)
            return;

        StopAmbience(AmbienceFade);
        ambienceSceneName = sceneName;

        // Пустой cue (например, BunkerHum без сэмпла) — это не «играть что было»,
        // а тишина: предыдущий эмбиент уже погашен выше.
        if (cue == null || !cue.HasClips) return;

        AudioService service = AudioService.Instance;
        if (service == null) return;

        // follow = null: 2D-эмбиент живёт на сервисе до явного Stop/fade.
        ambienceLoop = service.StartLoop(cue, null, AmbienceFade);
    }

    private AudioCue ResolveAmbienceCue(string sceneName)
    {
        if (library == null) library = SoundLibrary.LoadDefault();
        if (library == null) return null;

        if (sceneName == ForestScene || sceneName == TrainingScene) return library.ForestWind;
        if (sceneName == BunkerScene) return library.BunkerHum;

        // MainMenu / Boot / прочие — тишина (выход из игры плавно гасит луп).
        return null;
    }

    private void StopAmbience(float fadeOut)
    {
        if (ambienceLoop == null) return;

        ambienceLoop.Stop(fadeOut);
        ambienceLoop = null;
    }

    // ------------------------------------------------------------ Дальние взрывы в бункере

    /// <summary>
    /// Запускает «фоновый бой» только в бункере и только если у cue есть сэмплы.
    /// На любой другой сцене таймер снимается — никаких «взрывов в лесу».
    /// </summary>
    private void RestartBunkerExplosions(string sceneName)
    {
        StopBunkerExplosions();

        if (sceneName != BunkerScene) return;
        if (library == null) library = SoundLibrary.LoadDefault();
        if (library == null) return;

        AudioCue cue = library.BunkerDistantExplosion;
        if (cue == null || !cue.HasClips) return;

        bunkerExplosionRoutine = StartCoroutine(BunkerExplosionRoutine(cue));
    }

    private void StopBunkerExplosions()
    {
        if (bunkerExplosionRoutine == null) return;

        StopCoroutine(bunkerExplosionRoutine);
        bunkerExplosionRoutine = null;
    }

    private IEnumerator BunkerExplosionRoutine(AudioCue cue)
    {
        while (true)
        {
            float delay = Random.Range(BunkerExplosionMinDelay, BunkerExplosionMaxDelay);
            float waited = 0f;

            while (waited < delay)
            {
                // Пауза игры останавливает и таймер, и сам звук: незачем
                // «отстреливать» взрывы, пока игрок читает меню паузы.
                if (!AudioListener.pause) waited += Time.unscaledDeltaTime;
                yield return null;
            }

            // Cue могли отвязать в инспекторе прямо в Play Mode — тихо выходим.
            if (cue == null || !cue.HasClips) yield break;
            if (AudioListener.pause) continue;

            BunkerExplosionCount++;
            LastEvent = "BunkerDistantExplosion";
            Play2D(cue);
        }
    }

    // ------------------------------------------------------------ Границы полигона

    private void BindDroneManager()
    {
        UnbindDroneManager();

        droneManager = FindAnyObjectByType<DroneManager>();
        if (droneManager == null) return;

        droneManager.OutOfBoundsStarted += HandleOutOfBoundsStarted;
        droneManager.OutOfBoundsEnded += HandleOutOfBoundsEnded;
    }

    private void UnbindDroneManager()
    {
        if (droneManager == null) return;

        droneManager.OutOfBoundsStarted -= HandleOutOfBoundsStarted;
        droneManager.OutOfBoundsEnded -= HandleOutOfBoundsEnded;
        droneManager = null;
    }

    private static void Play2D(AudioCue cue)
    {
        if (cue == null || !cue.HasClips) return;

        AudioService service = AudioService.Instance;
        if (service != null) service.Play2D(cue);
    }

    private static VehicleAudioSet ResolveSet(Transform target)
    {
        if (target == null) return null;

        VehicleAudioController controller = target.GetComponentInParent<VehicleAudioController>();
        return controller != null ? controller.AudioSet : null;
    }

    private static void Play3D(AudioCue cue, Vector3 position)
    {
        if (cue == null || !cue.HasClips) return;

        AudioService service = AudioService.Instance;
        if (service != null) service.Play3D(cue, position);
    }
}
