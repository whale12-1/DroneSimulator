using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class AmbushMissionDirector : MonoBehaviour
{
    [Header("Ссылки на объекты сцены")]
    [SerializeField] private DroneFlightController reconDrone;
    [SerializeField] private VehicleHealth btrHealth;
    [SerializeField] private VehicleHealth himarsHealth;
    [SerializeField] private VehiclePatrol btrPatrol;
    [SerializeField] private VehiclePatrol himarsPatrol;
    [SerializeField] private VehicleSmartAI btrAI;
    [SerializeField] private HimarsStrike himarsStrike;
    [SerializeField] private Transform himarsEscapePoint;
    [SerializeField] private float himarsRetreatSpeed = 40f; // Скорость отступления

    [Header("Интеграция с MissionController")]
    [Tooltip("MissionController на объекте MissionManager. Если не назначено, найдётся автоматически.")]
    [SerializeField] private MissionController missionController;

    [Header("Поражение по бортам")]
    [Tooltip("DroneManager сцены. Если не назначено, найдётся автоматически.")]
    [SerializeField] private DroneManager droneManager;
    [Tooltip("Через сколько секунд после потери всех ударных бортов подтверждается провал. Должно совпадать с MissionController.strikeDepletedDefeatDelay: за это время последний борт ещё может уничтожить цель, и миссия закончится победой.")]
    [SerializeField] private float strikeDepletedReportDelay = 2f;

    [Header("UI (Титры)")]
    [SerializeField] private GameObject subtitlePanel;
    [SerializeField] private TMP_Text subtitleText;

    [Header("Обратная связь по попаданиям")]
    [Tooltip("Минимальный интервал между репликами о попадании в одну машину, сек.")]
    [SerializeField] private float hitReportCooldown = 2.5f;
    [Tooltip("Длительность реплики о попадании, сек.")]
    [SerializeField] private float hitReportDuration = 2.5f;

    // Очередь титров: событийные реплики (остановка РСЗО) не должны перебивать
    // титр, который игрок ещё читает, — каждое сообщение ждёт своей очереди.
    private readonly Queue<SubtitleRequest> pendingSubtitles = new Queue<SubtitleRequest>();
    private bool subtitleQueueRunning;
    private float subtitleHideAt;

    private struct SubtitleRequest
    {
        public string text;
        public float duration;
        public bool force;
    }

    private bool btrDestroyed = false;
    private bool missionEnded = false;
    private bool himarsStopReported = false;

    // Кэш прочности: реплика о попадании показывается по факту падения HP.
    private float btrMaxHealth = -1f;
    private float himarsMaxHealth = -1f;
    private float lastBtrHealth = -1f;
    private float lastHimarsHealth = -1f;
    private float nextHitReportAt;

    // Подтверждение провала по бортам: таймер идёт только пока ударных нет,
    // а цели живы (последний борт мог успеть уничтожить РСЗО).
    private float strikeDepletedTimer = -1f;
    private bool strikeDepletedReported;

    // ------------------------------------------------------------ состояние для HUD

    /// <summary>БТР прикрытия уничтожен — цель сменилась на отступающую РСЗО.</summary>
    public bool BtrDestroyed => btrDestroyed;

    /// <summary>Фаза «погоня»: БТР уничтожен, РСЗО отступает.</summary>
    public bool ChasePhase => btrDestroyed && !missionEnded;

    /// <summary>Текущее здоровье РСЗО (0 — уничтожена).</summary>
    public float HimarsHealth => himarsHealth != null ? himarsHealth.currentHealth : 0f;

    // Результат, который передадим в MissionController после короткой паузы с титрами.
    private MissionResult pendingResult;
    private int pendingTargetsDestroyed;

    private void Start()
    {
        // Находим MissionController и отключаем его автозавершение:
        // этой миссией управляет AmbushMissionDirector (свой сценарий "БТР -> погоня за РСЗО").
        if (missionController == null)
            missionController = FindFirstObjectByType<MissionController>();

        if (droneManager == null)
            droneManager = FindFirstObjectByType<DroneManager>();

        // Причина прошлого поражения не должна «протекать» в новый запуск
        // (рестарт миссии перезагружает сцену без MissionContext.Begin).
        MissionContext.SetFailureReason(null);

        if (missionController != null)
        {
            missionController.autoComplete = false;

            // После победы дебрифинг не открывается сам: игрок продолжает полёт
            // и переходит к разбору клавишей (Esc/Enter) — см. MissionController.
            missionController.holdDebriefOnSuccess = true;
        }

        ValidateReferences();
        CacheVehicleHealth();

        // До первого реального сообщения плашка скрыта целиком, включая текст:
        // пустой чёрный прямоугольник «РАДИОСВЯЗЬ» висеть на экране не должен.
        HideSubtitle();

        if (btrAI != null) btrAI.enabled = false;
        if (himarsStrike != null) himarsStrike.enabled = false;

        StartCoroutine(MissionSequence());
    }

    // VehicleHealth.totalHealth — ТЕКУЩИЙ ресурс (он уменьшается попаданиями),
    // поэтому процент прочности считается от значения, снятого на старте.
    private void CacheVehicleHealth()
    {
        btrMaxHealth = btrHealth != null ? Mathf.Max(1f, btrHealth.currentHealth) : -1f;
        himarsMaxHealth = himarsHealth != null ? Mathf.Max(1f, himarsHealth.currentHealth) : -1f;

        lastBtrHealth = btrMaxHealth;
        lastHimarsHealth = himarsMaxHealth;
    }

    // Радиосвязь должна реагировать не только на уничтожение, но и на попадания —
    // иначе удар по БТР выглядит «немым». Единого события «получил урон» у корпуса
    // нет (GameEvents.ModuleHit приходит только от модулей), поэтому прочность
    // сравнивается кадр к кадру: это один float-ref на машину.
    private void Update()
    {
        if (missionEnded) return;

        ReportHitOnVehicle(btrHealth, ref lastBtrHealth, btrMaxHealth, "БТР", btrDestroyed);
        ReportHitOnVehicle(himarsHealth, ref lastHimarsHealth, himarsMaxHealth, "РСЗО", false);
        TrackStrikeDepletion();
    }

    // Провал по бортам фиксирует MissionController (failWhenNoStrikeDrones) с
    // задержкой strikeDepletedDefeatDelay. Здесь та же задержка повторяется,
    // чтобы сообщить игроку ПРИЧИНУ — но только когда поражение подтверждено:
    // последний ударный борт мог уже уничтожить РСЗО, и тогда титра провала быть
    // не должно (миссия завершится победой).
    private void TrackStrikeDepletion()
    {
        if (droneManager == null || strikeDepletedReported) return;
        if (missionController == null || !missionController.failWhenNoStrikeDrones) return;
        if (missionController.IsEnded) return;

        bool depleted = droneManager.StrikeSlotCount > 0 && droneManager.StrikeDronesDepleted;
        if (!depleted)
        {
            strikeDepletedTimer = -1f;
            return;
        }

        if (strikeDepletedTimer < 0f)
            strikeDepletedTimer = 0f;

        strikeDepletedTimer += Time.deltaTime;
        if (strikeDepletedTimer < Mathf.Max(0.1f, strikeDepletedReportDelay)) return;

        // За время задержки цель могла быть уничтожена последним бортом.
        if (himarsHealth != null && himarsHealth.currentHealth > 0f)
        {
            strikeDepletedReported = true;
            MissionContext.SetFailureReason("Ударные борта исчерпаны, цели остались непоражёнными");
            QueueSubtitle("ПРОВАЛ: ударные борта исчерпаны, РСЗО уцелела.", 4f);
        }
    }

    private void ReportHitOnVehicle(VehicleHealth vehicle, ref float cachedHealth, float maxHealth,
                                    string label, bool destructionReported)
    {
        if (vehicle == null) return;

        float health = vehicle.currentHealth;

        if (cachedHealth < 0f) { cachedHealth = health; return; }
        if (health >= cachedHealth) { cachedHealth = health; return; }

        cachedHealth = health;

        // Уничтожение озвучивает сам сценарий («БТР УНИЧТОЖЕН…» / финал РСЗО).
        if (health <= 0f || destructionReported) return;

        // Сценарные реплики не перебиваем, очередь попаданий не размножаем.
        if (Time.time < nextHitReportAt) return;
        if (Time.time < subtitleHideAt || pendingSubtitles.Count > 0) return;

        float percent = maxHealth > 0f ? health / maxHealth * 100f : health;

        // Нелетальное попадание не должно показывать «0 %» или отрицательное число.
        int shown = Mathf.Clamp(Mathf.RoundToInt(percent), 1, 99);

        nextHitReportAt = Time.time + Mathf.Max(0.5f, hitReportCooldown);
        ShowSubtitle($"<b>ПОПАДАНИЕ</b> · {label} · прочность {shown} %", Mathf.Max(0.5f, hitReportDuration));
    }

    private void OnEnable()
    {
        // Миссию может завершить не только режиссёр: например, потеряны все борта
        // (MissionController.LateUpdate → Failed → Debrief) или игрок вышел в меню.
        // В этом случае сценарий засады обязан остановиться, иначе титры продолжат
        // идти поверх дебрифа и повторно вызовут CompleteMission.
        GameStateMachine.StateChanged += OnGameStateChanged;
    }

    private void OnDisable()
    {
        GameStateMachine.StateChanged -= OnGameStateChanged;
    }

    private void OnGameStateChanged(GameState previous, GameState next)
    {
        if (next != GameState.Debrief && next != GameState.MainMenu && next != GameState.Loading)
            return;

        // Титр/плашка живут поверх свободного осмотра и обязаны исчезнуть
        // в момент перехода к разбору — даже если сценарий уже завершён.
        HideSubtitle();

        if (missionEnded)
            return;

        missionEnded = true;
        StopAllCoroutines();
        CancelInvoke();
        Debug.Log($"[AmbushMissionDirector] Сценарий засады остановлен внешним завершением миссии (переход в {next}).");
    }

    private void ValidateReferences()
    {
        if (btrHealth == null) Debug.LogError("[AmbushMissionDirector] Не назначена ссылка btrHealth!");
        if (himarsHealth == null) Debug.LogError("[AmbushMissionDirector] Не назначена ссылка himarsHealth!");
        if (himarsEscapePoint == null) Debug.LogError("[AmbushMissionDirector] Не назначена ссылка himarsEscapePoint!");
        if (himarsPatrol == null) Debug.LogError("[AmbushMissionDirector] Не назначена ссылка himarsPatrol (нужна для отступления РСЗО)!");
        if (subtitlePanel == null || subtitleText == null)
            Debug.LogWarning("[AmbushMissionDirector] Субтитры не назначены — цели и титры миссии не будут показаны игроку.");
    }

    private IEnumerator MissionSequence()
    {
        // --- ФАЗА 1: ВСТУПЛЕНИЕ ---
        if (reconDrone != null) reconDrone.isInputLocked = true;
        if (btrPatrol != null) btrPatrol.enabled = true;
        if (himarsPatrol != null) himarsPatrol.enabled = true;

        ShowSubtitle("НАБЛЮДЕНИЕ: Обнаружена техника противника. Следим за перемещением.", 4f);
        yield return new WaitForSeconds(4f);

        ShowSubtitle("ВНИМАНИЕ: РСЗО готовится к залпу. Зенитный БТР прикрывает позицию.", 4f);
        yield return new WaitForSeconds(4f);

        if (reconDrone != null) reconDrone.isInputLocked = false;
        if (himarsStrike != null) himarsStrike.enabled = true;
        if (btrAI != null) btrAI.enabled = true;

        // Титр-подсказка о разведке: идёт сразу после стартовых титров, когда ввод уже
        // разблокирован, — игрок читает его, продолжая осматривать район.
        ShowSubtitle("РАЗВЕДКА: Ведите разведку, пока не увидите цель. Только тогда переходите к удару.", 5f);
        yield return new WaitForSeconds(5f);

        ShowSubtitle("ЦЕЛЬ: Уничтожьте БТР прикрытия! Затем не дайте РСЗО уйти.", 5f);

        // Остановка РСЗО на огневой позиции — отдельное событие: патруль завершает
        // маршрут независимо от смерти БТР, поэтому следим за ним параллельно.
        StartCoroutine(WatchHimarsFiringPosition());

        // --- ФАЗА 3: ЖДЕМ СМЕРТИ БТР ---
        while (btrHealth != null && btrHealth.currentHealth > 0)
            yield return null;

        btrDestroyed = true;
        ShowSubtitle("БТР УНИЧТОЖЕН! Внимание, РСЗО начинает отступление!", 4f);

        // Если РСЗО уже дошла до огневой позиции в этом же кадре, StartRetreat
        // сбросит IsFinished — поэтому фиксируем остановку до вызова отступления.
        TryReportHimarsFiringPosition();

        // ПРИНУДИТЕЛЬНО ЗАПУСКАЕМ ОТСТУПЛЕНИЕ ХАЙМЕРСА
        if (himarsPatrol != null)
        {
            himarsPatrol.StartRetreat(himarsRetreatSpeed);
        }

        // --- ФАЗА 4: ПОГОНЯ ---
        while (!missionEnded)
        {
            if (himarsHealth != null && himarsHealth.currentHealth <= 0)
            {
                EndMission(true);
                break;
            }

            if (himarsEscapePoint != null && himarsHealth != null)
            {
                float dist = Vector3.Distance(himarsHealth.transform.position, himarsEscapePoint.position);
                if (dist < 15f)
                {
                    EndMission(false);
                    break;
                }
            }
            yield return null;
        }
    }

    private void EndMission(bool success)
    {
        if (missionEnded) return;
        missionEnded = true;

        // Миссию уже завершил MissionController (например, потеряны все борта):
        // повторный CompleteMission перезаписал бы результат и прогресс.
        if (missionController != null && missionController.IsEnded)
            return;

        if (success)
        {
            // Победа: результат фиксируем сразу, но дебрифинг НЕ открываем —
            // игрок осматривает район боя, пока не нажмёт Esc/Enter.
            pendingResult = MissionResult.Success;
            pendingTargetsDestroyed = 2;

            // Титр показываем даже при выключенных субтитрах: это финальная
            // сводка миссии, а не реплика. Прячем через 5 с, дальше работает
            // постоянная плашка MissionVictoryPrompt.
            ShowSubtitle("МИССИЯ ВЫПОЛНЕНА: РСЗО уничтожена.", 0f, true);
            Invoke(nameof(HideSubtitle), 5f);

            if (missionController != null)
            {
                // MissionController фиксирует победу и держит свободный осмотр
                // до подтверждения игроком.
                missionController.CompleteMission(pendingResult, pendingTargetsDestroyed);
                return;
            }

            // Fallback без MissionController: дебрифинг через короткую паузу.
            Invoke(nameof(ShowDebrief), 3f);
            return;
        }

        ShowSubtitle("МИССИЯ ПРОВАЛЕНА: РСЗО покинула район.", 5f);
        pendingResult = MissionResult.Failed;
        pendingTargetsDestroyed = 1;

        // Причина сохраняется для дебрифа: титр живёт 5 с и обрезается переходом
        // в разбор, поэтому без отдельного поля игрок видел бы только заголовок.
        MissionContext.SetFailureReason("РСЗО покинула район и вышла из зоны перехвата");

        // Поражение, как и раньше: пауза с титрами и дебрифинг. Пауза 5 с, чтобы
        // игрок успел прочитать причину (раньше было 3 с при титре на 5 с).
        Invoke(nameof(ShowDebrief), 5f);
    }

    private void ShowDebrief()
    {
        if (missionController != null)
        {
            // Единый путь завершения: результат, прогресс и переход в Debrief делает MissionController.
            missionController.CompleteMission(pendingResult, pendingTargetsDestroyed);
        }
        else
        {
            // Fallback, если MissionController по какой-то причине не найден в сцене.
            MissionContext.MarkResult(pendingResult, pendingTargetsDestroyed, Time.time);
            GameStateMachine.TransitionTo(GameState.Debrief);
        }
    }

    private void ShowSubtitle(string text, float duration, bool force = false)
    {
        // Новый титр отменяет запланированное скрытие предыдущего: иначе «протухший»
        // Invoke погасил бы только что показанный текст в том же кадре.
        CancelInvoke(nameof(HideSubtitle));

        SettingsService service = SettingsService.Instance;
        if (!force && service != null && service.Data != null && service.Data.gameplay != null && !service.Data.gameplay.subtitlesEnabled)
        {
            HideSubtitle();
            return;
        }

        GameEvents.RaiseRadioMessage();

        // Плашка и текст включаются вместе: SetActive(true) на контейнере НЕ включает
        // дочерний SubtitleText, из-за чего «РАДИОСВЯЗЬ» висела пустой.
        if (subtitleText != null) subtitleText.gameObject.SetActive(true);
        if (subtitlePanel != null) subtitlePanel.SetActive(true);

        if (subtitleText != null)
        {
            if (service != null && service.Data != null && service.Data.gameplay != null)
                subtitleText.fontSize = Mathf.Clamp(service.Data.gameplay.subtitleFontSize, 16, 26);

            subtitleText.text = text;
        }

        // До этого момента титр считается «читаемым»: очередь реплик ориентируется
        // на него и не накладывает следующее сообщение поверх текущего.
        subtitleHideAt = duration > 0f ? Time.time + duration : float.PositiveInfinity;

        if (duration > 0 && !missionEnded)
            Invoke(nameof(HideSubtitle), duration);
    }

    private void HideSubtitle()
    {
        subtitleHideAt = 0f;

        // Пустая плашка не остаётся на экране: текст очищается и выключается.
        if (subtitleText != null)
        {
            subtitleText.text = "";
            subtitleText.gameObject.SetActive(false);
        }

        if (subtitlePanel != null) subtitlePanel.SetActive(false);
    }

    // Показать титр, не перебивая текущий: реплика встаёт в очередь и ждёт,
    // пока игрок дочитает сообщение, показанное сценарием фазы.
    private void QueueSubtitle(string text, float duration, bool force = false)
    {
        pendingSubtitles.Enqueue(new SubtitleRequest { text = text, duration = duration, force = force });

        if (!subtitleQueueRunning && isActiveAndEnabled)
            StartCoroutine(ProcessSubtitleQueue());
    }

    private IEnumerator ProcessSubtitleQueue()
    {
        subtitleQueueRunning = true;

        while (pendingSubtitles.Count > 0 && !missionEnded)
        {
            SubtitleRequest request = pendingSubtitles.Dequeue();

            while (!missionEnded && Time.time < subtitleHideAt)
                yield return null;

            if (missionEnded) break;

            ShowSubtitle(request.text, request.duration, request.force);
        }

        subtitleQueueRunning = false;
    }

    // РСЗО встаёт на огневую позицию в момент завершения маршрута патруля
    // (VehiclePatrol.CompleteRoute → IsFinished) — тогда же HimarsStrike начинает залп.
    // Именно в эту секунду игроку пора переходить на ударный борт.
    private IEnumerator WatchHimarsFiringPosition()
    {
        if (himarsPatrol == null) yield break;

        while (!missionEnded && !himarsPatrol.IsFinished && !himarsPatrol.IsRetreating)
        {
            // Машину подбили по дороге — «остановки на позиции» уже не будет.
            if (himarsHealth != null && himarsHealth.currentHealth <= 0f) yield break;
            yield return null;
        }

        if (missionEnded) yield break;

        TryReportHimarsFiringPosition();
    }

    // Реплика показывается один раз — на первой же подтверждённой остановке РСЗО.
    private void TryReportHimarsFiringPosition()
    {
        if (himarsStopReported || missionEnded || himarsPatrol == null || !himarsPatrol.IsFinished)
            return;

        // Отступление уже началось — реплика «встала на позицию» была бы ложной.
        if (himarsPatrol.IsRetreating)
            return;

        if (himarsHealth != null && himarsHealth.currentHealth <= 0f)
            return;

        himarsStopReported = true;

        // Если БТР ещё цел, целей две — и разумнее начать с прикрытия.
        string message = btrDestroyed
            ? "РСЗО ВСТАЛА НА ПОЗИЦИЮ! Переключайтесь на ударный дрон и добивайте её, пока она не ушла."
            : "РСЗО ВСТАЛА НА ПОЗИЦИЮ! Пора переключаться на ударный дрон: уничтожьте обе машины";

        QueueSubtitle(message, 6f);
    }
}