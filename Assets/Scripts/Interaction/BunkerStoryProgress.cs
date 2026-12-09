using System;
using UnityEngine;

// Сюжетный прогресс бункера: прожитые сутки и флаги стартовых сцен.
//
// По умолчанию прогресс живёт только в памяти текущей сессии. Он переживает
// переходы Bunker(main) -> миссия -> Bunker(main), но обнуляется при каждом
// входе в Play Mode / запуске билда: день = 1, интро и брифинг не пройдены,
// старые тестовые ключи BunkerStory.* вычищаются из PlayerPrefs. Это удобно,
// чтобы проверять сюжет «как в первый раз» обычным запуском Boot -> MainMenu ->
// Bunker(main) — и при этом не терять прогресс внутри одного прогона.
//
// Запись в PlayerPrefs включается только когда одновременно включены
// persistProgress у компонента и ProgressPolicy.PersistProgress (единый
// выключатель сохранений всего прогресса).
public class BunkerStoryProgress : MonoBehaviour
{
    public const string DayKey = "BunkerStory.Day";
    public const string IntroSeenKey = "BunkerStory.IntroSeen";
    public const string BriefingDoneKey = "BunkerStory.BriefingDone";
    public const string RadioHintSeenKey = "BunkerStory.RadioHintSeen";

    // Второй звонок командира (после «Тренировки») и прочитанность бейджей.
    // Живут на диске вместе с остальным сюжетом: после перезапуска игры звонок
    // не повторяется, а миссия остаётся открытой; прочитанные бейджи не загораются.
    public const string CombatBriefingDoneKey = "BunkerStory.CombatBriefingDone";
    public const string AcknowledgedDayKey = "BunkerStory.AcknowledgedDay";
    public const string BriefingAcknowledgedKey = "BunkerStory.BriefingAcknowledged";
    public const string CombatAckKey = "BunkerStory.CombatAck";

    // Ids миссий, с которыми работает сюжет: «Тренировка» открывает второй
    // звонок, а он — первую боевую миссию.
    public const string TrainingMissionId = "training_mission";
    public const string FirstCombatMissionId = "mission_1";

    private const int FirstDay = 1;

    // Память текущей сессии: переживает переходы между сценами, но сбрасывается
    // при каждом входе в Play Mode / запуске игры.
    private static int sessionDay = FirstDay;
    private static bool sessionIntroSeen;
    private static bool sessionBriefingDone;
    private static bool sessionRadioHintSeen;
    private static bool sessionCombatBriefingDone;
    private static bool sessionInitialized;

    // «Прочитано» на рабочем столе: какие сутки и брифинг игрок уже посмотрел.
    // Живёт в сессионной статике, поэтому возврат из миссии (сцена бункера
    // перезагружается) не заставляет бейдж «непрочитано» загораться снова.
    private static int sessionAcknowledgedDay = FirstDay;
    private static bool sessionBriefingAcknowledged;
    private static bool sessionCombatAcknowledged;

    // Запись в PlayerPrefs разрешена только когда у живого компонента включён
    // persistProgress (и ProgressPolicy.PersistProgress). Нужна статике, которая
    // двигает день из миссии, где компонента BunkerStoryProgress нет.
    private static bool sessionPersistEnabled;

    [Header("Сохранение прогресса")]
    [Tooltip("Выключено (по умолчанию): прогресс только в памяти сессии, PlayerPrefs не используется. " +
             "Сохранение включается, только если включены И этот флаг, И ProgressPolicy.PersistProgress.")]
    [SerializeField] private bool persistProgress = false;

    [Header("Сброс при старте (для тестов)")]
    [Tooltip("Сбросить сюжетный прогресс в начале сцены, даже если persistProgress включён.")]
    [SerializeField] private bool resetOnStart = false;

    [Header("Отладка")]
    [SerializeField] private bool verboseLogging = true;

    // Текущие сутки. Растёт при сне на кровати, событие OnDayPassed даёт точку
    // расширения для будущих сюжетных этапов и веток.
    public int CurrentDay { get; private set; } = FirstDay;

    // Показана ли стартовая реплика героя («Я в бункере, что мне делать?»).
    public bool IntroSeen { get; private set; }

    // Завершён ли брифинг командира по рации.
    public bool BriefingDone { get; private set; }

    // Показана ли одноразовая подсказка о радиоприёмнике в бункере.
    // Хранится отдельно от интро/брифинга, чтобы не сдвигать существующий сюжет.
    public bool RadioHintSeen { get; private set; }

    // Второй звонок командира принят: боевая миссия (mission_1) открыта.
    public bool CombatBriefingDone { get; private set; }

    // «Тренировка» пройдена. Проверяем по progress.json, чтобы не зависеть от
    // порядка инициализации ассетов миссий.
    public bool IsTrainingCompleted => ProgressService.Data.completedMissionIds.Contains(TrainingMissionId);

    // Бункеру пора звонить второй раз: тренировка пройдена, звонок не принят.
    public bool NeedsCombatBriefing => !CombatBriefingDone && IsTrainingCompleted;

    // Итоговый режим: глобальный выключатель сохранений имеет приоритет.
    public bool PersistProgress => persistProgress && ProgressPolicy.PersistProgress;

    public event Action<int> OnDayPassed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        sessionDay = FirstDay;
        sessionIntroSeen = false;
        sessionBriefingDone = false;
        sessionRadioHintSeen = false;
        sessionCombatBriefingDone = false;
        sessionInitialized = false;
        sessionAcknowledgedDay = FirstDay;
        sessionBriefingAcknowledged = false;
        sessionCombatAcknowledged = false;
        sessionPersistEnabled = false;
    }

    private void Awake()
    {
        sessionPersistEnabled = PersistProgress;

        if (PersistProgress)
        {
            if (resetOnStart) ResetToFirstRun();
            else Load();

            return;
        }

        // Тестовый режим: первый вход в сессии инициализирует память «как в
        // первый раз», а возврат из миссии продолжает уже накопленный прогресс.
        if (resetOnStart || !sessionInitialized)
        {
            ResetToFirstRun();
            sessionInitialized = true;

            return;
        }

        ApplySessionToInstance();
        Log($"Сессия продолжена из памяти: {DescribeState()}");
    }

    // Переносит сессионную статику в поля компонента. Нужен и при возврате из
    // миссии, и когда статику успели лениво подгрузить раньше Awake().
    private void ApplySessionToInstance()
    {
        CurrentDay = sessionDay;
        IntroSeen = sessionIntroSeen;
        BriefingDone = sessionBriefingDone;
        RadioHintSeen = sessionRadioHintSeen;
        CombatBriefingDone = sessionCombatBriefingDone;
    }

    private static string DescribeState()
        => $"day = {sessionDay}, intro = {sessionIntroSeen}, briefing = {sessionBriefingDone}, " +
           $"combatBriefing = {sessionCombatBriefingDone}, radioHint = {sessionRadioHintSeen}";

    // Ленивая загрузка статики: ProgressService.IsUnlocked() и MissionGateValidator
    // могут спросить про второй звонок раньше, чем сцена бункера загрузила Awake().
    private static void EnsureSessionLoaded()
    {
        if (sessionInitialized) return;
        if (!ProgressPolicy.PersistProgress) return;

        sessionDay = Mathf.Max(FirstDay, PlayerPrefs.GetInt(DayKey, FirstDay));
        sessionIntroSeen = PlayerPrefs.GetInt(IntroSeenKey, 0) == 1;
        sessionBriefingDone = PlayerPrefs.GetInt(BriefingDoneKey, 0) == 1;
        sessionRadioHintSeen = PlayerPrefs.GetInt(RadioHintSeenKey, 0) == 1;
        sessionCombatBriefingDone = PlayerPrefs.GetInt(CombatBriefingDoneKey, 0) == 1;
        sessionAcknowledgedDay = Mathf.Max(FirstDay, PlayerPrefs.GetInt(AcknowledgedDayKey, FirstDay));
        sessionBriefingAcknowledged = PlayerPrefs.GetInt(BriefingAcknowledgedKey, 0) == 1;
        sessionCombatAcknowledged = PlayerPrefs.GetInt(CombatAckKey, 0) == 1;
        sessionInitialized = true;
    }

    private void Load()
    {
        EnsureSessionLoaded();
        ApplySessionToInstance();

        Log($"Загружено из PlayerPrefs: {DescribeState()}");
    }

    private void ResetToFirstRun()
    {
        ClearStoredProgress();

        CurrentDay = FirstDay;
        IntroSeen = false;
        BriefingDone = false;
        RadioHintSeen = false;
        CombatBriefingDone = false;

        StoreSession();

        Log("Прогресс сброшен к первому запуску: day = 1, intro = false, briefing = false, combatBriefing = false, radioHint = false");
    }

    // Память сессии обновляется при каждом изменении прогресса, чтобы возврат
    // из миссии в бункер видел уже пройденный брифинг и прожитые сутки.
    private void StoreSession()
    {
        sessionDay = CurrentDay;
        sessionIntroSeen = IntroSeen;
        sessionBriefingDone = BriefingDone;
        sessionRadioHintSeen = RadioHintSeen;
        sessionCombatBriefingDone = CombatBriefingDone;
        sessionInitialized = true;
    }

    // Увеличивает счётчик суток, сохраняет (если включено) и поднимает событие.
    public int AdvanceDay()
    {
        CurrentDay = AdvanceDayInSession();
        Save();

        Log($"Прожиты сутки: CurrentDay = {CurrentDay}");
        OnDayPassed?.Invoke(CurrentDay);
        return CurrentDay;
    }

    // Двигает сутки в сессионной памяти без живого компонента: этим пользуется
    // BunkerTimeManager, когда утро наступает, пока игрок находится в миссии.
    public static int AdvanceDayInSession()
    {
        sessionDay = Mathf.Max(FirstDay, sessionDay + 1);
        sessionInitialized = true;

        if (sessionPersistEnabled)
        {
            WriteAllToPrefs();
            PlayerPrefs.Save();
        }

        return sessionDay;
    }

    // ------------------------------------------------------------ прочитанность

    /// <summary>Текущие сутки сессии (работает без живого компонента).</summary>
    public static int SessionDay
    {
        get { EnsureSessionLoaded(); return sessionDay; }
    }

    /// <summary>Сутки, которые игрок уже посмотрел в разделе «Миссии».</summary>
    public static int AcknowledgedDay
    {
        get { EnsureSessionLoaded(); return sessionAcknowledgedDay; }
    }

    /// <summary>1-й брифинг командира уже отмечен прочитанным.</summary>
    public static bool IsBriefingAcknowledged
    {
        get { EnsureSessionLoaded(); return sessionBriefingAcknowledged; }
    }

    /// <summary>Бейдж после 2-го звонка уже прочитан.</summary>
    public static bool IsCombatAcknowledged
    {
        get { EnsureSessionLoaded(); return sessionCombatAcknowledged; }
    }

    /// <summary>Второй звонок командира принят (используется гейтом миссий).</summary>
    public static bool IsCombatBriefingDone
    {
        get { EnsureSessionLoaded(); return sessionCombatBriefingDone; }
    }

    /// <summary>Игрок открыл «Миссии»: всё, что было новым, стало прочитанным.</summary>
    public static void AcknowledgeMissionsOpened()
    {
        EnsureSessionLoaded();

        sessionAcknowledgedDay = sessionDay;
        if (sessionBriefingDone) sessionBriefingAcknowledged = true;
        if (sessionCombatBriefingDone) sessionCombatAcknowledged = true;

        if (ProgressPolicy.PersistProgress) WriteAckToPrefs();
    }

    /// <summary>1-й брифинг снова делает бейдж непрочитанным.</summary>
    public static void MarkBriefingUnacknowledged()
    {
        sessionBriefingAcknowledged = false;
        if (ProgressPolicy.PersistProgress) WriteAckToPrefs();
    }

    /// <summary>2-й звонок снова делает бейдж непрочитанным.</summary>
    public static void MarkCombatUnacknowledged()
    {
        sessionCombatAcknowledged = false;
        if (ProgressPolicy.PersistProgress) WriteAckToPrefs();
    }

    // «Прочитанность» бейджей + день, на который игрок уже смотрел «Миссии».
    private static void WriteAckToPrefs()
    {
        PlayerPrefs.SetInt(AcknowledgedDayKey, sessionAcknowledgedDay);
        PlayerPrefs.SetInt(BriefingAcknowledgedKey, sessionBriefingAcknowledged ? 1 : 0);
        PlayerPrefs.SetInt(CombatAckKey, sessionCombatAcknowledged ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void MarkIntroSeen()
    {
        if (IntroSeen) return;

        IntroSeen = true;
        Save();

        Log("Стартовая реплика показана: IntroSeen = true");
    }

    public void MarkBriefingDone()
    {
        if (BriefingDone) return;

        BriefingDone = true;
        Save();

        Log("Брифинг командира завершён: BriefingDone = true");
    }

    // Второй звонок командира принят: флаг уходит на диск и открывает первую
    // боевую миссию. Больше звонок не повторяется — ни при возврате из миссий,
    // ни после перезапуска игры.
    public void MarkCombatBriefingDone()
    {
        if (!CombatBriefingDone)
        {
            CombatBriefingDone = true;
            Save();
        }

        // Разблокировка идемпотентна: повторный вызов ничего не ломает.
        ProgressService.UnlockMission(FirstCombatMissionId);

        Log("Второй звонок командира принят: CombatBriefingDone = true, миссия mission_1 открыта");
    }

    // Отмечает одноразовую подсказку о радиоприёмнике. Флаг живёт вместе с
    // остальным прогрессом бункера и не влияет на интро/брифинг.
    public void MarkRadioHintSeen()
    {
        if (RadioHintSeen) return;

        RadioHintSeen = true;
        Save();

        Log("Подсказка о радиоприёмнике показана: RadioHintSeen = true");
    }

    // Кнопка/метод сброса для тестирования: видна в контекстном меню компонента
    // (три точки в Inspector) и доступна другим скриптам.
    [ContextMenu("Сбросить сюжетный прогресс")]
    public void ResetStoryProgress()
    {
        ResetToFirstRun();
    }

    // Полное сохранение сюжета: вызывается GameSave.SaveAll() из точек
    // сохранения (переход между сценами, сон, конец миссии, выход из игры).
    public static void SaveSession()
    {
        if (!ProgressPolicy.PersistProgress) return;
        if (!sessionInitialized) return;

        WriteAllToPrefs();
        PlayerPrefs.Save();
    }

    // Есть ли в PlayerPrefs хоть один сюжетный ключ.
    public static bool HasStoredStory()
    {
        return PlayerPrefs.HasKey(DayKey)
            || PlayerPrefs.HasKey(IntroSeenKey)
            || PlayerPrefs.HasKey(BriefingDoneKey)
            || PlayerPrefs.HasKey(RadioHintSeenKey)
            || PlayerPrefs.HasKey(CombatBriefingDoneKey);
    }

    // «НОВАЯ ИГРА»: удаляем только ключи сюжета и сбрасываем сессионную статику.
    // Настройки игрока и progress.json сюда не входят.
    public static void DeleteAllStoredKeys()
    {
        PlayerPrefs.DeleteKey(DayKey);
        PlayerPrefs.DeleteKey(IntroSeenKey);
        PlayerPrefs.DeleteKey(BriefingDoneKey);
        PlayerPrefs.DeleteKey(RadioHintSeenKey);
        PlayerPrefs.DeleteKey(CombatBriefingDoneKey);
        PlayerPrefs.DeleteKey(AcknowledgedDayKey);
        PlayerPrefs.DeleteKey(BriefingAcknowledgedKey);
        PlayerPrefs.DeleteKey(CombatAckKey);
        PlayerPrefs.Save();

        sessionDay = FirstDay;
        sessionIntroSeen = false;
        sessionBriefingDone = false;
        sessionRadioHintSeen = false;
        sessionCombatBriefingDone = false;
        sessionAcknowledgedDay = FirstDay;
        sessionBriefingAcknowledged = false;
        sessionCombatAcknowledged = false;
        sessionInitialized = true;   // ленивая загрузка не должна поднять старые ключи
    }

    // Тестовый хук (MissionGateValidator, Play-проверки): включает/выключает
    // сюжетный гейт в памяти, не трогая PlayerPrefs.
    public static void ForceCombatBriefingDoneForTests(bool value)
    {
        sessionCombatBriefingDone = value;
        sessionInitialized = true;
    }

    private void Save()
    {
        StoreSession();

        if (!PersistProgress) return;

        WriteAllToPrefs();
        PlayerPrefs.Save();
    }

    // Единая запись всех сюжетных ключей из сессионной статики.
    private static void WriteAllToPrefs()
    {
        PlayerPrefs.SetInt(DayKey, sessionDay);
        PlayerPrefs.SetInt(IntroSeenKey, sessionIntroSeen ? 1 : 0);
        PlayerPrefs.SetInt(BriefingDoneKey, sessionBriefingDone ? 1 : 0);
        PlayerPrefs.SetInt(RadioHintSeenKey, sessionRadioHintSeen ? 1 : 0);
        PlayerPrefs.SetInt(CombatBriefingDoneKey, sessionCombatBriefingDone ? 1 : 0);
        PlayerPrefs.SetInt(AcknowledgedDayKey, sessionAcknowledgedDay);
        PlayerPrefs.SetInt(BriefingAcknowledgedKey, sessionBriefingAcknowledged ? 1 : 0);
        PlayerPrefs.SetInt(CombatAckKey, sessionCombatAcknowledged ? 1 : 0);
    }

    // Чистим только ключи сюжета бункера, не трогая настройки и прогресс миссий.
    private void ClearStoredProgress()
    {
        DeleteAllStoredKeys();
        sessionInitialized = true;
    }

    private void Log(string message)
    {
        if (verboseLogging) Debug.Log($"[BunkerStory] {message}", this);
    }
}
