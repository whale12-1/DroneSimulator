using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Тактический HUD миссий в стиле бункера (ComputerOS / PausePanel):
// компактная горизонтальная панель внизу экрана.
//
//   ДРОНЫ                     ЗАДАЧА                        ВРЕМЯ
//   УДАРНЫЕ 2 / 4 · FPV-УДАРНЫЙ   1 / 2 · БТР ПРИКРЫТИЯ        03:47
//
// Канвас собирается в рантайме (ScreenSpaceOverlay, ScaleWithScreenSize 1920x1080,
// match 0.5), поэтому сцена не обрастает UI-иерархией, а размеры одинаковы на
// 1080p и 720p. Субтитры (150…260 px от низа) и баннеры этапов панель не перекрывает.
//
// Данные — только живые менеджеры сцены: DroneManager, TrainingManager,
// AmbushMissionDirector, MissionController. Строки пересобираются лишь при
// изменении значений, таймер — раз в секунду; на кадр аллокаций нет.
public sealed class MissionHud : MonoBehaviour
{
    [Header("Ссылки (необязательно: находятся автоматически)")]
    [SerializeField] private DroneManager droneManager;
    [SerializeField] private TrainingManager trainingManager;
    [SerializeField] private AmbushMissionDirector missionDirector;
    [SerializeField] private MissionController missionController;
    [SerializeField] private ScreenFader screenFader;

    [Header("Раскладка")]
    [SerializeField] private float bottomOffset = 16f;
    [SerializeField] private float barHeight = 46f;
    [SerializeField] private float sideMargin = 16f;

    private CanvasGroup group;
    private RectTransform canvasTransform;
    private TMP_Text dronesValue;
    private TMP_Text objectiveValue;
    private TMP_Text timerValue;
    private MissionUIManager missionUi;
    private bool built;

    // Кэш значений: строки пересобираются только при изменении.
    private int lastAliveStrike = -1;
    private int lastTotalStrike = -1;
    private string lastRole;
    private int lastObjectiveStage = -1;
    private int lastObjectiveStep = -1;
    private int lastObjectiveCurrent = -1;
    private int lastObjectiveTotal = -1;
    private bool lastChasePhase;
    private int lastTimerSeconds = -1;
    private bool lastGoalComplete;
    private bool isVisible = true;

    private void Awake()
    {
        ResolveReferences();
        Build();
    }

    private void OnEnable()
    {
        MissionUIManager.HudVisibilityChanged += HandleHudVisibilityChanged;
        ResolveReferences();
    }

    private void OnDisable()
    {
        MissionUIManager.HudVisibilityChanged -= HandleHudVisibilityChanged;
    }

    private void HandleHudVisibilityChanged(bool visible)
    {
        ApplyVisibility();
    }

    private void LateUpdate()
    {
        // Ссылки разрешаются один раз (Awake/OnEnable): объекты сцены статичны,
        // а FindAnyObjectByType каждый кадр стоил бы лишних обходов иерархии.
        ApplyVisibility();

        if (!isVisible) return;

        RefreshDrones();
        RefreshObjective();
        RefreshTimer();
    }

    // Единая точка применения видимости: и LateUpdate, и событие паузы.
    private void ApplyVisibility()
    {
        bool shouldShow = ShouldShow();
        if (shouldShow == isVisible) return;

        isVisible = shouldShow;
        if (group != null) group.alpha = shouldShow ? 1f : 0f;
    }

    private bool ShouldShow()
    {
        if (MissionUIManager.IsHudHidden) return false;
        if (GameStateMachine.Current != GameState.Gameplay) return false;
        if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return false;
        if (screenFader != null && screenFader.IsFading) return false;
        if (trainingManager != null && trainingManager.IsTransitioning) return false;
        if (missionController != null && missionController.IsAwaitingDebrief) return false;

        MissionUIManager ui = missionUi;
        if (ui != null && ui.IsModalOpen) return false;

        return true;
    }

    // ------------------------------------------------------------ данные

    private void RefreshDrones()
    {
        if (dronesValue == null || droneManager == null) return;

        int alive = droneManager.AliveStrikeDronesCount;
        int total = droneManager.StrikeSlotCount;
        string role = ResolveActiveRole();

        if (alive == lastAliveStrike && total == lastTotalStrike && role == lastRole) return;

        lastAliveStrike = alive;
        lastTotalStrike = total;
        lastRole = role;

        dronesValue.text = total > 0
            ? string.Concat("УДАРНЫЕ ", alive.ToString(), " / ", total.ToString(), " · ", role)
            : string.Concat("БОРТ · ", role);

        // Красный — когда остался последний ударный борт (и это не единственный
        // борт в принципе): решение принимается до потери последнего шанса.
        bool lastStrike = total > 1 && alive == 1;
        dronesValue.color = lastStrike ? TacticalUITheme.AccentRed : TacticalUITheme.TextPrimary;
    }

    private string ResolveActiveRole()
    {
        if (droneManager == null) return "НЕТ";

        GameObject active = droneManager.GetActiveDrone();
        if (active == null) return "НЕТ";

        DroneFlightController flight = active.GetComponent<DroneFlightController>();
        if (flight == null) flight = active.GetComponentInChildren<DroneFlightController>(true);

        if (flight != null && flight.droneType == DroneType.StrikeFPV) return "FPV-УДАРНЫЙ";
        if (flight != null && flight.droneType == DroneType.ReconDrop) return "РАЗВЕДЧИК";

        return "БОРТ";
    }

    private void RefreshObjective()
    {
        if (objectiveValue == null) return;

        int stage = 0;
        int step = 0;
        int current = 0;
        int total = 0;
        bool chase = false;
        bool complete = false;

        if (trainingManager != null)
        {
            stage = (int)trainingManager.Chapter;
            step = (int)trainingManager.Step;
            current = ObjectiveProgress(out total, out complete);
        }
        else if (missionController != null)
        {
            stage = -2;
            step = 0;
            chase = missionDirector != null && missionDirector.BtrDestroyed;
            current = missionController.DestroyedTargets;
            total = missionController.TargetCount;
            complete = total > 0 && current >= total;
        }

        if (stage == lastObjectiveStage && step == lastObjectiveStep && current == lastObjectiveCurrent
            && total == lastObjectiveTotal && chase == lastChasePhase && complete == lastGoalComplete)
            return;

        lastObjectiveStage = stage;
        lastObjectiveStep = step;
        lastObjectiveCurrent = current;
        lastObjectiveTotal = total;
        lastChasePhase = chase;
        lastGoalComplete = complete;

        objectiveValue.text = BuildObjectiveText(current, total, chase, complete);
        objectiveValue.color = complete ? TacticalUITheme.StatusCompleted : TacticalUITheme.TextPrimary;
    }

    private int ObjectiveProgress(out int total, out bool complete)
    {
        total = 0;
        complete = false;

        if (trainingManager == null) return 0;

        switch (trainingManager.Chapter)
        {
            case TrainingManager.TrainingChapter.Chapter1_Basics:
                if (trainingManager.Step == TrainingManager.TrainingStep.StrikeFlyGates)
                {
                    total = trainingManager.TotalGates;
                    return trainingManager.GatesPassed;
                }
                return 0;

            case TrainingManager.TrainingChapter.Chapter2_IndoorTarget:
                total = 1;
                return 0;

            case TrainingManager.TrainingChapter.Chapter3_Mangal:
                total = trainingManager.TotalModules;
                complete = trainingManager.DestroyedModules >= total;
                return trainingManager.DestroyedModules;

            default:
                complete = true;
                return 1;
        }
    }

    private string BuildObjectiveText(int current, int total, bool chase, bool complete)
    {
        if (trainingManager != null)
        {
            switch (trainingManager.Chapter)
            {
                case TrainingManager.TrainingChapter.Chapter1_Basics:
                    switch (trainingManager.Step)
                    {
                        case TrainingManager.TrainingStep.StartMotor:
                        case TrainingManager.TrainingStep.DisableHover:
                            return "ЭТАП 1 · ПОДГОТОВКА";
                        case TrainingManager.TrainingStep.ReconTakeoff:
                        case TrainingManager.TrainingStep.ReconHover:
                            return "ЭТАП 1 · ВЗЛЁТ";
                        case TrainingManager.TrainingStep.ReconZoom:
                        case TrainingManager.TrainingStep.ReconGimbal:
                        case TrainingManager.TrainingStep.ReconNightVision:
                            return "ЭТАП 1 · ОПТИКА";
                        case TrainingManager.TrainingStep.ReconTargetLock:
                            return "ЭТАП 1 · ЗАХВАТ ЦЕЛИ";
                        case TrainingManager.TrainingStep.SwitchToStrike:
                            return "ЭТАП 1 · СМЕНА БОРТА";
                        case TrainingManager.TrainingStep.StrikeFlyGates:
                            return string.Concat("ЭТАП 1 · КОЛЬЦА ", current.ToString(), " / ", total.ToString());
                        case TrainingManager.TrainingStep.StrikeDestroyTarget:
                            return "ЭТАП 1 · ТАРАН МАКЕТА";
                        case TrainingManager.TrainingStep.SwitchBackToRecon:
                        case TrainingManager.TrainingStep.ReconObjectiveControl:
                            return "ЭТАП 1 · СНИМОК ОБЛОМКОВ";
                        default:
                            return "ЭТАП 1 · ОБУЧЕНИЕ";
                    }

                case TrainingManager.TrainingChapter.Chapter2_IndoorTarget:
                    return "ЭТАП 2 · СКЛАД БК";

                case TrainingManager.TrainingChapter.Chapter3_Mangal:
                    return string.Concat("ЭТАП 3 · МОДУЛИ ", current.ToString(), " / ", total.ToString());

                default:
                    return "ОБУЧЕНИЕ ЗАВЕРШЕНО";
            }
        }

        if (trainingManager == null && missionController != null)
        {
            string phase = chase ? "ПОГОНЯ: РСЗО" : "УДАР: БТР ПРИКРЫТИЯ";

            // Прямой запуск сцены (без выбора миссии) не знает targetCount —
            // показываем только фазу, без «0 / 0».
            if (total <= 0) return phase;

            return string.Concat(current.ToString(), " / ", total.ToString(), " · ", phase);
        }

        return complete ? "ЗАДАЧА ВЫПОЛНЕНА" : "ЗАДАЧА";
    }

    private void RefreshTimer()
    {
        if (timerValue == null || missionController == null) return;

        // Прямой запуск сцены: MissionContext пуст, MissionController не знает
        // миссию — таймер честно показывает заглушку.
        if (missionController.Mission == null)
        {
            if (lastTimerSeconds == -2) return;

            lastTimerSeconds = -2;
            timerValue.text = "--:--";
            return;
        }

        int seconds = Mathf.Max(0, Mathf.FloorToInt(missionController.ElapsedTime));
        if (seconds == lastTimerSeconds) return;

        lastTimerSeconds = seconds;
        timerValue.text = string.Concat((seconds / 60).ToString("00"), ":", (seconds % 60).ToString("00"));
    }

    // ------------------------------------------------------------ сборка UI

    private void ResolveReferences()
    {
        if (droneManager == null) droneManager = FindAnyObjectByType<DroneManager>();
        if (trainingManager == null) trainingManager = FindAnyObjectByType<TrainingManager>(FindObjectsInactive.Include);
        if (missionDirector == null) missionDirector = FindAnyObjectByType<AmbushMissionDirector>(FindObjectsInactive.Include);
        if (missionController == null) missionController = FindAnyObjectByType<MissionController>();
        if (screenFader == null) screenFader = FindAnyObjectByType<ScreenFader>(FindObjectsInactive.Include);
        if (missionUi == null) missionUi = FindAnyObjectByType<MissionUIManager>(FindObjectsInactive.Include);
    }

    private void Build()
    {
        if (built) return;
        built = true;

        // Canvas живёт на дочернем объекте: у корневого GameObject сцены обычный
        // Transform, а Canvas требует RectTransform (на рантайме Transform не
        // заменяется автоматически).
        GameObject canvasGo = new GameObject("MissionHUDCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvasTransform = (RectTransform)canvasGo.transform;

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform bar = CreateRect("Bar", canvasTransform);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(sideMargin, bottomOffset);
        bar.offsetMax = new Vector2(-sideMargin, bottomOffset + barHeight);

        Image plate = AddImage(bar, "Plate", TacticalUITheme.PanelFill);
        Stretch(plate.rectTransform, 0f, 0f, 0f, 0f);

        Image accent = AddImage(bar, "Accent", TacticalUITheme.AccentRed);
        RectTransform accentRect = accent.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.offsetMin = new Vector2(0f, 0f);
        accentRect.offsetMax = new Vector2(3f, 0f);

        AddBorder(bar, "BorderTop", true, true);
        AddBorder(bar, "BorderBottom", true, false);
        AddBorder(bar, "BorderRight", false, true);

        RectTransform left = CreateSection(bar, "Drones", 0f, 0.33f, 16f);
        RectTransform center = CreateSection(bar, "Objective", 0.33f, 0.66f, 14f);
        RectTransform right = CreateSection(bar, "Timer", 0.66f, 1f, 14f);

        AddDivider(bar, 0.33f);
        AddDivider(bar, 0.66f);

        CreateCaption(left, "ДРОНЫ");
        dronesValue = CreateValue(left);

        CreateCaption(center, "ЗАДАЧА");
        objectiveValue = CreateValue(center);

        CreateCaption(right, "ВРЕМЯ");
        timerValue = CreateValue(right);
        timerValue.alignment = TextAlignmentOptions.MidlineRight;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private RectTransform CreateSection(RectTransform bar, string name, float minX, float maxX, float leftPadding)
    {
        RectTransform section = CreateRect(name, bar);
        section.anchorMin = new Vector2(minX, 0f);
        section.anchorMax = new Vector2(maxX, 1f);
        section.offsetMin = new Vector2(leftPadding, 0f);
        section.offsetMax = new Vector2(-leftPadding, 0f);
        return section;
    }

    private void AddDivider(RectTransform bar, float anchorX)
    {
        Image divider = AddImage(bar, "Divider", TacticalUITheme.Divider);
        RectTransform rect = divider.rectTransform;
        rect.anchorMin = new Vector2(anchorX, 0f);
        rect.anchorMax = new Vector2(anchorX, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1f, -16f);
        rect.anchoredPosition = Vector2.zero;
    }

    private void AddBorder(RectTransform bar, string name, bool horizontal, bool atTop)
    {
        Image border = AddImage(bar, name, TacticalUITheme.Divider);
        RectTransform rect = border.rectTransform;

        if (horizontal)
        {
            float y = atTop ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.sizeDelta = new Vector2(0f, 1f);
        }
        else
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(1f, 0f);
        }

        rect.anchoredPosition = Vector2.zero;
    }

    private void CreateCaption(RectTransform section, string text)
    {
        TMP_Text caption = CreateText(section, "Caption", TacticalUITheme.FontCaption, TacticalUITheme.TextCaption);
        caption.text = text;

        RectTransform rect = caption.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -4f);
        rect.sizeDelta = new Vector2(0f, 13f);
    }

    private TMP_Text CreateValue(RectTransform section)
    {
        TMP_Text value = CreateText(section, "Value", TacticalUITheme.FontBody, TacticalUITheme.TextPrimary);

        RectTransform rect = value.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -18f);
        rect.sizeDelta = new Vector2(0f, 20f);

        return value;
    }

    private TMP_Text CreateText(RectTransform parent, string name, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;

        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        text.characterSpacing = 1.2f;

        return text;
    }

    private static Image AddImage(RectTransform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
