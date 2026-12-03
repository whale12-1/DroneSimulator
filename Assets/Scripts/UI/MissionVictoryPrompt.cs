using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Ненавязчивая плашка «миссия выполнена» для свободного осмотра после победы.
///
/// Создаётся в рантайме из MissionController (EnsureVictoryPrompt), поэтому сцена
/// не требует ручной привязки. Рисуется на собственном Canvas в стиле бункера
/// (тёмная пластина, тонкая рамка, зелёный акцент, TMP LiberationSans SDF):
/// раньше это был IMGUI с системным шрифтом, который выбивался из общего UI.
///
/// Плашка сама читает клавишу перехода (Esc / Enter), чтобы миссия могла быть
/// завершена даже в сцене без MissionUIManager. MissionUIManager дополнительно
/// перехватывает Esc в этом состоянии, чтобы не открывать обычную паузу.
public class MissionVictoryPrompt : MonoBehaviour
{
    [SerializeField] private MissionController missionController;

    [Header("Раскладка")]
    [SerializeField] private float topOffset = 64f;
    [SerializeField] private float panelWidth = 640f;
    [SerializeField] private float panelHeight = 92f;

    [Header("Появление")]
    [Tooltip("Пауза после победы, прежде чем плашка начнёт появляться.")]
    [SerializeField] private float appearanceDelay = 0.35f;
    [Tooltip("Длительность плавного появления плашки.")]
    [SerializeField] private float fadeDuration = 0.45f;

    private const string TitleText = "МИССИЯ ВЫПОЛНЕНА";
    private const string HintText = "Нажмите [Esc] для перехода к разбору";
    private const string AutoDebriefText = "Борт потерян — переход к разбору...";

    private CanvasGroup group;
    private TMP_Text hintLabel;
    private float nextResolveTime;
    private bool built;

    /// <summary>Привязка из MissionController сразу после создания компонента.</summary>
    public void Bind(MissionController controller)
    {
        if (controller != null) missionController = controller;
    }

    private void Awake()
    {
        Build();
        if (group != null) group.alpha = 0f;
    }

    private void Update()
    {
        ResolveController();
        if (missionController == null || !missionController.IsAwaitingDebrief) return;

        // После победы дебрифинг открывается клавишей; обычная пауза в этом
        // состоянии недоступна (Esc перехватывают и здесь, и MissionUIManager).
        if (GameStateMachine.Current != GameState.Gameplay) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        bool confirm = keyboard.escapeKey.wasPressedThisFrame
                       || keyboard.enterKey.wasPressedThisFrame
                       || keyboard.numpadEnterKey.wasPressedThisFrame;

        if (confirm) missionController.ConfirmDebrief();
    }

    private void LateUpdate()
    {
        ResolveController();
        if (group == null) return;

        bool show = missionController != null
                    && missionController.IsAwaitingDebrief
                    && GameStateMachine.Current == GameState.Gameplay
                    && !MissionUIManager.IsHudHidden
                    && (SceneLoader.Instance == null || !SceneLoader.Instance.IsLoading);

        float fade = show
            ? Mathf.Clamp01((missionController.VictoryHoldTime - appearanceDelay) / Mathf.Max(0.01f, fadeDuration))
            : 0f;

        group.alpha = fade;

        if (fade > 0.001f && hintLabel != null)
            hintLabel.text = missionController.AutoDebriefPending ? AutoDebriefText : HintText;
    }

    private void ResolveController()
    {
        if (missionController != null) return;
        if (Time.unscaledTime < nextResolveTime) return;

        nextResolveTime = Time.unscaledTime + 1f;
        missionController = FindAnyObjectByType<MissionController>();
    }

    // ------------------------------------------------------------ сборка UI

    private void Build()
    {
        if (built) return;
        built = true;

        // Canvas — на дочернем объекте: у MissionManager обычный Transform,
        // а Canvas требует RectTransform (в рантайме Transform не подменяется).
        GameObject canvasGo = new GameObject("VictoryPromptCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        RectTransform canvasTransform = (RectTransform)canvasGo.transform;

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        group = canvasGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        RectTransform panel = CreateRect("Panel", canvasTransform);
        panel.anchorMin = new Vector2(0.5f, 1f);
        panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -Mathf.Max(8f, topOffset));
        panel.sizeDelta = new Vector2(panelWidth, panelHeight);

        Image plate = CreateImage(panel, "Plate", new Color(0.045f, 0.05f, 0.055f, 0.93f));
        Stretch(plate.rectTransform);

        Image accent = CreateImage(panel, "Accent", new Color(0.55f, 0.72f, 0.45f, 1f));
        RectTransform accentRect = accent.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.offsetMin = Vector2.zero;
        accentRect.offsetMax = new Vector2(3f, 0f);

        Image border = CreateImage(panel, "BorderTop", new Color(1f, 1f, 1f, 0.16f));
        RectTransform br = border.rectTransform;
        br.anchorMin = new Vector2(0f, 1f);
        br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f);
        br.sizeDelta = new Vector2(0f, 1f);
        br.anchoredPosition = Vector2.zero;

        Image borderBottom = CreateImage(panel, "BorderBottom", new Color(1f, 1f, 1f, 0.16f));
        RectTransform bbr = borderBottom.rectTransform;
        bbr.anchorMin = new Vector2(0f, 0f);
        bbr.anchorMax = new Vector2(1f, 0f);
        bbr.pivot = new Vector2(0.5f, 0f);
        bbr.sizeDelta = new Vector2(0f, 1f);
        bbr.anchoredPosition = Vector2.zero;

        TMP_Text title = CreateText(panel, "Title", 20f, new Color(0.55f, 0.72f, 0.45f, 1f), FontStyles.Bold);
        title.text = TitleText;
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -14f);
        titleRect.sizeDelta = new Vector2(-48f, 24f);

        hintLabel = CreateText(panel, "Hint", 14f, new Color(1f, 1f, 1f, 0.85f), FontStyles.Normal);
        hintLabel.text = HintText;
        RectTransform hintRect = hintLabel.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 1f);
        hintRect.anchorMax = new Vector2(1f, 1f);
        hintRect.pivot = new Vector2(0.5f, 1f);
        hintRect.anchoredPosition = new Vector2(0f, -44f);
        hintRect.sizeDelta = new Vector2(-48f, 20f);
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image CreateImage(RectTransform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text CreateText(RectTransform parent, string name, float size, Color color, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;

        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.characterSpacing = 1.2f;
        text.raycastTarget = false;

        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
