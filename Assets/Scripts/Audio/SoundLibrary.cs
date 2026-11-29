using UnityEngine;

/// <summary>
/// Каталог глобальных звуков (UI, радио, миссия, эмбиент).
///
/// Лежит в Resources/Audio/SoundLibrary, чтобы сервис мог поднять его без ссылок
/// из сцены. Пер-объектные наборы (конкретный дрон, конкретная машина) — отдельными
/// SO-комплектами, их назначают в инспекторе контроллера.
/// </summary>
[CreateAssetMenu(fileName = "SoundLibrary", menuName = "DroneSimulator/Audio/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    private const string ResourcePath = "Audio/SoundLibrary";

    private static SoundLibrary cached;

    /// <summary>Загружает каталог из Resources (кэшируется). Может вернуть null — вызывающий код обязан проверить.</summary>
    public static SoundLibrary LoadDefault()
    {
        if (cached == null) cached = Resources.Load<SoundLibrary>(ResourcePath);
        return cached;
    }

    [Header("Интерфейс")]
    [SerializeField] private AudioCue uiClick;
    [SerializeField] private AudioCue uiHover;
    [SerializeField] private AudioCue uiPanelOpen;
    [SerializeField] private AudioCue uiPanelClose;
    [SerializeField] private AudioCue uiPause;
    [SerializeField] private AudioCue uiDenied;

    [Header("Радио и сигнал")]
    [SerializeField] private AudioCue radioBeep;
    [SerializeField] private AudioCue radioSwitch;
    [SerializeField] private AudioCue signalLost;
    [SerializeField] private AudioCue signalRestored;

    [Header("Миссия и обучение")]
    [SerializeField] private AudioCue missionSuccess;
    [SerializeField] private AudioCue missionFail;
    [SerializeField] private AudioCue droneLost;
    [SerializeField] private AudioCue checkpoint;
    [SerializeField] private AudioCue ringPass;
    [SerializeField] private AudioCue chapterStart;
    [SerializeField] private AudioCue trainingComplete;

    [Header("Окружение")]
    [SerializeField] private AudioCue forestWind;
    [SerializeField] private AudioCue bunkerHum;
    [Tooltip("Глухие дальние взрывы за стенами бункера. Играет сам AudioDirector по случайному таймеру.")]
    [SerializeField] private AudioCue bunkerDistantExplosion;

    public AudioCue UiClick => uiClick;
    public AudioCue UiHover => uiHover;
    public AudioCue UiPanelOpen => uiPanelOpen;
    public AudioCue UiPanelClose => uiPanelClose;
    public AudioCue UiPause => uiPause;
    public AudioCue UiDenied => uiDenied;

    public AudioCue RadioBeep => radioBeep;
    public AudioCue RadioSwitch => radioSwitch;
    public AudioCue SignalLost => signalLost;
    public AudioCue SignalRestored => signalRestored;

    public AudioCue MissionSuccess => missionSuccess;
    public AudioCue MissionFail => missionFail;
    public AudioCue DroneLost => droneLost;
    public AudioCue Checkpoint => checkpoint;
    public AudioCue RingPass => ringPass;
    public AudioCue ChapterStart => chapterStart;
    public AudioCue TrainingComplete => trainingComplete;

    public AudioCue ForestWind => forestWind;
    public AudioCue BunkerHum => bunkerHum;
    public AudioCue BunkerDistantExplosion => bunkerDistantExplosion;
}
