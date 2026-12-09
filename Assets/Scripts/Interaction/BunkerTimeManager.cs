using System;
using UnityEngine;

// Игровое время бункера: одна реальная секунда = одна игровая минута.
//
// Состояние часов живёт в сессионной статике и двигается тикером
// BunkerTimeTicker (DontDestroyOnLoad). Поэтому время продолжает идти, пока
// игрок находится в PreparingDemo или FirstMission(Forest), и возвращается в
// бункер уже продвинувшимся — HUD и часы рабочего стола сразу показывают
// актуальное значение.
//
// Часы стоят при Time.timeScale = 0 (пауза, настройки, открытые окна с
// остановкой времени) и в Boot / MainMenu / Loading.
//
// Во время сна (IsSleeping = true) автоматическое тиканье выключается,
// а минуты прокручивает BunkerBedInteractable через SetTime — иначе перемотка
// шла бы дважды: и корутиной кровати, и тикером.
//
// Смена суток: BunkerStoryProgress.AdvanceDayInSession() вызывается ровно один
// раз при переходе через утро (morningHour, по умолчанию 06:00), даже если
// игрок не спал, а просто дождался утра — в том числе во время миссии.
public class BunkerTimeManager : MonoBehaviour
{
    // Ключ сохранения игрового времени: монотонные игровые минуты от начала игры.
    public const string AbsoluteMinutesKey = "BunkerTime.AbsoluteMinutes";

    private const int MinutesPerDay = 24 * 60;
    private const int DefaultStartHour = 6;
    private const int DefaultStartMinute = 0;
    private const float DefaultMinutesPerRealSecond = 1f;
    private const int DefaultMorningHour = 6;

    [Header("Старт (каждый запуск игры/Play Mode)")]
    [Range(0, 23)]
    [SerializeField] private int startHour = DefaultStartHour;
    [Range(0, 59)]
    [SerializeField] private int startMinute = DefaultStartMinute;

    [Header("Ход времени")]
    [Tooltip("Сколько игровых минут проходит за одну реальную секунду. Действует во всех сценах геймплея.")]
    [Min(0f)]
    [SerializeField] private float minutesPerRealSecond = DefaultMinutesPerRealSecond;

    [Header("Смена суток")]
    [Tooltip("Утро, при переходе через которое проживаются сутки.")]
    [Range(0, 23)]
    [SerializeField] private int morningHour = DefaultMorningHour;
    [Tooltip("Двигать день автоматически, если игрок дождался утра без сна.")]
    [SerializeField] private bool advanceDayAtMorning = true;
    [SerializeField] private BunkerStoryProgress progress;

    [Header("Отладка")]
    [SerializeField] private bool verboseLogging = true;

    // ---------------------------------------------------------- сессионное состояние

    private static long sessionAbsoluteMinutes;   // монотонные игровые минуты от старта сессии
    private static float sessionAccumulator;
    private static long sessionLastMorningIndex;  // сколько раз утро уже наступало
    private static int sessionHour;
    private static int sessionMinute;
    private static bool sessionInitialized;
    private static bool sessionSleeping;
    private static float sessionMinutesPerRealSecond = DefaultMinutesPerRealSecond;
    private static int sessionMorningHour = DefaultMorningHour;
    private static bool sessionAdvanceDayAtMorning = true;

    // События статики: экземпляр подписывается и переизлучает свои OnMinuteChanged /
    // OnHourChanged, поэтому подписчики (HUD, часы рабочего стола) не меняются.
    private static event Action<int, int> SessionMinuteChanged;
    private static event Action<int> SessionHourChanged;

    public int CurrentHour => sessionHour;
    public int CurrentMinute => sessionMinute;
    public int TotalMinutesFromMidnight => sessionHour * 60 + sessionMinute;
    public string FormattedTime => FormatClock(sessionHour, sessionMinute);
    public bool IsSleeping => sessionSleeping;
    public int MorningHour => sessionMorningHour;

    // Точки расширения для сюжетных событий по расписанию.
    public event Action<int, int> OnMinuteChanged;
    public event Action<int> OnHourChanged;

    // Часы сбрасываются только при новом запуске Play Mode / игры
    // (SubsystemRegistration), в духе ProgressPolicy.PersistProgress = false.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        sessionAbsoluteMinutes = 0;
        sessionAccumulator = 0f;
        sessionLastMorningIndex = 0;
        sessionHour = 0;
        sessionMinute = 0;
        sessionInitialized = false;
        sessionSleeping = false;
        sessionMinutesPerRealSecond = DefaultMinutesPerRealSecond;
        sessionMorningHour = DefaultMorningHour;
        sessionAdvanceDayAtMorning = true;
        SessionMinuteChanged = null;
        SessionHourChanged = null;
    }

    // Тикер создаётся один раз за запуск: он живёт между сценами и двигает часы
    // и в бункере, и в миссиях, где компонента BunkerTimeManager нет.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureTicker()
    {
        if (FindAnyObjectByType<BunkerTimeTicker>() != null) return;

        GameObject host = new GameObject("BunkerTimeTicker");
        DontDestroyOnLoad(host);
        host.AddComponent<BunkerTimeTicker>();
    }

    private void Awake()
    {
        if (progress == null) progress = GetComponent<BunkerStoryProgress>();
        if (progress == null) progress = FindAnyObjectByType<BunkerStoryProgress>();

        // Настройки инспектора применяются к сессии один раз при входе в бункер.
        sessionMinutesPerRealSecond = Mathf.Max(0f, minutesPerRealSecond);
        sessionMorningHour = Mathf.Clamp(morningHour, 0, 23);
        sessionAdvanceDayAtMorning = advanceDayAtMorning;

        // Первый вход в сессии: восстанавливаем сохранённое время, а если
        // сохранения нет — стартуем с 06:00. Возврат из миссии состояние НЕ
        // сбрасывает: время шло, пока игрок был на задании.
        if (!sessionInitialized)
        {
            if (!TryRestoreFromDisk()) ResetToStartTime();
        }
        else
        {
            OnMinuteChanged?.Invoke(sessionHour, sessionMinute);
            Log($"Сессия продолжена: {FormattedTime}, день {BunkerStoryProgress.SessionDay}");
        }

        // Игрок в бункере — сессия реально началась, сейв можно создавать.
        GameSave.MarkSessionActive();
    }

    private void OnEnable()
    {
        SessionMinuteChanged += HandleSessionMinuteChanged;
        SessionHourChanged += HandleSessionHourChanged;
    }

    private void OnDisable()
    {
        SessionMinuteChanged -= HandleSessionMinuteChanged;
        SessionHourChanged -= HandleSessionHourChanged;
    }

    private void HandleSessionMinuteChanged(int hour, int minute) => OnMinuteChanged?.Invoke(hour, minute);
    private void HandleSessionHourChanged(int hour) => OnHourChanged?.Invoke(hour);

    // Возврат к стартовому времени. Вызывается в Awake только при первом входе
    // в сессии (Boot -> MainMenu -> Bunker(main)) и вручную из инспектора.
    public void ResetToStartTime()
    {
        int total = Mathf.Clamp(startHour, 0, 23) * 60 + Mathf.Clamp(startMinute, 0, 59);
        sessionAbsoluteMinutes = total;
        sessionAccumulator = 0f;
        sessionLastMorningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        sessionSleeping = false;
        sessionInitialized = true;
        SetSessionClock(total, force: true);

        Log($"Время установлено: {FormattedTime} (1 сек = {sessionMinutesPerRealSecond:0.##} мин)");
    }

    // ---------------------------------------------------------- сохранение часов

    /// <summary>Есть ли на диске сохранённое время.</summary>
    public static bool HasPersistedTime => ProgressPolicy.PersistProgress && PlayerPrefs.HasKey(AbsoluteMinutesKey);

    // Сохранение часов. Вызывается GameSave.SaveAll() из точек сохранения.
    public static void SaveSession()
    {
        if (!ProgressPolicy.PersistProgress) return;
        if (!sessionInitialized) return;

        PlayerPrefs.SetInt(AbsoluteMinutesKey, (int)sessionAbsoluteMinutes);
        PlayerPrefs.Save();
    }

    // «НОВАЯ ИГРА»: часы снова начинаются с 06:00 первого дня.
    // События не обнуляем — на них держатся подписки HUD бункера.
    public static void ResetPersistedTime()
    {
        PlayerPrefs.DeleteKey(AbsoluteMinutesKey);
        PlayerPrefs.Save();

        sessionAbsoluteMinutes = DefaultStartHour * 60 + DefaultStartMinute;
        sessionAccumulator = 0f;
        sessionLastMorningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        sessionHour = DefaultStartHour;
        sessionMinute = DefaultStartMinute;
        sessionSleeping = false;
        sessionInitialized = false;
    }

    // Восстановление часов из PlayerPrefs на старте игры. Индекс утра
    // пересчитывается от абсолютных минут, иначе первый же тик «прожил» бы сутки.
    private static bool TryRestoreFromDisk()
    {
        if (!ProgressPolicy.PersistProgress) return false;
        if (!PlayerPrefs.HasKey(AbsoluteMinutesKey)) return false;

        long minutes = PlayerPrefs.GetInt(AbsoluteMinutesKey, DefaultStartHour * 60);

        sessionAbsoluteMinutes = minutes;
        sessionAccumulator = 0f;
        sessionLastMorningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        sessionSleeping = false;
        sessionInitialized = true;
        SetSessionClock((int)(sessionAbsoluteMinutes % MinutesPerDay), force: true);

        Debug.Log($"[BunkerTime] Время восстановлено из сохранения: " +
                  $"{FormatClock(sessionHour, sessionMinute)}, день {BunkerStoryProgress.SessionDay}");
        return true;
    }

    // Прямая установка часов и минут. Сутки не меняются: переход через утро
    // считается только при реальном ходе времени (тикер / AddMinutes).
    public void SetTime(int hour, int minute)
    {
        EnsureSessionInitialized();

        int total = Wrap(hour * 60 + minute);
        long dayBase = sessionAbsoluteMinutes - Wrap((int)(sessionAbsoluteMinutes % MinutesPerDay));
        sessionAbsoluteMinutes = dayBase + total;
        sessionLastMorningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        SetSessionClock(total, force: false);
    }

    // Прибавляет минуты с корректным переходом через полночь (23:59 -> 00:00).
    public void AddMinutes(int deltaMinutes) => AddSessionMinutes(deltaMinutes);

    // Минуты до ближайшего утра: 06:30 -> 1410, 02:15 -> 225,
    // ровно 06:00 -> полные сутки (1440).
    public int GetMinutesUntilMorning(int morningHourOverride = 6)
    {
        int morning = Mathf.Clamp(morningHourOverride, 0, 23) * 60;
        int delta = morning - TotalMinutesFromMidnight;
        if (delta <= 0) delta += MinutesPerDay;
        return delta;
    }

    // Режим сна: автоматическое тиканье выключается, время ведёт кровать.
    public void SetSleeping(bool value)
    {
        if (sessionSleeping == value) return;

        sessionSleeping = value;
        sessionAccumulator = 0f;

        Log(value
            ? "Сон: автоматическое тиканье времени приостановлено"
            : "Сон окончен: время снова идёт само");
    }

    public static string FormatClock(int hour, int minute)
    {
        int h = ((hour % 24) + 24) % 24;
        int m = ((minute % 60) + 60) % 60;
        return $"{h:00}:{m:00}";
    }

    // ---------------------------------------------------------- статическое ядро

    /// <summary>
    /// Один шаг часов. Вызывается BunkerTimeTicker-ом в каждой сцене, поэтому
    /// время идёт и в бункере, и в миссиях. Пауза (timeScale = 0), Boot,
    /// MainMenu и Loading время замораживают.
    /// </summary>
    internal static void TickSession(float deltaTime)
    {
        if (sessionSleeping) return;
        if (sessionMinutesPerRealSecond <= 0f) return;
        if (deltaTime <= 0f) return;
        if (!CanTimeRun()) return;

        EnsureSessionInitialized();

        sessionAccumulator += deltaTime * sessionMinutesPerRealSecond;
        if (sessionAccumulator < 1f) return;

        int wholeMinutes = Mathf.FloorToInt(sessionAccumulator);
        sessionAccumulator -= wholeMinutes;
        AddSessionMinutes(wholeMinutes);
    }

    private static bool CanTimeRun()
    {
        GameState state = GameStateMachine.Current;
        if (state == GameState.Boot || state == GameState.MainMenu || state == GameState.Loading)
            return false;

        // На паузе Time.deltaTime и так 0, но проверка делает намерение явным.
        return Time.timeScale > 0f;
    }

    // Если бункер ещё не открывали (прямой запуск миссии), часы стартуют с
    // дефолтного времени. В обычном цикле состояние уже задано Awake-ом бункера.
    private static void EnsureSessionInitialized()
    {
        if (sessionInitialized) return;

        sessionAbsoluteMinutes = DefaultStartHour * 60 + DefaultStartMinute;
        sessionLastMorningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        sessionInitialized = true;
        SetSessionClock((int)(sessionAbsoluteMinutes % MinutesPerDay), force: true);
    }

    private static void AddSessionMinutes(int deltaMinutes)
    {
        if (deltaMinutes == 0) return;

        EnsureSessionInitialized();

        sessionAbsoluteMinutes += deltaMinutes;
        SetSessionClock((int)(sessionAbsoluteMinutes % MinutesPerDay), force: false);

        long morningIndex = MorningIndexAt(sessionAbsoluteMinutes);
        long crossings = morningIndex - sessionLastMorningIndex;
        if (crossings <= 0) return;

        sessionLastMorningIndex = morningIndex;

        if (!sessionAdvanceDayAtMorning || sessionSleeping) return;

        for (long i = 0; i < crossings; i++)
        {
            int day = BunkerStoryProgress.AdvanceDayInSession();
            Debug.Log($"[BunkerTime] Наступило утро {FormatClock(sessionMorningHour, 0)} — День {day}");
        }
    }

    private static void SetSessionClock(int totalMinutes, bool force)
    {
        int total = Wrap(totalMinutes);
        int hour = total / 60;
        int minute = total % 60;

        if (!force && hour == sessionHour && minute == sessionMinute) return;

        int previousHour = sessionHour;
        sessionHour = hour;
        sessionMinute = minute;

        SessionMinuteChanged?.Invoke(hour, minute);
        if (force || hour != previousHour) SessionHourChanged?.Invoke(hour);
    }

    // Пол (floor) от деления сдвига на сутки: важно для отрицательного сдвига,
    // когда стартовое время раньше утра (например, 02:00 при morningHour = 6).
    private static long MorningIndexAt(long absolute)
    {
        long offset = absolute - sessionMorningHour * 60L;
        long index = offset / MinutesPerDay;
        if (offset < 0 && offset % MinutesPerDay != 0) index--;
        return index;
    }

    private static int Wrap(int totalMinutes)
    {
        int wrapped = totalMinutes % MinutesPerDay;
        return wrapped < 0 ? wrapped + MinutesPerDay : wrapped;
    }

    private void Log(string message)
    {
        if (verboseLogging) Debug.Log($"[BunkerTime] {message}", this);
    }
}
