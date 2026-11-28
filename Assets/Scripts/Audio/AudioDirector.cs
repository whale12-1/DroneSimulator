using UnityEngine;

/// <summary>
/// Единый событийный маппинг боя: слушает GameEvents и проигрывает нужный cue
/// через AudioService. Геймплейные скрипты не держат AudioClip — только события.
///
/// Живёт на корне AudioService (DontDestroyOnLoad), создаётся в AudioService.Awake.
/// </summary>
public class AudioDirector : MonoBehaviour
{
    private SoundLibrary library;

    // Счётчики для проверки в Play Mode / отладки: показывают, что события дошли,
    // даже если у cue ещё нет сэмплов (тогда звук просто не играет).
    public int ModuleHitCount { get; private set; }
    public int ModuleBreakCount { get; private set; }
    public int AmmoDetonationCount { get; private set; }
    public int DroneSwitchCount { get; private set; }
    public string LastEvent { get; private set; } = "none";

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
    }

    private void OnDisable()
    {
        GameEvents.ModuleHit -= HandleModuleHit;
        GameEvents.ModuleDestroyed -= HandleModuleDestroyed;
        GameEvents.AmmoDetonation -= HandleAmmoDetonation;
        GameEvents.DroneSwitched -= HandleDroneSwitched;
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
