using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Радиоприёмник на столе оператора.
// E — включить/выключить (плавный старт/остановка + подсветка шкалы),
// R или колесо мыши при взгляде на радио — переключение трека по кругу
// со щелчком настройки. Список треков перетаскивается в Inspector; если он
// пуст, играет процедурный радиошум — без ошибок в консоли.
//
// Радио подключено к шине AudioBus.Radio (ползунок «Радио» в настройках) и
// работает автоматически при входе в бункер, если игрок не выключил его в
// настройках. Пока игрок держит рацию (BunkerWalkieTalkieEvent.IsInHand) или
// спит на кровати (BunkerBedInteractable.IsSleeping), приёмник уходит в паузу
// и сам продолжает играть после окончания события.
public class BunkerRadioController : MonoBehaviour, IInteractable, ISecondaryInteractable
{
    private const string DefaultFirstEntryText =
        "В бункере работает радиоприёмник. Включить или выключить его и переключить треки можно в настройках или на самом приёмнике.";

    [Header("Треки (перетащите сюда MP3/WAV)")]
    [SerializeField] private List<AudioClip> tracks = new List<AudioClip>();

    [Header("Звук")]
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioSource clickSource;
    [Tooltip("Если не назначен, используется процедурный щелчок.")]
    [SerializeField] private AudioClip switchClip;
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 0.35f;
    [SerializeField] private float fadeSpeed = 2.5f;

    [Header("Поведение")]
    [Tooltip("Включать радио автоматически при входе в бункер, если в настройках не выключено.")]
    [SerializeField] private bool autoPlayOnStart = true;
    [Tooltip("Старое поле сцены: принудительно включить радио даже при выключенной настройке.")]
    [SerializeField] private bool startTurnedOn = false;
    [Tooltip("Ставить радио на паузу, пока игрок держит рацию или спит на кровати.")]
    [SerializeField] private bool autoPauseForStory = true;

    [Header("Первая реплика о приёмнике")]
    [Tooltip("Если не назначены, находятся автоматически в текущей сцене бункера.")]
    [SerializeField] private BunkerStoryProgress storyProgress;
    [SerializeField] private BunkerStorySubtitles storySubtitles;
    [SerializeField] private bool showFirstEntryHint = false;
    [SerializeField] private BunkerStoryLine firstEntryLine = new BunkerStoryLine
    {
        speaker = "Персонаж",
        text = DefaultFirstEntryText,
        duration = 6f
    };

    [Header("Индикация шкалы")]
    [SerializeField] private Light dialLight;
    [SerializeField] private Renderer dialRenderer;
    [SerializeField] private Color dialColor = new Color(1f, 0.62f, 0.2f);
    [SerializeField] private float dialIntensity = 0.25f;
    [SerializeField] private float dialEmissionStrength = 1.5f;

    // Активный приёмник сцены: через него панель настроек включает/выключает
    // радио и переключает трек, не тратя FindAnyObjectByType на каждый кадр.
    public static BunkerRadioController ActiveInstance { get; private set; }

    public bool IsOn { get; private set; }
    public bool IsSuspendedByStory => storySuspended;
    public int TrackCount => tracks != null ? tracks.Count : 0;
    public int TrackIndex => TrackCount > 0 ? Mathf.Clamp(currentIndex, 0, TrackCount - 1) : -1;

    public bool HasPlayableTracks => PlayableTrackCount > 0;

    private int currentIndex;
    private Coroutine fade;
    private Material dialMaterial;

    private BunkerWalkieTalkieEvent walkie;
    private BunkerBedInteractable bed;
    private bool storySuspended;
    private bool storyPausedSource;
    private bool hintStarted;

    private void Awake()
    {
        if (source == null) source = GetComponentInChildren<AudioSource>(true);
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        ConfigureSource();

        EnsureClickSource();

        // Сюжетные объекты бункера ищем один раз: по их состоянию радио
        // автоматически уходит в паузу. Если их нет в сцене — радио работает обычно.
        walkie = FindAnyObjectByType<BunkerWalkieTalkieEvent>();
        bed = FindAnyObjectByType<BunkerBedInteractable>();

        if (dialLight != null)
        {
            dialLight.color = dialColor;
            dialLight.intensity = 0f;
            dialLight.enabled = false;
        }

        if (dialRenderer != null)
        {
            dialMaterial = dialRenderer.material;
            ApplyDialEmission(0f);
        }
    }

    private void OnEnable()
    {
        ActiveInstance = this;
    }

    private void Start()
    {
        // Сервис настроек мог ещё не существовать (прямой запуск Bunker(main)):
        // создаём его до чтения флага, иначе сохранённое «Выкл» потеряется.
        SettingsService.EnsureInstance();

        bool enabledBySettings = ReadUserEnabledPreference();

        if (startTurnedOn || (autoPlayOnStart && enabledBySettings))
            TurnOn(false);

        ApplyDial(IsOn);
        StartFirstEntryHint();
    }

    private void OnDisable()
    {
        if (ActiveInstance == this) ActiveInstance = null;

        StopFade();
        storyPausedSource = false;

        if (source != null)
        {
            if (source.isPlaying) source.Stop();
            source.volume = 0f;
        }

        ApplyDial(false);
    }

    private void Update()
    {
        PollStoryState();

        if (!IsOn || storySuspended) return;
        if (source == null || source.clip == null || fade != null) return;

        // Пока AudioListener на паузе, isPlaying может быть false — не считаем это
        // концом трека, иначе плейлист «прокручивался» бы в меню паузы.
        if (AudioListener.pause) return;

        if (!source.isPlaying) AdvanceTrack(1);
    }

    // ------------------------------------------------------------ настройки

    public static bool IsRadioInScene => ActiveInstance != null;

    public static bool CanSkipTrackInScene => ActiveInstance != null && ActiveInstance.HasPlayableTracks;

    public static void SetUserEnabledInScene(bool enabled)
    {
        BunkerRadioController radio = ActiveInstance;
        if (radio != null) radio.SetUserEnabled(enabled);
    }

    // Применяет сохранённую настройку к радио текущей сцены (вызывается при
    // открытии настроек и после сброса, чтобы UI и звук не расходились).
    public static void ApplyUserPreferenceToScene()
    {
        BunkerRadioController radio = ActiveInstance;
        if (radio == null) return;

        radio.SetUserEnabled(radio.ReadUserEnabledPreference());
    }

    public static void NextTrackInScene()
    {
        BunkerRadioController radio = ActiveInstance;
        if (radio != null) radio.NextTrack();
    }

    public static string DescribeSceneRadio()
    {
        BunkerRadioController radio = ActiveInstance;
        return radio != null ? radio.DescribePlaylistState() : "Радио не в сцене";
    }

    public void SetUserEnabled(bool enabled)
    {
        PersistUserPreference(enabled);

        if (enabled) TurnOn(false);
        else TurnOff(false);
    }

    private bool ReadUserEnabledPreference()
    {
        SettingsService service = SettingsService.Instance;
        if (service == null || service.Data == null || service.Data.audio == null) return true;

        return service.Data.audio.bunkerRadioEnabled;
    }

    private void PersistUserPreference(bool enabled)
    {
        SettingsService service = SettingsService.Instance;
        if (service == null || service.Data == null || service.Data.audio == null) return;
        if (service.Data.audio.bunkerRadioEnabled == enabled) return;

        service.Data.audio.bunkerRadioEnabled = enabled;
        service.MarkDirty();
    }

    // ------------------------------------------------------------ пауза сюжета

    private void PollStoryState()
    {
        if (!autoPauseForStory)
        {
            SetStorySuspended(false);
            return;
        }

        bool suspend = (walkie != null && walkie.IsInHand)
                    || (bed != null && bed.IsSleeping);

        SetStorySuspended(suspend);
    }

    // Пауза из-за рации/сна: плавно уводим громкость в ноль, ставим источник
    // на паузу, а после события продолжаем с того же места. Если радио было
    // выключено игроком, IsOn = false — трогать нечего.
    private void SetStorySuspended(bool value)
    {
        if (storySuspended == value) return;

        storySuspended = value;

        if (!IsOn || source == null) return;

        if (value)
        {
            ApplyDial(false);

            if (source.isPlaying) FadeTo(0f, false, true);
            else source.volume = 0f;

            return;
        }

        AudioClip resumeClip = CurrentClip();
        if (resumeClip == null) return;

        bool sameClip = source.clip == resumeClip;

        if (storyPausedSource && sameClip)
        {
            source.UnPause();
            storyPausedSource = false;
        }
        else if (!source.isPlaying || !sameClip)
        {
            source.clip = resumeClip;
            source.loop = ShouldLoopCurrentTrack;
            source.Play();
            storyPausedSource = false;
        }

        FadeTo(maxVolume);
        ApplyDial(true);
    }

    // ------------------------------------------------------------ первая реплика

    private void StartFirstEntryHint()
    {
        if (hintStarted || !showFirstEntryHint) return;

        hintStarted = true;
        StartCoroutine(FirstEntryHintRoutine());
    }

    // Одноразовая подсказка о приёмнике. Ждёт окончания стартовых реплик,
    // чтобы не перебивать интро, и отмечает флаг в BunkerStoryProgress.
    private IEnumerator FirstEntryHintRoutine()
    {
        if (storyProgress == null) storyProgress = FindAnyObjectByType<BunkerStoryProgress>();
        if (storySubtitles == null) storySubtitles = FindAnyObjectByType<BunkerStorySubtitles>();

        if (storyProgress == null || storySubtitles == null) yield break;
        if (storyProgress.RadioHintSeen) yield break;

        BunkerStoryLine line = firstEntryLine;
        if (line == null || string.IsNullOrWhiteSpace(line.text))
        {
            // Страховка для старых сериализованных данных: подсказка должна
            // появиться даже если текст в Inspector оказался пустым.
            line = new BunkerStoryLine
            {
                speaker = "Персонаж",
                text = DefaultFirstEntryText,
                duration = 6f
            };
        }

        // Полсекунды даём стартовой реплике занять очередь субтитров.
        float settle = 0.5f;
        while (settle > 0f)
        {
            settle -= Time.unscaledDeltaTime;
            yield return null;
        }

        // Ждём окончания текущей сюжетной строки (интро), но не дольше 15 секунд.
        float wait = 15f;
        while (wait > 0f && storySubtitles.IsPlaying)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }

        // Флаг ставим до показа: если рация перебьёт подсказку, при повторном
        // входе она не появится второй раз и не сдвинет сюжет.
        storyProgress.MarkRadioHintSeen();

        bool finished = false;
        storySubtitles.ShowLine(line, () => finished = true);

        while (!finished) yield return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

    private void ConfigureSource()
    {
        if (source == null) return;

        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 0.6f;
        source.maxDistance = 12f;

        if (source.outputAudioMixerGroup == null)
            source.outputAudioMixerGroup = AudioBus.Radio != null ? AudioBus.Radio : AudioBus.Music;

        if (source.volume > maxVolume) source.volume = maxVolume;
    }

    // Отдельный источник для щелчка: громкость музыки может быть на нуле,
    // и PlayOneShot по нему был бы не слышен.
    private void EnsureClickSource()
    {
        if (clickSource == null)
        {
            AudioSource[] sources = GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null && sources[i] != source)
                {
                    clickSource = sources[i];
                    break;
                }
            }
        }

        if (clickSource == null)
        {
            GameObject host = new GameObject("SwitchClick");
            host.transform.SetParent(transform, false);
            clickSource = host.AddComponent<AudioSource>();
        }

        clickSource.playOnAwake = false;
        clickSource.loop = false;
        clickSource.spatialBlend = 1f;
        clickSource.minDistance = 0.5f;
        clickSource.maxDistance = 10f;
        clickSource.volume = 1f;

        if (clickSource.outputAudioMixerGroup == null) clickSource.outputAudioMixerGroup = AudioBus.Sfx;
    }

    public string GetInteractionPrompt()
    {
        int count = TrackCount;

        if (count == 0)
            return IsOn ? "E — Выкл · R/колесо — шум эфира" : "E — Вкл · R/колесо — шум эфира";

        string station = $"{TrackIndex + 1}/{count}";

        if (!IsOn) return $"E — Вкл · R/колесо — выкл ({station})";
        if (storySuspended) return $"E — Выкл · R/колесо — пауза ({station})";

        return $"E — Выкл · R/колесо — волна {station}";
    }

    public bool CanInteract(GameObject interactor) => !BunkerModalStack.AnyOpen;

    // E на самом приёмнике тоже запоминается в настройках: при следующем входе
    // радио не включится само, если игрок выключил его здесь.
    public void Interact(GameObject interactor)
    {
        SetUserEnabled(!IsOn);
    }

    public bool CanInteractSecondary(GameObject interactor) => !BunkerModalStack.AnyOpen;

    // direction: 0 — клавиша R (следующий трек), +1 / -1 — колесо мыши.
    public void OnSecondaryInteract(GameObject interactor, float direction)
    {
        ChangeStation(direction < 0f ? -1 : 1);
    }

    public void TurnOn(bool persistPreference = false)
    {
        if (persistPreference) PersistUserPreference(true);
        if (IsOn) return;

        IsOn = true;

        bool started = StartPlayback();

        if (storySuspended)
        {
            if (source != null) source.volume = 0f;

            if (started && source != null && source.isPlaying)
            {
                source.Pause();
                storyPausedSource = true;
            }

            ApplyDial(false);
            return;
        }

        FadeTo(maxVolume);
        ApplyDial(true);
    }

    public void TurnOff(bool persistPreference = false)
    {
        if (persistPreference) PersistUserPreference(false);

        if (!IsOn)
        {
            if (source != null && source.isPlaying) FadeTo(0f, true);
            return;
        }

        IsOn = false;
        storyPausedSource = false;
        ApplyDial(false);

        if (source == null) return;

        if (source.isPlaying)
        {
            FadeTo(0f, true);
            return;
        }

        StopFade();
        source.Stop();
        source.volume = 0f;
    }

    private bool StartPlayback()
    {
        if (source == null) return false;

        AudioClip clip = CurrentClip();
        if (clip == null) return false;

        source.clip = clip;
        source.loop = ShouldLoopCurrentTrack;
        source.volume = 0f;
        source.Play();
        return true;
    }

    // Переключение трека по кругу. При выключенном радио меняется только
    // выбранная позиция и звучит щелчок — музыка не запускается.
    public void ChangeStation(int delta)
    {
        PlaySwitchClick();
        AdvanceTrack(delta >= 0 ? 1 : -1);
    }

    // Кнопка «Следующий трек» в настройках и авто-переход после конца клипа.
    public void NextTrack()
    {
        ChangeStation(1);
    }

    private void AdvanceTrack(int direction)
    {
        int next = FindNextValidIndex(currentIndex, direction);
        if (next < 0) return;

        currentIndex = next;

        if (!IsOn || storySuspended || source == null) return;

        source.clip = tracks[currentIndex];
        source.loop = ShouldLoopCurrentTrack;
        source.Play();

        // Если сейчас идёт фейд (старт/остановка), громкость оставляем ему:
        // иначе трек «прыгнет» на полную посреди плавного перехода.
        if (fade == null) source.volume = maxVolume;
    }

    public string DescribePlaylistState()
    {
        if (PlayableTrackCount == 0) return "Плейлист пуст";

        string position = $"{TrackIndex + 1}/{TrackCount}";

        if (!IsOn) return $"Трек {position} · выкл";
        if (storySuspended) return $"Трек {position} · пауза";

        return $"Трек {position}";
    }

    private int PlayableTrackCount
    {
        get
        {
            if (tracks == null) return 0;

            int count = 0;
            for (int i = 0; i < tracks.Count; i++)
                if (IsPlayable(tracks[i])) count++;

            return count;
        }
    }

    private bool ShouldLoopCurrentTrack => PlayableTrackCount <= 1;

    private static bool IsPlayable(AudioClip clip) => clip != null && clip.length > 0.0001f;

    // Ищет ближайший непустой клип по кругу. Индексы null/битых клипов
    // пропускаются, поэтому один пустой элемент в плейлисте не ломает радио.
    private int FindNextValidIndex(int from, int direction)
    {
        int count = TrackCount;
        if (count == 0) return -1;

        int step = direction >= 0 ? 1 : -1;
        if (from < 0 || from >= count) from = step > 0 ? -1 : count;

        for (int i = 1; i <= count; i++)
        {
            int index = ((from + step * i) % count + count) % count;
            if (IsPlayable(tracks[index])) return index;
        }

        return -1;
    }

    private void PlaySwitchClick()
    {
        if (clickSource == null) return;

        clickSource.PlayOneShot(switchClip != null ? switchClip : BunkerProceduralAudio.Click(), 0.8f);
    }

    private AudioClip CurrentClip()
    {
        if (tracks != null && tracks.Count > 0)
        {
            currentIndex = Mathf.Clamp(currentIndex, 0, tracks.Count - 1);

            if (IsPlayable(tracks[currentIndex])) return tracks[currentIndex];

            int next = FindNextValidIndex(currentIndex - 1, 1);
            if (next >= 0)
            {
                currentIndex = next;
                return tracks[currentIndex];
            }
        }

        return BunkerProceduralAudio.RadioStatic();
    }

    private void FadeTo(float target, bool stopWhenDone = false, bool pauseWhenDone = false)
    {
        if (source == null) return;

        StopFade();

        fade = StartCoroutine(FadeRoutine(target, stopWhenDone, pauseWhenDone));
    }

    private IEnumerator FadeRoutine(float target, bool stopWhenDone, bool pauseWhenDone)
    {
        float step = fadeSpeed * Mathf.Max(0.05f, maxVolume);

        while (!Mathf.Approximately(source.volume, target))
        {
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * step);
            yield return null;
        }

        source.volume = target;

        if (stopWhenDone && source.isPlaying) source.Stop();

        if (pauseWhenDone && source.isPlaying)
        {
            source.Pause();
            storyPausedSource = true;
        }

        fade = null;
    }

    private void StopFade()
    {
        if (fade == null) return;

        StopCoroutine(fade);
        fade = null;
    }

    private void ApplyDial(bool on)
    {
        if (dialLight != null)
        {
            dialLight.enabled = on;
            dialLight.intensity = on ? dialIntensity : 0f;
        }

        ApplyDialEmission(on ? 1f : 0f);
    }

    private void ApplyDialEmission(float strength)
    {
        if (dialMaterial == null) return;

        Color emission = dialColor * (strength * dialEmissionStrength);

        if (dialMaterial.HasProperty("emissiveFactor")) dialMaterial.SetColor("emissiveFactor", emission);
        if (dialMaterial.HasProperty("_EmissionColor")) dialMaterial.SetColor("_EmissionColor", emission);
    }
}
