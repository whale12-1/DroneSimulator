using TMPro;
using UnityEngine;

// Системные часы рабочего стола ComputerOS: правый край TerminalFooter, одна строка
// «ДЕНЬ N  |  ЧЧ:ММ» в стилистике шапки терминала (без плашки и цветных полос).
//
// Источник данных — тот же, что у HUD игрока: BunkerTimeManager (FormattedTime,
// OnMinuteChanged) и BunkerStoryProgress (CurrentDay, OnDayPassed). Своих счётчиков
// и таймеров у виджета нет, поэтому расхождение с плашкой StoryClockHUD исключено.
// Refresh() вызывается при активации ComputerOS (OnEnable) — при открытии рабочего стола
// на экране сразу точное время, даже если Time.timeScale уже стал 0.
//
// Видимость: только на рабочем столе. Пока открыто меню миссий или 3D-витрина магазина
// (а также когда ComputerOS закрыт / скрыт магазином), CanvasGroup.alpha = 0; при возврате
// на рабочий стол часы появляются снова и перечитывают время.
public class ComputerDesktopClock : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text label;
    [SerializeField] private ComputerUIController computerUI;
    [SerializeField] private MissionMenuController missionMenu;
    [SerializeField] private DroneShopController droneShop;
    [SerializeField] private BunkerTimeManager timeManager;
    [SerializeField] private BunkerStoryProgress storyProgress;

    [Header("Формат")]
    [Tooltip("0 — номер дня, 1 — время ЧЧ:ММ. Вся строка выводится в одну линию.")]
    [SerializeField] private string lineFormat = "ДЕНЬ {0}  |  {1}";
    [SerializeField] private string fallbackTime = "--:--";

    private bool subscribed;
    private bool shown;

    public bool IsShown => shown;

    private void Awake()
    {
        ResolveReferences();

        // До первого LateUpdate виджет не должен мелькать: ComputerOS активируется
        // в OpenDesktop(), и до проверки видимости на экран ничего не попадает.
        if (group != null)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
        Refresh();
    }

    private void Start()
    {
        // Страховка от порядка Awake: BunkerTimeManager выставляет стартовое время
        // в своём Awake, а ComputerOS активируется позже — к Start значение готово.
        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void LateUpdate()
    {
        bool shouldShow = computerUI != null && computerUI.IsOpen
            && (missionMenu == null || !missionMenu.IsOpen)
            && (droneShop == null || !droneShop.IsOpen);

        if (shouldShow == shown) return;

        shown = shouldShow;
        if (group != null)
        {
            group.alpha = shouldShow ? 1f : 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        // Возврат на рабочий стол: время могло измениться, пока виджет был скрыт.
        if (shouldShow) Refresh();
    }

    // Пересобирает одну строку «ДЕНЬ N  |  ЧЧ:ММ» из тех же данных, что и StoryClockHUD.
    public void Refresh()
    {
        if (timeManager == null) timeManager = FindAnyObjectByType<BunkerTimeManager>();
        if (storyProgress == null) storyProgress = FindAnyObjectByType<BunkerStoryProgress>();

        string time = timeManager != null ? timeManager.FormattedTime : fallbackTime;
        int day = storyProgress != null ? Mathf.Max(1, storyProgress.CurrentDay) : 1;

        if (label != null) label.text = string.Format(lineFormat, day, time);
    }

    // Единая точка разрешения ссылок: ComputerOS в сцене выключен, поэтому поиск
    // выполняется и в Awake, и в OnEnable — после активации объекта.
    private void ResolveReferences()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (computerUI == null) computerUI = GetComponentInParent<ComputerUIController>(true);
        if (missionMenu == null) missionMenu = FindAnyObjectByType<MissionMenuController>(FindObjectsInactive.Include);
        if (droneShop == null) droneShop = FindAnyObjectByType<DroneShopController>(FindObjectsInactive.Include);
        if (timeManager == null) timeManager = FindAnyObjectByType<BunkerTimeManager>();
        if (storyProgress == null) storyProgress = FindAnyObjectByType<BunkerStoryProgress>();

        if (label != null) return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text candidate in labels)
        {
            if (candidate == null || candidate.name != "Label") continue;
            label = candidate;
            break;
        }
    }

    private void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;

        if (timeManager != null) timeManager.OnMinuteChanged += HandleMinuteChanged;
        if (storyProgress != null) storyProgress.OnDayPassed += HandleDayPassed;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;

        if (timeManager != null) timeManager.OnMinuteChanged -= HandleMinuteChanged;
        if (storyProgress != null) storyProgress.OnDayPassed -= HandleDayPassed;
    }

    private void HandleMinuteChanged(int hour, int minute) => Refresh();
    private void HandleDayPassed(int day) => Refresh();
}
