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

    private const int FirstDay = 1;

    // Память текущей сессии: переживает переходы между сценами, но сбрасывается
    // при каждом входе в Play Mode / запуске игры.
    private static int sessionDay = FirstDay;
    private static bool sessionIntroSeen;
    private static bool sessionBriefingDone;
    private static bool sessionRadioHintSeen;
    private static bool sessionInitialized;

    // «Прочитано» на рабочем столе: какие сутки и брифинг игрок уже посмотрел.
    // Живёт в сессионной статике, поэтому возврат из миссии (сцена бункера
    // перезагружается) не заставляет бейдж «непрочитано» загораться снова.
    private static int sessionAcknowledgedDay = FirstDay;
    private static bool sessionBriefingAcknowledged;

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
        sessionInitialized = false;
        sessionAcknowledgedDay = FirstDay;
        sessionBriefingAcknowledged = false;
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

        CurrentDay = sessionDay;
        IntroSeen = sessionIntroSeen;
        BriefingDone = sessionBriefingDone;
        RadioHintSeen = sessionRadioHintSeen;

        Log($"Сессия продолжена из памяти: day = {CurrentDay}, intro = {IntroSeen}, briefing = {BriefingDone}, radioHint = {RadioHintSeen}");
    }

    private void Load()
    {
        CurrentDay = Mathf.Max(FirstDay, PlayerPrefs.GetInt(DayKey, FirstDay));
        IntroSeen = PlayerPrefs.GetInt(IntroSeenKey, 0) == 1;
        BriefingDone = PlayerPrefs.GetInt(BriefingDoneKey, 0) == 1;
        RadioHintSeen = PlayerPrefs.GetInt(RadioHintSeenKey, 0) == 1;

        Log($"Загружено из PlayerPrefs: day = {CurrentDay}, intro = {IntroSeen}, briefing = {BriefingDone}, radioHint = {RadioHintSeen}");
    }

    private void ResetToFirstRun()
    {
        ClearStoredProgress();

        CurrentDay = FirstDay;
        IntroSeen = false;
        BriefingDone = false;
        RadioHintSeen = false;

        StoreSession();

        Log("Прогресс сброшен к первому запуску: day = 1, intro = false, briefing = false, radioHint = false");
    }

    // Память сессии обновляется при каждом изменении прогресса, чтобы возврат
    // из миссии в бункер видел уже пройденный брифинг и прожитые сутки.
    private void StoreSession()
    {
        sessionDay = CurrentDay;
        sessionIntroSeen = IntroSeen;
        sessionBriefingDone = BriefingDone;
        sessionRadioHintSeen = RadioHintSeen;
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
            PlayerPrefs.SetInt(DayKey, sessionDay);
            PlayerPrefs.SetInt(IntroSeenKey, sessionIntroSeen ? 1 : 0);
            PlayerPrefs.SetInt(BriefingDoneKey, sessionBriefingDone ? 1 : 0);
            PlayerPrefs.SetInt(RadioHintSeenKey, sessionRadioHintSeen ? 1 : 0);
            PlayerPrefs.Save();
        }

        return sessionDay;
    }

    // ------------------------------------------------------------ прочитанность

    /// <summary>Текущие сутки сессии (работает без живого компонента).</summary>
    public static int SessionDay => sessionDay;

    /// <summary>Сутки, которые игрок уже посмотрел в разделе «Миссии».</summary>
    public static int AcknowledgedDay => sessionAcknowledgedDay;

    /// <summary>Брифинг командира уже отмечен прочитанным в этой сессии.</summary>
    public static bool IsBriefingAcknowledged => sessionBriefingAcknowledged;

    /// <summary>Игрок открыл «Миссии»: всё, что было новым, стало прочитанным.</summary>
    public static void AcknowledgeMissionsOpened()
    {
        sessionAcknowledgedDay = sessionDay;
        if (sessionBriefingDone) sessionBriefingAcknowledged = true;
    }

    /// <summary>Новый брифинг снова делает бейдж непрочитанным.</summary>
    public static void MarkBriefingUnacknowledged()
    {
        sessionBriefingAcknowledged = false;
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

    private void Save()
    {
        StoreSession();

        if (!PersistProgress) return;

        PlayerPrefs.SetInt(DayKey, CurrentDay);
        PlayerPrefs.SetInt(IntroSeenKey, IntroSeen ? 1 : 0);
        PlayerPrefs.SetInt(BriefingDoneKey, BriefingDone ? 1 : 0);
        PlayerPrefs.SetInt(RadioHintSeenKey, RadioHintSeen ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Чистим только тестовые ключи ветки бункера, не трогая настройки и прогресс
    // миссий (settings.json / progress.json).
    private void ClearStoredProgress()
    {
        bool hadAny = PlayerPrefs.HasKey(DayKey)
                   || PlayerPrefs.HasKey(IntroSeenKey)
                   || PlayerPrefs.HasKey(BriefingDoneKey)
                   || PlayerPrefs.HasKey(RadioHintSeenKey);

        PlayerPrefs.DeleteKey(DayKey);
        PlayerPrefs.DeleteKey(IntroSeenKey);
        PlayerPrefs.DeleteKey(BriefingDoneKey);
        PlayerPrefs.DeleteKey(RadioHintSeenKey);

        if (hadAny) PlayerPrefs.Save();
    }

    private void Log(string message)
    {
        if (verboseLogging) Debug.Log($"[BunkerStory] {message}", this);
    }
}
