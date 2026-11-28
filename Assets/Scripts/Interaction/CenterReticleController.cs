using UnityEngine;
using UnityEngine.UI;

// Центральная точка-прицел HUD бункера (InteractionCanvas/CenterReticle).
//
// Точка не делает собственный рейкаст: она читает PlayerInteractionDetector.HasInteractable,
// поэтому её «наведение» всегда совпадает с подсказкой [E] и работает только на объектах,
// которые действительно доступны игроку (стул в радиусе, терминал сидя, рация).
//
// Видимость: точка живёт на слое обычного HUD (сиблинг ниже модальных окон) и полностью
// скрывается, когда открыто любое окно BunkerModalStack (ComputerOS, миссии, магазин,
// пауза, настройки) или курсор разблокирован. Переходы alpha/масштаба — на
// Time.unscaledDeltaTime, поэтому состояние анимируется и при Time.timeScale = 0.
public class CenterReticleController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform reticle;
    [SerializeField] private Image dot;
    [SerializeField] private Image shadow;
    [SerializeField] private PlayerInteractionDetector detector;

    [Header("Покой")]
    [Tooltip("Масштаб контейнера в покое (точка ~4-5 px).")]
    [SerializeField] private float idleScale = 1f;
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color idleShadowColor = new Color(0f, 0f, 0f, 0.5f);

    [Header("Наведение на интерактивный объект")]
    [Tooltip("Масштаб контейнера при наведении (1.5-1.7x, точка ~7-8 px).")]
    [SerializeField] private float focusScale = 1.65f;
    [SerializeField] private Color focusColor = new Color(1f, 0.97f, 0.92f, 0.95f);
    [SerializeField] private Color focusShadowColor = new Color(0f, 0f, 0f, 0.7f);

    [Header("Сглаживание")]
    [Tooltip("Скорость экспоненциального сближения alpha/масштаба/цвета.")]
    [SerializeField] private float lerpSpeed = 14f;

    private float currentScale = 1f;

    private void OnEnable()
    {
        // Окно может открыться в том же кадре, когда Update прицела уже прошёл:
        // подписка на применённое состояние гасит точку синхронно, без «проблеска».
        BunkerModalStack.StateApplied += HandleStateApplied;
    }

    private void OnDisable()
    {
        BunkerModalStack.StateApplied -= HandleStateApplied;
    }

    private void HandleStateApplied()
    {
        if (!ShouldShow()) HideImmediate();
    }

    private void Awake()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (reticle == null) reticle = GetComponent<RectTransform>();
        if (dot == null) dot = FindImage("Dot");
        if (shadow == null) shadow = FindImage("Shadow");
        if (detector == null) detector = FindAnyObjectByType<PlayerInteractionDetector>();

        // Точка — декоративный HUD-элемент: клики мыши она не перехватывает никогда.
        if (group != null)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        currentScale = idleScale;
        ApplyVisuals(idleColor, idleShadowColor);
    }

    private void Update()
    {
        if (reticle == null) return;

        if (!ShouldShow())
        {
            HideImmediate();
            return;
        }

        if (group != null && group.alpha != 1f) group.alpha = 1f;

        if (detector == null) detector = FindAnyObjectByType<PlayerInteractionDetector>();

        bool focused = detector != null && detector.HasInteractable;

        float targetScale = focused ? focusScale : idleScale;
        Color targetColor = focused ? focusColor : idleColor;
        Color targetShadow = focused ? focusShadowColor : idleShadowColor;

        // Кадронезависимое сглаживание: exp(-k * dt) не зависит от частоты кадров
        // и работает на unscaled-времени (в бункере при открытых окнах timeScale = 0).
        float t = 1f - Mathf.Exp(-Mathf.Max(0f, lerpSpeed) * Time.unscaledDeltaTime);
        currentScale = Mathf.Lerp(currentScale, targetScale, t);

        reticle.localScale = new Vector3(currentScale, currentScale, 1f);
        ApplyVisuals(targetColor, targetShadow, t);
    }

    // Мгновенно гасит точку и возвращает её в состояние покоя. Вызывается и из
    // Update, и из BunkerModalStack.StateApplied — поэтому при открытии окна
    // точка не успевает мигнуть ни на один отрисованный кадр.
    public void HideImmediate()
    {
        currentScale = idleScale;

        if (group != null && group.alpha != 0f) group.alpha = 0f;

        if (reticle != null) reticle.localScale = new Vector3(idleScale, idleScale, 1f);

        ApplyVisuals(idleColor, idleShadowColor);
    }

    private bool ShouldShow()
    {
        // Любое модальное окно бункера: ComputerOS, миссии, магазин, пауза, настройки.
        if (BunkerModalStack.AnyOpen) return false;

        // Курсор разблокирован — игрок не управляет обзором от первого лица.
        if (Cursor.lockState != CursorLockMode.Locked) return false;

        return true;
    }

    private void ApplyVisuals(Color dotColor, Color shadowColor, float t = 1f)
    {
        if (dot != null) dot.color = Color.Lerp(dot.color, dotColor, t);
        if (shadow != null) shadow.color = Color.Lerp(shadow.color, shadowColor, t);
    }

    private Image FindImage(string childName)
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<Image>() : null;
    }
}
