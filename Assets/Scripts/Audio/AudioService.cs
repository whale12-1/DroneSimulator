using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Единая точка воспроизведения звука в игре (singleton, DontDestroyOnLoad).
///
/// Что даёт сервис:
/// • пул AudioSource для одноразовых звуков (2D и 3D) — взрыв/попадание дослушивается,
///   даже если дрон или машина уничтожены в тот же кадр (PlayClipAtPoint так не умеет,
///   а его временный источник к тому же идёт мимо микшера);
/// • пул зацикленных источников (AudioLoop), которые «следуют» за объектом и плавно
///   гаснут при его уничтожении — без щелчка и без обрыва;
/// • единственный AudioListener, который едет за активной камерой (ListenerFollower);
/// • маршрутизация по AudioChannel, а не по сериализованной ссылке на группу микшера;
/// • рандом клипа/тона/громкости, кулдаун и лимит одновременных копий из AudioCue.
///
/// Создаётся автоматически перед загрузкой любой сцены, поэтому звук работает и при
/// прямом запуске MainMenu/миссии из редактора, а не только через Boot.
/// </summary>
public class AudioService : MonoBehaviour
{
    private const int OneShotPool2DSize = 8;
    private const int OneShotPool3DSize = 24;
    private const int LoopPoolSize = 16;
    private const string ServiceName = "AudioService";

    private sealed class OneShotVoice
    {
        public AudioSource Source;
        public AudioCue Cue;
        public Transform Follow;
    }

    public static AudioService Instance { get; private set; }

    private OneShotVoice[] pool2D;
    private OneShotVoice[] pool3D;
    private AudioLoop[] loops;

    private readonly Dictionary<AudioCue, float> lastPlayedTime = new Dictionary<AudioCue, float>();
    private readonly Dictionary<AudioCue, int> activeCounts = new Dictionary<AudioCue, int>();

    private ListenerFollower follower;

    /// <summary>Последний запущенный cue — для отладки/QA (Play Mode проверки).</summary>
    public AudioCue LastPlayedCue { get; private set; }

    public int ActiveOneShotCount
    {
        get
        {
            int count = 0;
            count += CountPlaying(pool2D);
            count += CountPlaying(pool3D);
            return count;
        }
    }

    public int ActiveLoopCount
    {
        get
        {
            if (loops == null) return 0;

            int count = 0;
            for (int i = 0; i < loops.Length; i++)
            {
                if (loops[i] != null && loops[i].IsPlaying) count++;
            }

            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreate()
    {
        EnsureInstance();
    }

    /// <summary>Идемпотентно создаёт сервис. Возвращает null только если объект уже уничтожается.</summary>
    public static AudioService EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject host = new GameObject(ServiceName);
        host.AddComponent<AudioService>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildListener();
        BuildPools();
        BuildDirector();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
    // ---------------------------------------------------------------- Публичный API

    /// <summary>Одноразовый 2D звук (UI, радио, стингеры).</summary>
    public bool Play2D(AudioCue cue, float volumeScale = 1f)
    {
        if (cue == null || !cue.HasClips) return false;

        AudioClip clip = cue.PickClip();
        if (clip == null) return false;

        return PlayOneShot(
            pool2D, cue, clip,
            Vector3.zero, null,
            cue.PickVolume() * Mathf.Max(0f, volumeScale),
            cue.PickPitch(),
            spatial: false,
            cue.Channel,
            cue.MinDistance,
            cue.MaxDistance,
            cue.RolloffMode,
            cue.DopplerLevel,
            cue.IgnoreListenerPause);
    }

    /// <summary>Одноразовый 2D клип напрямую — для процедурных заглушек без ассетов.</summary>
    public bool Play2D(AudioClip clip, AudioChannel channel, float volume = 1f, float pitch = 1f, bool ignoreListenerPause = false)
    {
        if (clip == null) return false;

        return PlayOneShot(
            pool2D, null, clip,
            Vector3.zero, null,
            Mathf.Max(0f, volume),
            pitch,
            spatial: false,
            channel,
            minDistance: 1f,
            maxDistance: 500f,
            AudioRolloffMode.Linear,
            dopplerLevel: 0f,
            ignoreListenerPause);
    }

    /// <summary>Одноразовый 3D звук в точке мира.</summary>
    public bool Play3D(AudioCue cue, Vector3 position, float volumeScale = 1f)
    {
        return Play3DInternal(cue, position, null, volumeScale);
    }

    /// <summary>Одноразовый 3D звук, который «едет» за объектом, пока играет (без родительства).</summary>
    public bool Play3D(AudioCue cue, Transform follow, float volumeScale = 1f)
    {
        if (follow == null) return Play3D(cue, Vector3.zero, volumeScale);
        return Play3DInternal(cue, follow.position, follow, volumeScale);
    }

    /// <summary>Одноразовый 3D клип напрямую (legacy-путь EffectService).</summary>
    public bool Play3D(AudioClip clip, Vector3 position, AudioChannel channel, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return false;

        return PlayOneShot(
            pool3D, null, clip,
            position, null,
            Mathf.Max(0f, volume),
            pitch,
            spatial: true,
            channel,
            minDistance: 5f,
            maxDistance: 300f,
            AudioRolloffMode.Linear,
            dopplerLevel: 0f,
            ignoreListenerPause: false);
    }

    /// <summary>Запускает loop-cue на свободном голосе. Возвращает null, если клипа нет или пул занят.</summary>
    public AudioLoop StartLoop(AudioCue cue, Transform follow, float fadeIn = -1f)
    {
        if (cue == null || !cue.HasClips) return null;
        if (loops == null) return null;

        for (int i = 0; i < loops.Length; i++)
        {
            AudioLoop loop = loops[i];
            if (loop == null || loop.IsPlaying) continue;

            float duration = fadeIn >= 0f ? fadeIn : cue.FadeIn;
            return loop.Play(cue, follow, duration);
        }

        Debug.LogWarning($"[AudioService] Пул лупов занят ({LoopPoolSize}), cue '{cue.name}' не запущен.");
        return null;
    }

    /// <summary>
    /// Зацикленный клип без AudioCue — процедурные заглушки (моторы, шум РЭБ).
    /// spatial=false — 2D-луп (шум приёмника).
    /// </summary>
    public AudioLoop StartLoop(AudioClip clip, Transform follow, AudioChannel channel,
                               float volume, Vector2 pitchRange, float minDistance, float maxDistance,
                               float fadeIn, bool spatial = true)
    {
        if (clip == null || loops == null) return null;

        for (int i = 0; i < loops.Length; i++)
        {
            AudioLoop loop = loops[i];
            if (loop == null || loop.IsPlaying) continue;

            return loop.PlayClip(clip, follow, channel, volume, pitchRange, minDistance, maxDistance, fadeIn, spatial);
        }

        return null;
    }

    public void StopAllLoops(float fadeOut = 0.2f)
    {
        if (loops == null) return;

        for (int i = 0; i < loops.Length; i++)
        {
            if (loops[i] != null && loops[i].IsPlaying) loops[i].Stop(fadeOut);
        }
    }

    /// <summary>Активная камера (меню/бункер/борт): слушатель едет за ней.</summary>
    public void SetListenerTarget(Transform target)
    {
        if (follower != null) follower.SetTarget(target);
    }

    /// <summary>Единая точка паузы звука (используется UI-панелями).</summary>
    public void SetPaused(bool paused)
    {
        AudioListener.pause = paused;
    }

    // ---------------------------------------------------------------- Внутренняя кухня

    private bool Play3DInternal(AudioCue cue, Vector3 position, Transform follow, float volumeScale)
    {
        if (cue == null || !cue.HasClips) return false;

        AudioClip clip = cue.PickClip();
        if (clip == null) return false;

        return PlayOneShot(
            pool3D, cue, clip,
            position, follow,
            cue.PickVolume() * Mathf.Max(0f, volumeScale),
            cue.PickPitch(),
            spatial: true,
            cue.Channel,
            cue.MinDistance,
            cue.MaxDistance,
            cue.RolloffMode,
            cue.DopplerLevel,
            cue.IgnoreListenerPause);
    }

    private bool PlayOneShot(
        OneShotVoice[] pool,
        AudioCue cue,
        AudioClip clip,
        Vector3 position,
        Transform follow,
        float volume,
        float pitch,
        bool spatial,
        AudioChannel channel,
        float minDistance,
        float maxDistance,
        AudioRolloffMode rolloffMode,
        float dopplerLevel,
        bool ignoreListenerPause)
    {
        if (clip == null || pool == null) return false;
        if (!CanPlay(cue)) return false;

        OneShotVoice voice = FindFreeVoice(pool);
        if (voice == null) return false;

        AudioSource source = voice.Source;
        source.Stop();
        source.clip = clip;
        source.loop = false;
        source.transform.position = position;
        source.spatialBlend = spatial ? 1f : 0f;
        source.minDistance = Mathf.Max(0.01f, minDistance);
        source.maxDistance = Mathf.Max(source.minDistance, maxDistance);
        source.rolloffMode = rolloffMode;
        source.dopplerLevel = Mathf.Max(0f, dopplerLevel);
        source.ignoreListenerPause = ignoreListenerPause;
        source.outputAudioMixerGroup = AudioBus.Get(channel);
        source.volume = Mathf.Clamp01(volume);
        source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        source.Play();

        voice.Cue = cue;
        voice.Follow = follow;

        if (cue != null)
        {
            lastPlayedTime[cue] = Time.unscaledTime;
            activeCounts[cue] = (activeCounts.TryGetValue(cue, out int count) ? count : 0) + 1;
            LastPlayedCue = cue;
        }

        return true;
    }

    private bool CanPlay(AudioCue cue)
    {
        if (cue == null) return true;

        float now = Time.unscaledTime;

        if (cue.Cooldown > 0f
            && lastPlayedTime.TryGetValue(cue, out float last)
            && now - last < cue.Cooldown)
        {
            return false;
        }

        if (cue.MaxInstances > 0
            && activeCounts.TryGetValue(cue, out int active)
            && active >= cue.MaxInstances)
        {
            return false;
        }

        return true;
    }

    private static OneShotVoice FindFreeVoice(OneShotVoice[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            OneShotVoice voice = pool[i];
            if (voice.Source == null) continue;
            if (voice.Cue != null) continue;
            if (voice.Source.isPlaying) continue;

            return voice;
        }

        return null;
    }

    private void Update()
    {
        CleanupVoices(pool2D);
        CleanupVoices(pool3D);
    }

    private void LateUpdate()
    {
        UpdateFollow(pool2D);
        UpdateFollow(pool3D);
    }

    private void CleanupVoices(OneShotVoice[] pool)
    {
        if (pool == null) return;

        for (int i = 0; i < pool.Length; i++)
        {
            OneShotVoice voice = pool[i];
            if (voice == null || voice.Source == null) continue;
            if (voice.Source.isPlaying) continue;

            // Голос уже чистый — второй раз не трогаем (иначе CleanupVoices каждый
            // кадр сбрасывал бы клип у свободного источника).
            bool used = voice.Cue != null || voice.Source.clip != null;
            if (!used) continue;

            if (voice.Cue != null) ReleaseCue(voice.Cue);
            ResetVoice(voice);
            voice.Cue = null;
            voice.Follow = null;
        }
    }

    /// <summary>
    /// Возврат голоса в пул: гасим источник и обнуляем клип.
    /// Без этого в пуле оставался «висящий» clip (а с ним и loop) от предыдущего
    /// звука — при следующем запуске источника с пустым cue старый клип мог
    /// продолжить играть (именно так взрыв оставался зацикленным в сцене бункера).
    /// </summary>
    private static void ResetVoice(OneShotVoice voice)
    {
        if (voice == null || voice.Source == null) return;

        AudioSource source = voice.Source;
        source.Stop();
        source.clip = null;
        source.loop = false;
        source.volume = 0f;
    }

    private void ReleaseCue(AudioCue cue)
    {
        if (cue == null) return;
        if (!activeCounts.TryGetValue(cue, out int count)) return;

        count--;
        if (count <= 0) activeCounts.Remove(cue);
        else activeCounts[cue] = count;
    }

    private static void UpdateFollow(OneShotVoice[] pool)
    {
        if (pool == null) return;

        for (int i = 0; i < pool.Length; i++)
        {
            OneShotVoice voice = pool[i];
            if (voice.Follow == null || voice.Source == null) continue;

            voice.Source.transform.position = voice.Follow.position;
        }
    }

    private static int CountPlaying(OneShotVoice[] pool)
    {
        if (pool == null) return 0;

        int count = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].Source != null && pool[i].Source.isPlaying) count++;
        }

        return count;
    }

    // ---------------------------------------------------------------- Инициализация

    private void BuildDirector()
    {
        // Директор живёт на сервисе: слушает боевые события и сам решает, какой cue играть.
        // Геймплейные скрипты по-прежнему не знают про AudioClip.
        AudioDirector director = gameObject.AddComponent<AudioDirector>();
        director.Initialize();
    }

    private void BuildListener()
    {
        GameObject listenerObject = new GameObject("AudioListener");
        listenerObject.transform.SetParent(transform, false);

        AudioListener listener = listenerObject.AddComponent<AudioListener>();
        follower = listenerObject.AddComponent<ListenerFollower>();

        // Guard добавляем последним: Initialize() уже видит владельца и гасит чужие слушатели.
        AudioListenerGuard guard = listenerObject.AddComponent<AudioListenerGuard>();
        guard.Initialize(listener);
    }

    private void BuildPools()
    {
        Transform root2D = CreatePoolRoot("OneShots2D");
        Transform root3D = CreatePoolRoot("OneShots3D");
        Transform loopRoot = CreatePoolRoot("Loops");

        pool2D = new OneShotVoice[OneShotPool2DSize];
        for (int i = 0; i < pool2D.Length; i++)
            pool2D[i] = CreateVoice(root2D, "2D_" + i, 0f);

        pool3D = new OneShotVoice[OneShotPool3DSize];
        for (int i = 0; i < pool3D.Length; i++)
            pool3D[i] = CreateVoice(root3D, "3D_" + i, 1f);

        loops = new AudioLoop[LoopPoolSize];
        for (int i = 0; i < loops.Length; i++)
        {
            GameObject loopObject = new GameObject("Loop_" + i);
            loopObject.transform.SetParent(loopRoot, false);

            AudioSource source = loopObject.AddComponent<AudioSource>();
            ConfigureSource(source, 1f, loop: true);

            AudioLoop loop = loopObject.AddComponent<AudioLoop>();
            loop.Initialize(source);
            loops[i] = loop;
        }
    }

    private Transform CreatePoolRoot(string poolName)
    {
        GameObject root = new GameObject(poolName);
        root.transform.SetParent(transform, false);
        return root.transform;
    }

    private OneShotVoice CreateVoice(Transform parent, string voiceName, float spatialBlend)
    {
        GameObject voiceObject = new GameObject(voiceName);
        voiceObject.transform.SetParent(parent, false);

        AudioSource source = voiceObject.AddComponent<AudioSource>();
        ConfigureSource(source, spatialBlend, loop: false);

        return new OneShotVoice { Source = source };
    }

    private static void ConfigureSource(AudioSource source, float spatialBlend, bool loop)
    {
        source.playOnAwake = false;
        source.loop = loop;
        source.mute = false;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 500f;
        source.priority = 128;
        source.volume = 0f;
        source.bypassEffects = false;
        source.bypassListenerEffects = false;
        source.bypassReverbZones = false;
        source.ignoreListenerPause = false;
    }
}
