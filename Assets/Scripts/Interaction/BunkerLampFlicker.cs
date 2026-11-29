using UnityEngine;

// Редкое «живое» мерцание потолочной лампы бункера.
//
// ЖЕЛЕЗНОЕ ПРАВИЛО: скрипт пишет ТОЛЬКО light.intensity. Ни цвет, ни range,
// ни тени, ни transform не меняются — все настройки света в сцене остаются
// ровно такими, как их выставили вручную. В Awake() текущая интенсивность
// запоминается как baseIntensity, и в любой момент вне короткой серии лампа
// горит ровно на ней.
//
// Сценарий: случайная пауза 8–22 с ровного света → серия из 2–4 быстрых
// просадок до 35–70 % яркости длительностью 0.04–0.12 с с короткими возвратами
// → гарантированный возврат к baseIntensity.
//
// Время считается по Time.deltaTime, поэтому на паузе (Time.timeScale = 0)
// мерцание замирает вместе с игрой. OnDisable/OnDestroy возвращают лампу к
// baseIntensity, чтобы выключение компонента не оставляло её «просевшей».
public class BunkerLampFlicker : MonoBehaviour
{
    [Header("Лампа")]
    [Tooltip("Источник света. Пусто — берётся Light на этом же объекте.")]
    [SerializeField] private Light target;

    [Header("Пауза между сериями (сек)")]
    [SerializeField] private float minIdleSeconds = 8f;
    [SerializeField] private float maxIdleSeconds = 22f;

    [Header("Серия просадок")]
    [SerializeField] private int minDips = 2;
    [SerializeField] private int maxDips = 4;
    [Tooltip("Длительность одной просадки, сек.")]
    [SerializeField] private float minDipDuration = 0.04f;
    [SerializeField] private float maxDipDuration = 0.12f;
    [Tooltip("Глубина просадки, доля от baseIntensity.")]
    [Range(0f, 1f)]
    [SerializeField] private float minDipFactor = 0.35f;
    [Range(0f, 1f)]
    [SerializeField] private float maxDipFactor = 0.70f;
    [Tooltip("Короткий возврат к ровному свету между просадками, сек.")]
    [SerializeField] private float minGapSeconds = 0.03f;
    [SerializeField] private float maxGapSeconds = 0.08f;

    private float baseIntensity = 1f;
    private float idleTimer;
    private float stepTimer;
    private int dipsLeft;
    private bool seriesActive;
    private bool inDip;

    private void Awake()
    {
        if (target == null) target = GetComponent<Light>();
        if (target != null) baseIntensity = target.intensity;

        ScheduleNextSeries();
    }

    private void OnEnable()
    {
        if (target == null) target = GetComponent<Light>();
        if (target != null) target.intensity = baseIntensity;

        CancelSeries();
        ScheduleNextSeries();
    }

    private void OnDisable()
    {
        if (target != null) target.intensity = baseIntensity;
    }

    private void OnDestroy()
    {
        if (target != null) target.intensity = baseIntensity;
    }

    private void Update()
    {
        if (target == null) return;

        // На паузе Time.deltaTime = 0 — мерцание замирает без отдельных проверок.
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        if (!seriesActive)
        {
            idleTimer -= deltaTime;
            if (idleTimer > 0f) return;

            StartSeries();
            return;
        }

        stepTimer -= deltaTime;
        if (stepTimer > 0f) return;

        AdvanceSeries();
    }

    // ------------------------------------------------------------ сценарий мерцания

    private void ScheduleNextSeries()
    {
        float min = Mathf.Max(0.1f, Mathf.Min(minIdleSeconds, maxIdleSeconds));
        float max = Mathf.Max(min, Mathf.Max(minIdleSeconds, maxIdleSeconds));

        idleTimer = Random.Range(min, max);
    }

    private void StartSeries()
    {
        int low = Mathf.Max(1, Mathf.Min(minDips, maxDips));
        int high = Mathf.Max(low, Mathf.Max(minDips, maxDips));

        dipsLeft = Random.Range(low, high + 1);
        seriesActive = true;
        inDip = false;

        StartDip();
    }

    private void StartDip()
    {
        if (dipsLeft > 0) dipsLeft--;

        inDip = true;

        float factorHigh = Mathf.Clamp01(Mathf.Max(minDipFactor, maxDipFactor));
        float factorLow = Mathf.Clamp01(Mathf.Min(minDipFactor, maxDipFactor));

        target.intensity = baseIntensity * Random.Range(factorLow, factorHigh);

        float durationLow = Mathf.Max(0.01f, Mathf.Min(minDipDuration, maxDipDuration));
        float durationHigh = Mathf.Max(durationLow, Mathf.Max(minDipDuration, maxDipDuration));

        stepTimer = Random.Range(durationLow, durationHigh);
    }

    private void AdvanceSeries()
    {
        if (inDip)
        {
            // Просадка закончилась — короткий ровный свет перед следующей.
            inDip = false;
            target.intensity = baseIntensity;

            float gapLow = Mathf.Max(0.01f, Mathf.Min(minGapSeconds, maxGapSeconds));
            float gapHigh = Mathf.Max(gapLow, Mathf.Max(minGapSeconds, maxGapSeconds));

            stepTimer = Random.Range(gapLow, gapHigh);
            return;
        }

        if (dipsLeft > 0)
        {
            StartDip();
            return;
        }

        FinishSeries();
    }

    private void FinishSeries()
    {
        seriesActive = false;
        inDip = false;

        // Гарантированный возврат ровно к запомненной яркости.
        target.intensity = baseIntensity;

        ScheduleNextSeries();
    }

    private void CancelSeries()
    {
        seriesActive = false;
        inDip = false;
        dipsLeft = 0;
        stepTimer = 0f;
    }
}
