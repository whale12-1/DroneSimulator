using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Реплика сюжета: кто говорит, что говорит, сколько держать на экране и
// опциональная озвучка. Редактируется в Inspector у BunkerStorySubtitles
// и у объектов-источников (кровать, рация).
[Serializable]
public class BunkerStoryLine
{
    public string speaker = "Персонаж";

    [TextArea(2, 4)]
    public string text;

    [Min(0.5f)]
    public float duration = 4f;

    public AudioClip voice;
}

// Канал субтитров бункера: очередь реплик, плавное появление/скрытие и
// озвучка (если клип назначен). Работает на unscaled-времени, поэтому
// реплика не «зависает», если открыть паузу.
public class BunkerStorySubtitles : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text lineText;

    [Header("Озвучка (опционально)")]
    [SerializeField] private AudioSource voiceSource;

    [Header("Настройки")]
    [SerializeField] private float defaultDuration = 4f;
    [SerializeField] private float fadeSpeed = 8f;
    [Tooltip("Отступ плашки от нижнего края, если она оказалась за пределами канваса.")]
    [SerializeField] private float defaultBottomOffset = 64f;
    [Tooltip("Считать время по unscaled-часам. В бункере выключено: пауза замораживает субтитры вместе с анимацией руки.")]
    [SerializeField] private bool useUnscaledTime = false;

    private readonly Queue<Entry> pending = new Queue<Entry>();
    private Coroutine pump;

    // Плашка субтитров: её высота подстраивается под двухстрочные реплики.
    private const float PlatePadding = 34f;
    private RectTransform plateRect;
    private float basePlateHeight = 132f;

    // Реплика, которая сейчас на экране: её callback вызывается даже при обрыве
    // через Hide(), иначе ожидания рации (IntroThenRing, HoldBriefingPose) повиснут.
    private Entry current;
    private bool hasCurrent;

    public bool IsPlaying { get; private set; }

    private struct Entry
    {
        public BunkerStoryLine line;
        public Action onFinished;
    }

    private void Awake()
    {
        if (group == null) group = GetComponent<CanvasGroup>();

        if (group != null)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        if (voiceSource != null)
        {
            voiceSource.playOnAwake = false;
            voiceSource.loop = false;
        }

        // Двухстрочные реплики командира не должны обрезаться: перенос слов
        // включён, текст не маскируется, а высота плашки подстраивается ниже.
        plateRect = transform as RectTransform;
        if (plateRect != null) basePlateHeight = plateRect.sizeDelta.y;

        if (lineText != null)
        {
            lineText.textWrappingMode = TextWrappingModes.Normal;
            lineText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private void Start()
    {
        EnsureOnScreenLayout();
    }

    // Страховка от «невидимых» субтитров: если якорь/смещение уводят плашку
    // за пределы канваса, возвращаем её к нижнему краю над SittingHint.
    // Именно так ломался вид: pivot внизу + anchoredPosition.y = -365 держали
    // плашку целиком ниже экрана, хотя alpha доходила до 1.
    private void EnsureOnScreenLayout()
    {
        RectTransform rect = transform as RectTransform;
        if (rect == null) return;

        RectTransform canvasRect = rect.parent as RectTransform;
        if (canvasRect == null) return;

        Rect area = canvasRect.rect;
        if (area.height < 1f) return;

        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, rect);

        bool belowScreen = bounds.max.y < area.yMin + 1f;
        bool aboveScreen = bounds.min.y > area.yMax - 1f;

        if (!belowScreen && !aboveScreen) return;

        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, defaultBottomOffset);

        Debug.Log($"[BunkerStorySubtitles] Плашка субтитров была за пределами канваса и возвращена к нижнему краю (y = {defaultBottomOffset}).", this);
    }

    // Ставит реплику в очередь. onFinished вызывается после скрытия строки —
    // так рация запускает звонок только после слов героя.
    // interrupt = true: новая приоритетная реплика (рация, сон) мгновенно снимает
    // старую строку и очищает очередь, чтобы не ждать устаревшие реплики.
    public void ShowLine(BunkerStoryLine line, Action onFinished = null, bool interrupt = false)
    {
        if (interrupt) Hide();

        if (line == null || string.IsNullOrWhiteSpace(line.text))
        {
            onFinished?.Invoke();
            return;
        }

        pending.Enqueue(new Entry { line = line, onFinished = onFinished });

        if (pump == null)
            pump = StartCoroutine(Pump());
    }

    // Немедленно скрывает субтитры и очищает очередь.
    public void Hide()
    {
        pending.Clear();
        StopPump();

        if (voiceSource != null && voiceSource.isPlaying)
            voiceSource.Stop();

        if (group != null) group.alpha = 0f;
        IsPlaying = false;

        // Оборванная реплика обязана завершить свой callback: на нём держатся
        // ожидания рации, иначе корутина висела бы вечно и рука не опускалась.
        if (hasCurrent)
        {
            Entry interrupted = current;
            current = default(Entry);
            hasCurrent = false;

            interrupted.onFinished?.Invoke();
        }
    }

    private void StopPump()
    {
        if (pump == null) return;

        StopCoroutine(pump);
        pump = null;
    }

    private IEnumerator Pump()
    {
        while (pending.Count > 0)
        {
            current = pending.Dequeue();
            hasCurrent = true;

            yield return ShowOne(current.line);

            Entry finished = current;
            current = default(Entry);
            hasCurrent = false;

            finished.onFinished?.Invoke();
        }

        pump = null;
    }

    private IEnumerator ShowOne(BunkerStoryLine line)
    {
        IsPlaying = true;

        if (speakerText != null) speakerText.text = line.speaker;
        if (lineText != null) lineText.text = line.text;

        FitPlateToText();

        float duration = line.duration > 0.01f ? line.duration : defaultDuration;

        if (voiceSource != null && line.voice != null)
        {
            voiceSource.clip = line.voice;
            voiceSource.Play();

            // Не обрезаем реплику, если озвучка длиннее текстового таймера.
            duration = Mathf.Max(duration, line.voice.length);
        }

        yield return FadeTo(1f);
        yield return Wait(duration);
        yield return FadeTo(0f);

        if (voiceSource != null) voiceSource.Stop();

        IsPlaying = false;
    }

    // Высота плашки подстраивается под фактический текст: двухстрочные реплики
    // командира выше стандартной однострочной и обрезаться не должны.
    private void FitPlateToText()
    {
        if (plateRect == null || lineText == null) return;

        float width = lineText.rectTransform.rect.width;
        if (width <= 1f) return;

        float textHeight = lineText.GetPreferredValues(lineText.text, width, 0f).y;
        float speakerHeight = speakerText != null ? speakerText.preferredHeight : 0f;

        float needed = textHeight + speakerHeight + PlatePadding;
        float target = Mathf.Max(basePlateHeight, needed);

        if (Mathf.Abs(plateRect.sizeDelta.y - target) > 0.5f)
            plateRect.sizeDelta = new Vector2(plateRect.sizeDelta.x, target);
    }

    // Пауза реплики. В бункере время scaled: пауза замораживает и субтитр,
    // и анимацию руки с рацией одновременно. useUnscaledTime оставлен для сцен,
    // где timeScale = 0 — нормальное рабочее состояние.
    private IEnumerator Wait(float seconds)
    {
        float duration = Mathf.Max(0.2f, seconds);

        if (useUnscaledTime)
        {
            yield return new WaitForSecondsRealtime(duration);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator FadeTo(float target)
    {
        if (group == null) yield break;

        while (!Mathf.Approximately(group.alpha, target))
        {
            float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            group.alpha = Mathf.MoveTowards(group.alpha, target, deltaTime * fadeSpeed);
            yield return null;
        }

        group.alpha = target;
    }
}
