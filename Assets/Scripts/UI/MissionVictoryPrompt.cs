using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Ненавязчивая плашка «миссия выполнена» для свободного осмотра после победы.
///
/// Создаётся в рантайме из MissionController (EnsureVictoryPrompt), поэтому сцена
/// не требует ручной привязки. Рисуется в стиле остальных IMGUI-элементов проекта
/// (MissionHud / ReconHUD / StrikeHUD): палитра UIColorPalette, масштаб и прозрачность
/// HUD из HudStyleService, шрифт субтитров из настроек.
///
/// Плашка сама читает клавишу перехода (Esc / Enter), чтобы миссия могла быть
/// завершена даже в сцене без MissionUIManager. MissionUIManager дополнительно
/// перехватывает Esc в этом состоянии, чтобы не открывать обычную паузу.
/// </summary>
public class MissionVictoryPrompt : MonoBehaviour
{
    [SerializeField] private MissionController missionController;

    [Header("Раскладка")]
    [SerializeField] private float topOffset = 64f;
    [SerializeField] private float panelWidth = 640f;
    [SerializeField] private float padding = 12f;
    [SerializeField] private float innerLeftPadding = 16f;
    [SerializeField] private float accentBarWidth = 5f;
    [SerializeField] private float rowGap = 2f;

    [Header("Появление")]
    [Tooltip("Пауза после победы, прежде чем плашка начнёт появляться.")]
    [SerializeField] private float appearanceDelay = 0.35f;
    [Tooltip("Длительность плавного появления плашки.")]
    [SerializeField] private float fadeDuration = 0.45f;

    [Header("Цвета")]
    [SerializeField] private Color panelColor = UIColorPalette.PanelBackground;
    [SerializeField] private Color headerColor = UIColorPalette.PanelHeader;
    [SerializeField] private Color accentColor = UIColorPalette.Success;
    [SerializeField] private Color titleColor = UIColorPalette.Success;
    [SerializeField] private Color hintColor = UIColorPalette.TextPrimary;
    [SerializeField] private Color dividerColor = UIColorPalette.Divider;

    private const string TitleText = "МИССИЯ ВЫПОЛНЕНА";
    private const string HintText = "Нажмите [Esc] для перехода к разбору";
    private const string AutoDebriefText = "Борт потерян — переход к разбору...";

    private Texture2D pixel;
    private GUIStyle titleStyle;
    private GUIStyle hintStyle;
    private int styledTitleSize;
    private int styledHintSize;
    private float nextResolveTime;

    /// <summary>Привязка из MissionController сразу после создания компонента.</summary>
    public void Bind(MissionController controller)
    {
        if (controller != null) missionController = controller;
    }

    private void Awake()
    {
        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    private void OnDestroy()
    {
        if (pixel == null) return;

        if (Application.isPlaying) Destroy(pixel);
        else DestroyImmediate(pixel);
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

    private void ResolveController()
    {
        if (missionController != null) return;
        if (Time.unscaledTime < nextResolveTime) return;

        nextResolveTime = Time.unscaledTime + 1f;
        missionController = FindAnyObjectByType<MissionController>();
    }

    private void OnGUI()
    {
        ResolveController();
        if (missionController == null || !missionController.IsAwaitingDebrief) return;
        if (MissionUIManager.IsHudHidden) return;
        if (GameStateMachine.Current != GameState.Gameplay) return;
        if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return;

        float fade = Mathf.Clamp01((missionController.VictoryHoldTime - appearanceDelay) / Mathf.Max(0.01f, fadeDuration));
        if (fade <= 0.001f) return;

        EnsureStyles();

        // Плашка живёт поверх HUD (меньше depth — выше слой IMGUI).
        int previousDepth = GUI.depth;
        GUI.depth = -20;

        Matrix4x4 previousMatrix = HudStyleService.Begin();

        float titleHeight = styledTitleSize + 6f;
        float hintHeight = styledHintSize + 6f;
        float panelHeight = padding * 2f + titleHeight + rowGap + hintHeight;

        float width = Mathf.Min(panelWidth, Mathf.Max(240f, Screen.width - 40f));
        float x = (Screen.width - width) * 0.5f;
        float y = Mathf.Clamp(topOffset, 8f, Mathf.Max(8f, Screen.height - panelHeight - 8f));

        Rect panel = new Rect(x, y, width, panelHeight);

        DrawRect(panel, WithFade(HudStyleService.ApplyAlpha(panelColor), fade));
        DrawRect(new Rect(panel.x, panel.y, panel.width, titleHeight + padding), WithFade(HudStyleService.ApplyAlpha(headerColor), fade));
        DrawRect(new Rect(panel.x, panel.y, accentBarWidth, panel.height), WithFade(HudStyleService.ApplyAlpha(accentColor), fade));
        DrawRect(new Rect(panel.x, panel.y, panel.width, 1f), WithFade(HudStyleService.ApplyAlpha(dividerColor), fade));
        DrawRect(new Rect(panel.x, panel.yMax - 1f, panel.width, 1f), WithFade(HudStyleService.ApplyAlpha(dividerColor), fade));

        float textX = panel.x + accentBarWidth + innerLeftPadding;
        float textWidth = Mathf.Max(40f, panel.width - accentBarWidth - innerLeftPadding * 2f);

        Rect titleRect = new Rect(textX, panel.y + padding, textWidth, titleHeight);
        Rect hintRect = new Rect(textX, titleRect.yMax + rowGap, textWidth, hintHeight);

        string hint = missionController.AutoDebriefPending ? AutoDebriefText : HintText;

        DrawLabel(titleRect, TitleText, titleStyle, titleColor, fade);
        DrawLabel(hintRect, hint, hintStyle, hintColor, fade);

        HudStyleService.End(previousMatrix);
        GUI.depth = previousDepth;
    }

    private void EnsureStyles()
    {
        int titleSize = ResolveTitleFontSize();
        int hintSize = Mathf.Clamp(Mathf.RoundToInt(titleSize * 0.7f), 10, 24);

        if (titleStyle != null && styledTitleSize == titleSize && styledHintSize == hintSize) return;

        styledTitleSize = titleSize;
        styledHintSize = hintSize;

        titleStyle = new GUIStyle
        {
            fontSize = titleSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        titleStyle.normal.textColor = Color.white;

        hintStyle = new GUIStyle
        {
            fontSize = hintSize,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft
        };
        hintStyle.normal.textColor = Color.white;
    }

    // Размер берём из настроек субтитров: плашка остаётся читаемой при любом разрешении.
    private static int ResolveTitleFontSize()
    {
        SettingsService service = SettingsService.Instance;
        int size = 20;

        if (service != null && service.Data != null && service.Data.gameplay != null)
            size = service.Data.gameplay.subtitleFontSize;

        return Mathf.Clamp(size, 14, 32);
    }

    private void DrawLabel(Rect rect, string text, GUIStyle style, Color color, float fade)
    {
        Color previous = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.7f * fade);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);

        GUI.color = new Color(color.r, color.g, color.b, color.a * fade);
        GUI.Label(rect, text, style);

        GUI.color = previous;
    }

    private void DrawRect(Rect rect, Color color)
    {
        if (pixel == null) return;

        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, pixel);
        GUI.color = previous;
    }

    private static Color WithFade(Color color, float fade)
    {
        color.a *= Mathf.Clamp01(fade);
        return color;
    }
}
