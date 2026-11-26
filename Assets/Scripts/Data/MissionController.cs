using System.Collections;
using UnityEngine;

public class MissionController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private DroneManager droneManager;
    [SerializeField] private Transform reachPointTarget; // Для миссии ReachPoint
    [SerializeField] private float reachRadius = 10f;

    [Header("Управление завершением")]
    [Tooltip("Если true, MissionController сам завершает миссию по условиям. Внешний директор (например AmbushMissionDirector) выставляет false и завершает миссию через CompleteMission().")]
    public bool autoComplete = true;

    [Header("Победа: свободный осмотр перед дебрифингом")]
    [Tooltip("Если true, успех не открывает дебрифинг мгновенно: игрок остаётся в управлении и переходит к разбору клавишей (Esc/Enter). Включается директором миссии (AmbushMissionDirector).")]
    public bool holdDebriefOnSuccess = false;
    [Tooltip("Пауза перед автоматическим дебрифингом, если после победы потерян последний борт и переключиться не на что.")]
    [SerializeField] private float victoryLossAutoDebriefDelay = 2.5f;

    private MissionDefinition mission;
    private int destroyedTargets;
    private float startTime;
    private bool isEnded;

    // Свободный осмотр после победы: результат зафиксирован, но FSM ещё в Gameplay.
    private bool awaitingDebrief;
    private int pendingTargetsDestroyed;
    private float settledElapsedTime = -1f;
    private float victoryHoldStartTime;
    private Coroutine autoDebriefRoutine;
    private MissionVictoryPrompt victoryPrompt;

    public MissionDefinition Mission => mission;

    public int DestroyedTargets => destroyedTargets;

    public int TargetCount => mission != null ? mission.targetCount : 0;

    public bool IsEnded => isEnded;

    /// <summary>Победа зафиксирована, дебрифинг ждёт подтверждения игрока (свободный осмотр).</summary>
    public bool IsAwaitingDebrief => awaitingDebrief;

    /// <summary>Запущен таймер автоматического дебрифинга (после победы потерян последний борт).</summary>
    public bool AutoDebriefPending => autoDebriefRoutine != null;

    /// <summary>Сколько секунд длится свободный осмотр (unscaled) — для плавного появления плашки.</summary>
    public float VictoryHoldTime => awaitingDebrief ? Mathf.Max(0f, Time.unscaledTime - victoryHoldStartTime) : 0f;

    // После победы таймер замирает на моменте победы: свободный полёт не портит статистику.
    public float ElapsedTime => settledElapsedTime >= 0f
        ? settledElapsedTime
        : Mathf.Max(0f, Time.time - startTime);

    public float TimeLimit => mission != null ? mission.timeLimit : 0f;

    public float TimeRemaining
    {
        get
        {
            if (mission == null || mission.timeLimit <= 0f) return -1f;
            return Mathf.Max(0f, mission.timeLimit - ElapsedTime);
        }
    }

    private void Awake()
    {
        // Прямой старт сцены (без Boot) оставлял FSM в Boot — тогда дебриф не
        // открывался: переход Boot → Debrief запрещён матрицей состояний.
        GameStateBootstrap.EnsureGameplayState();

        mission = MissionContext.Current;
        startTime = Time.time;
        isEnded = false;
        awaitingDebrief = false;
        settledElapsedTime = -1f;
        autoDebriefRoutine = null;
        pendingTargetsDestroyed = 0;
    }

    private void Start()
    {
        // Выбор дрона выполняем в Start, когда DroneManager уже построил пул activeSlots в Awake.
        if (mission != null && mission.defaultDrone != null && droneManager != null)
            droneManager.SelectByConfig(mission.defaultDrone);
    }

    private void OnEnable()
    {
        GameEvents.VehicleDestroyed += OnVehicleDestroyed;
        GameEvents.DroneExploded += OnDroneDestroyed;
    }

    private void OnDisable()
    {
        GameEvents.VehicleDestroyed -= OnVehicleDestroyed;
        GameEvents.DroneExploded -= OnDroneDestroyed;
    }

    private void Update()
    {
        if (mission == null || isEnded) return;

        // Победа уже зафиксирована — идёт свободный осмотр: таймеры и условия
        // поражения больше не работают, дебрифинг открывает игрок.
        if (awaitingDebrief) return;

        // Внешний директор (AmbushMissionDirector) ведёт миссию сам — не завершаем её здесь.
        if (!autoComplete) return;

        if (mission.timeLimit > 0 && mission.objectiveType != MissionObjectiveType.SurviveTime)
        {
            if (Time.time - startTime > mission.timeLimit)
            {
                EndMission(MissionResult.Failed);
                return;
            }
        }

        CheckWinCondition();
    }

    private void CheckWinCondition()
    {
        switch (mission.objectiveType)
        {
            case MissionObjectiveType.DestroyAllTargets:
                if (destroyedTargets >= mission.targetCount)
                    EndMission(MissionResult.Success);
                break;

            case MissionObjectiveType.SurviveTime:
                if (Time.time - startTime >= mission.timeLimit)
                    EndMission(MissionResult.Success);
                break;

            case MissionObjectiveType.ReachPoint:
                if (reachPointTarget != null && droneManager != null)
                {
                    float dist = Vector3.Distance(droneManager.transform.position, reachPointTarget.position);
                    if (dist <= reachRadius) EndMission(MissionResult.Success);
                }
                break;
        }
    }

    private void OnVehicleDestroyed(VehicleHealth v)
    {
        if (mission == null || mission.objectiveType != MissionObjectiveType.DestroyAllTargets) return;

        TargetObject target = v.GetComponent<TargetObject>();

        if (target != null && target.isHostile)
        {
            destroyedTargets++;
            Debug.Log($"[Mission] Цель уничтожена! Прогресс: {destroyedTargets} / {mission.targetCount}");
        }
        else
        {
            Debug.Log("[Mission] Уничтожен не-целевой объект. В прогресс не идёт.");
        }
    }

    private void OnDroneDestroyed(Vector3 pos, MonoBehaviour drone)
    {
        if (isEnded) return; // Если миссия уже завершена, крушение игнорируем

        // Потеря борта сама по себе НЕ останавливает миссию: DroneManager уже
        // переключил управление на следующий живой борт. Раньше здесь на каждый
        // крах открывалась панель краха (Time.timeScale = 0 + AudioListener.pause),
        // из-за чего игра замирала без видимого UI.
        int alive = droneManager != null ? droneManager.GetAliveDronesCount() : 0;

        // Победа уже зафиксирована: поражения нет, но если летать больше не на чем —
        // через короткую паузу сами открываем дебрифинг с результатом «победа».
        // Проверка стоит ДО guard-а mission == null: при прямом запуске сцены
        // MissionContext пуст, и защита от зависания обязана работать всё равно.
        if (awaitingDebrief)
        {
            if (droneManager != null && alive <= 0)
            {
                Debug.Log($"[MissionController] Победа уже зафиксирована, но потерян последний борт. Дебрифинг через {victoryLossAutoDebriefDelay:F1} с (результат — победа).");
                ScheduleAutoDebrief();
            }
            else
            {
                Debug.Log($"[MissionController] Борт потерян после победы, осталось живых: {alive}.");
            }
            return;
        }

        if (mission == null) return;

        if (alive > 0)
        {
            Debug.Log($"[MissionController] Борт потерян, осталось живых: {alive}. Продолжаем без паузы.");
            return;
        }

        // Потерян последний борт: обучение заменяет его само (TrainingManager),
        // в остальных миссиях поражение фиксирует LateUpdate() → Debrief.
        Debug.Log("[MissionController] Потерян последний борт. Поражение.");
    }

    private void LateUpdate()
    {
        if (isEnded) return;

        // Свободный осмотр после победы: поражения нет, но если летать больше не на чем
        // (последний борт разбит) — через короткую паузу сами открываем дебрифинг
        // с результатом «победа». Проверка идёт в LateUpdate: DroneManager обнуляет
        // слот борта уже ПОСЛЕ обработчика GameEvents.DroneExploded, поэтому счётчик
        // живых бортов в самом событии отстаёт на единицу.
        if (awaitingDebrief)
        {
            if (droneManager != null && droneManager.GetAliveDronesCount() <= 0 && autoDebriefRoutine == null)
            {
                Debug.Log($"[MissionController] Победа уже зафиксирована, но потерян последний борт. Дебрифинг через {victoryLossAutoDebriefDelay:F1} с (результат — победа).");
                ScheduleAutoDebrief();
            }
            return;
        }

        if (mission == null || droneManager == null) return;

        if (droneManager.GetAliveDronesCount() <= 0)
        {
            // Единственный путь поражения по бортам: запись прогресса + Debrief.
            // Панель краха не используется, чтобы не дублировать экран итогов.
            EndMission(MissionResult.Failed);
        }
    }

    /// <summary>
    /// Публичный способ завершить миссию извне (например, из AmbushMissionDirector).
    /// Успех при включённом holdDebriefOnSuccess не открывает дебрифинг сразу:
    /// результат фиксируется, игрок продолжает полёт до подтверждения (Esc/Enter).
    /// </summary>
    public void CompleteMission(MissionResult result, int targetsDestroyed)
    {
        if (isEnded) return;

        if (result == MissionResult.Success && holdDebriefOnSuccess)
        {
            BeginVictoryHold(targetsDestroyed);
            return;
        }

        EndMission(result, targetsDestroyed);
    }

    /// <summary>
    /// Игрок подтвердил переход к разбору после победы (Esc/Enter).
    /// Возвращает true, если дебрифинг действительно открыт этим вызовом.
    /// </summary>
    public bool ConfirmDebrief()
    {
        if (isEnded) return true;
        if (!awaitingDebrief) return false;

        CancelPendingAutoDebrief();
        EndMission(MissionResult.Success, pendingTargetsDestroyed);
        return true;
    }

    // Победа зафиксирована: условия поражения и таймеры останавливаются,
    // но игра не ставится на паузу — игрок осматривает результат.
    private void BeginVictoryHold(int targetsDestroyed)
    {
        if (isEnded || awaitingDebrief) return;

        awaitingDebrief = true;
        pendingTargetsDestroyed = Mathf.Max(0, targetsDestroyed);
        victoryHoldStartTime = Time.unscaledTime;
        settledElapsedTime = Mathf.Max(0f, Time.time - startTime);

        EnsureVictoryPrompt();

        Debug.Log($"[MissionController] Победа зафиксирована ({settledElapsedTime:F1} с). Свободный осмотр: дебрифинг — по Esc/Enter.");
    }

    private void ScheduleAutoDebrief()
    {
        if (autoDebriefRoutine != null) return;
        autoDebriefRoutine = StartCoroutine(AutoDebriefAfterDroneLoss());
    }

    private IEnumerator AutoDebriefAfterDroneLoss()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, victoryLossAutoDebriefDelay));

        autoDebriefRoutine = null;
        ConfirmDebrief();
    }

    private void CancelPendingAutoDebrief()
    {
        if (autoDebriefRoutine == null) return;

        StopCoroutine(autoDebriefRoutine);
        autoDebriefRoutine = null;
    }

    // Плашка свободного осмотра создаётся в рантайме: сцена миссии не требует
    // ручной привязки, а в миссиях без holdDebriefOnSuccess компонент не появляется.
    private void EnsureVictoryPrompt()
    {
        if (victoryPrompt != null) return;

        victoryPrompt = GetComponent<MissionVictoryPrompt>();
        if (victoryPrompt == null) victoryPrompt = gameObject.AddComponent<MissionVictoryPrompt>();

        victoryPrompt.Bind(this);
    }

    private void EndMission(MissionResult result)
    {
        EndMission(result, destroyedTargets);
    }

    private void EndMission(MissionResult result, int targetsDestroyed)
    {
        if (isEnded) return;
        isEnded = true;
        awaitingDebrief = false;
        CancelPendingAutoDebrief();

        // При подтверждении победы берём время, зафиксированное в момент победы,
        // а не время окончания свободного осмотра.
        if (settledElapsedTime < 0f)
            settledElapsedTime = Mathf.Max(0f, Time.time - startTime);

        float timeElapsed = settledElapsedTime;
        MissionContext.MarkResult(result, targetsDestroyed, timeElapsed);

        if (mission != null)
            ProgressService.RecordResult(mission, result, timeElapsed, targetsDestroyed);

        // Из паузы прямой переход в Debrief матрицей запрещён: сначала Gameplay.
        if (GameStateMachine.Current == GameState.Paused && GameStateMachine.CanTransitionTo(GameState.Gameplay))
            GameStateMachine.TransitionTo(GameState.Gameplay);

        GameStateMachine.TransitionTo(GameState.Debrief);
    }
}
