using UnityEngine;
using UnityEngine.InputSystem;

public enum DroneType
{
    StrikeFPV,  // Ударный FPV: чистый Acro, без авто-выравнивания и зависания
    ReconDrop   // Разведчик/сбросник: Angle/Hover, плавное управление
}

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(DroneMotors))]
public class DroneFlightController : MonoBehaviour
{
    // Индексы совпадают с ControlSettings.inputDeviceMode.
    public const int InputDeviceKeyboard = 0;
    public const int InputDeviceKeyboardMouse = 1;
    public const int InputDeviceGamepad = 2;

    // Индексы совпадают с ControlSettings.flightMode.
    public const int FlightModeSimulator = 0;
    public const int FlightModeArcade = 1;

    private Rigidbody rb;
    private DroneMotors motors;
    private EWReceiver ewReceiver;

    [Header("Профиль Дрона")]
    public DroneType droneType = DroneType.StrikeFPV;

    [Header("Режим Полета (активен только у ReconDrop)")]
    public bool angleMode = false;
    public bool hoverMode = false;
    public float maxAngle = 35f;

    [Header("PID Настройки")]
    public PIDController pitchPID = new PIDController(2.5f, 0.05f, 0.4f);
    public PIDController rollPID = new PIDController(2.5f, 0.05f, 0.4f);
    public PIDController yawPID = new PIDController(2.0f, 0.0f, 0.3f);

    [Header("Скорость Вращения (Deg/Sec)")]
    [SerializeField] private float maxPitchRate = 200f;
    [SerializeField] private float maxRollRate = 200f;
    [SerializeField] private float maxYawRate = 140f;

    [Header("Аэродинамика")]
    [SerializeField] private float forwardDrag = 0.35f;
    [SerializeField] private float lateralDrag = 1.5f;
    [SerializeField] private float verticalDrag = 0.5f;
    [SerializeField] private float dragMultiplier = 1f;
    [SerializeField] private float maxSpeed = 55f;

    [Header("Газ")]
    [SerializeField] private float throttleSpeed = 1.8f;

    [Header("Прогрессивный газ (клавиатура)")]
    [Tooltip("Скорость газа в начале удержания W/S (ед/с): короткие нажатия точно подстраивают тягу.")]
    [SerializeField] private float throttleMinRate = 0.3f;
    [Tooltip("Скорость газа после разгона (ед/с): быстро набрать тягу или быстро сбросить газ.")]
    [SerializeField] private float throttleMaxRate = 1.8f;
    [Tooltip("Сколько удерживать клавишу, прежде чем скорость начнёт расти (с).")]
    [SerializeField] private float throttleRampDelay = 0.2f;
    [Tooltip("За сколько скорость плавно вырастет от минимальной до максимальной (с).")]
    [SerializeField] private float throttleRampDuration = 0.5f;
    [Tooltip("Полуширина «липкой» зоны вокруг висения (0.5) по газу.")]
    [SerializeField] private float throttleDetentHalfWidth = 0.03f;
    [Tooltip("Множитель скорости газа в «липкой» зоне (1 — без замедления).")]
    [SerializeField] private float throttleDetentFactor = 0.7f;

    [Header("Аркадная помощь пилоту (только StrikeFPV, режим «Аркада»)")]
    [Tooltip("Предел наклона в аркаде (градусы). В симуляторе используется maxAngle префаба.")]
    [SerializeField] private float arcadeMaxTilt = 35f;
    [Tooltip("Скорость авто-выравнивания горизонта при отпущенных стиках.")]
    [SerializeField] private float arcadeLevelResponse = 4f;
    [Tooltip("Крен координированного поворота: A/D подмешивают крен в ту же сторону (градусы).")]
    [SerializeField] private float arcadeYawBank = 12f;
    [Tooltip("Зона нейтрального газа: |ось газа| ниже этого значения считается отпущенным газом.")]
    [SerializeField] private float arcadeHoverBand = 0.06f;
    [Tooltip("Лимит компенсации просадки высоты в поворотах (1 / cos(tilt)).")]
    [SerializeField] private float arcadeTiltCompLimit = 1.5f;
    [Tooltip("Торможение по горизонтали при авто-висении (м/с²).")]
    [SerializeField] private float arcadeHoverBrake = 2.5f;

    [Header("Управление Мышью (устройство «Клавиатура + Мышь»)")]
    [Tooltip("Acro: доля угловой скорости за один физический шаг на пиксель (умножается на чувствительность).")]
    [SerializeField] private float mouseRateGain = 0.03f;
    [Tooltip("Angle/Аркада: доля наклона на пиксель (умножается на чувствительность). ~200 px на полный наклон.")]
    [SerializeField] private float mouseAttitudeGain = 0.003f;
    [Tooltip("Пауза без движения мыши, после которой наклон плавно возвращается к нулю (Аркада).")]
    [SerializeField] private float mouseIdleReturnDelay = 0.35f;
    [Tooltip("Скорость возврата наклона к нулю после паузы без движения (единиц/с).")]
    [SerializeField] private float mouseReturnSpeed = 2.5f;

    private float stickSpeed = 4f;
    private float centeringSpeed = 8f;
    private float throttleRate = 1.8f;
    private int throttleMode = 1;
    private bool invertPitch;

    // Настройки, читаемые каждый кадр (меняются в SettingsPanel на лету).
    private int inputDeviceMode = InputDeviceKeyboard;
    private int flightMode = FlightModeSimulator;
    private float deadZone;
    private float mouseSensitivity = 1f;

    // Мышь: attitude-команда (Аркада) и накопленная rate-команда (Симулятор).
    private Vector2 mouseAttitude;
    private Vector2 mouseRateCommand;
    private float lastMouseMoveTime = -100f;
    private bool cursorWasLocked;

    [Header("Влияние РЭБ")]
    [SerializeField] private bool enableEWImpact = true;

    [Header("Состояние")]
    public bool isInputLocked = false;

    private float targetPitchInput;
    private float targetRollInput;
    private float targetYawInput;
    private float throttleInput;

    // Сырая ось газа (до кривой/сглаживания) — нужна аркаде, чтобы понять «газ отпущен».
    private float throttleAxisInput;

    // Прогрессивный газ (клавиатура): сколько держат клавишу и в какую сторону (1 — W, -1 — S, 0 — не нажато).
    // Таймер сбрасывается при отпускании и при смене направления, чтобы каждый тап начинался с «точной» скорости.
    private float throttleHoldTime;
    private int throttleHoldDirection;

    // Арминг: до этого момента первое удержание W стартует сразу в середине разгона скорости газа
    // (моторы уже на предвзлётных оборотах — не тратим 0.2 с на паузу раскрутки). После окна — обычный тап.
    private const float ArmThrottleKickWindow = 0.5f;
    private float armThrottleKickUntil = -1f;

    /// <summary>Активна ли аркадная помощь (ударный борт, режим «Аркада», мотор заведён).</summary>
    public bool ArcadeAssistActive => droneType == DroneType.StrikeFPV
                                      && flightMode == FlightModeArcade
                                      && isMotorStarted;

    public int CurrentInputDeviceMode => inputDeviceMode;
    public int CurrentFlightMode => flightMode;

    [Header("Арминг (Заведение мотора)")]
    public bool isMotorStarted = false;

    /// <summary>Мотор заведён (арминг). Только для подписчиков (звук/эффекты) — логика полёта не меняется.</summary>
    public event System.Action MotorArmed;

    /// <summary>Мотор остановлен / борт выключен. Флаг isMotorStarted не сбрасывается.</summary>
    public event System.Action MotorDisarmed;

    [Tooltip("Газ, который выставляется мгновенно при заводе моторов: без «ползучего» набора с 0.0. Ориентир 0.35–0.42.")]
    [SerializeField, Range(0f, 0.6f)] private float armInitialThrottle = 0.38f;
    public float invulnerabilityTime = 4f;
    [HideInInspector] public float currentInvulnTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        motors = GetComponent<DroneMotors>();

        ewReceiver = GetComponentInChildren<EWReceiver>();
        if (ewReceiver == null) ewReceiver = GetComponent<EWReceiver>();

        // Настройки читаем до профиля: режим полёта определяет angleMode ударного борта.
        RefreshInputSettings();
        ApplyDroneProfile();
    }

    private void Start()
    {
        // Блокируем курсор при старте игры
        LockCursor(true);
    }

    private void OnDisable()
    {
        // Флаг isMotorStarted не сбрасываем: логика арминга прежняя. Событие нужно
        // звуку, чтобы погасить лупы и проиграть дизарминг при выключении борта.
        if (isMotorStarted) MotorDisarmed?.Invoke();
    }

    public void ApplyDroneProfile()
    {
        if (droneType == DroneType.ReconDrop)
        {
            // Разведчик всегда Angle+Hover: штатное стартовое зависание и плавное управление.
            angleMode = true;
            hoverMode = true;
            maxAngle = 50f;
            maxPitchRate = 150f;
            maxRollRate  = 150f;
            maxYawRate   = 120f;
            throttleInput = 0.5f;
        }
        else // StrikeFPV
        {
            // «Симулятор» — чистый Acro; «Аркада» — автовыравнивание (Angle), висение считает FixedUpdate.
            angleMode = flightMode == FlightModeArcade;
            hoverMode = false;
            maxPitchRate = 220f;
            maxRollRate  = 220f;
            maxYawRate   = 140f;
            throttleInput = 0f;
        }
    }

    private void Update()
    {
        // Курсор: ЛКМ при разблокированном курсоре возвращает захват (как раньше).
        // Esc не трогаем: пауза и модалки миссии сами держат CursorLockMode.Confined,
        // а в префабах unlockCursorKey был мёртвым (JoystickButton6, не Escape).
        if (Cursor.lockState == CursorLockMode.None && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            LockCursor(true);

        // На паузе (timeScale 0) ввод не читаем: иначе после снятия паузы накопится рывок мыши.
        if (Time.timeScale <= 0f)
        {
            mouseRateCommand = Vector2.zero;
            cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            return;
        }

        ReadInput();
    }

    private void FixedUpdate()
    {
        ApplyAerodynamics();
        ConsumeMouseRateCommand();
        ApplyThrustAndRotation();
    }

    private void LockCursor(bool lockState)
    {
        Cursor.lockState = lockState ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockState;
    }

    private void ReadInput()
    {
        RefreshInputSettings();

        if (!isMotorStarted)
        {
            // Арминг: W на клавиатуре или Start на геймпаде (действие MotorStart).
            if (GameInput.MotorStartPressedThisFrame)
            {
                isMotorStarted = true;
                currentInvulnTimer = invulnerabilityTime;
                ArmMotors();
                MotorArmed?.Invoke();
                Debug.Log("[ДРОН] Мотор заведен! Неуязвимость на 4 секунды.");
            }
            else
            {
                return;
            }
        }

        if (isInputLocked)
        {
            targetPitchInput = Mathf.MoveTowards(targetPitchInput, 0f, Time.deltaTime * 8f);
            targetRollInput = Mathf.MoveTowards(targetRollInput, 0f, Time.deltaTime * 8f);
            targetYawInput = Mathf.MoveTowards(targetYawInput, 0f, Time.deltaTime * 8f);
            mouseAttitude = Vector2.zero;
            mouseRateCommand = Vector2.zero;
            ResetThrottleHold();

            if (droneType == DroneType.ReconDrop)
            {
                hoverMode = true;
                angleMode = true;
            }
            throttleInput = Mathf.MoveTowards(throttleInput, 0.5f, Time.deltaTime * throttleRate);
            return;
        }

        if (droneType == DroneType.ReconDrop && GameInput.HoverTogglePressedThisFrame)
        {
            hoverMode = !hoverMode;
            if (hoverMode) angleMode = true;
        }

        if (droneType == DroneType.ReconDrop && GameInput.AngleTogglePressedThisFrame)
        {
            angleMode = !angleMode;
            if (!angleMode) hoverMode = false;
        }

        // Единая точка чтения осей: клавиатура, геймпад и джойстик приходят через GameInput.
        // Мёртвая зона из настроек применяется здесь (InputSystem уже выбрал самый отклонённый контрол).
        throttleAxisInput = GameInput.GetDeadZonedAxis(GameInput.Throttle, deadZone);
        float yawAxis = GameInput.GetDeadZonedAxis(GameInput.Yaw, deadZone);
        float pitchAxis = GameInput.GetDeadZonedAxis(GameInput.Pitch, deadZone);
        float rollAxis = GameInput.GetDeadZonedAxis(GameInput.Roll, deadZone);

        if (invertPitch) pitchAxis = -pitchAxis;

        switch (inputDeviceMode)
        {
            case InputDeviceKeyboardMouse:
                // W/S/A/D — газ и рыскание, мышь — крен и тангаж.
                ReadKeyboardMouseInput(yawAxis);
                break;

            case InputDeviceGamepad:
                // Аналоговый стик без rate-разгона: ручка напрямую задаёт вход PID.
                targetYawInput = yawAxis;
                targetPitchInput = pitchAxis;
                targetRollInput = rollAxis;
                mouseAttitude = Vector2.zero;
                mouseRateCommand = Vector2.zero;
                break;

            default: // InputDeviceKeyboard
                UpdateStickRate(ref targetYawInput, yawAxis, Time.deltaTime);
                UpdateStickRate(ref targetPitchInput, pitchAxis, Time.deltaTime);
                UpdateStickRate(ref targetRollInput, rollAxis, Time.deltaTime);
                mouseAttitude = Vector2.zero;
                mouseRateCommand = Vector2.zero;
                break;
        }

        ReadThrottle(Time.deltaTime);

        float jam = (enableEWImpact && ewReceiver != null) ? ewReceiver.jamIntensity : 0f;
        if (jam > 0f)
        {
            float noiseTime = Time.time * 2.5f;
            float driftPitch = (Mathf.PerlinNoise(noiseTime, 0f) - 0.5f) * 0.6f * jam;
            float driftRoll = (Mathf.PerlinNoise(0f, noiseTime) - 0.5f) * 0.6f * jam;
            float driftYaw = (Mathf.PerlinNoise(noiseTime, noiseTime) - 0.5f) * 0.8f * jam;

            targetYawInput = Mathf.Clamp(targetYawInput + driftYaw * Time.deltaTime, -1f, 1f);

            // В режиме «Acro + мышь» стик Pitch/Roll живёт один физический шаг,
            // поэтому помеху добавляем в накопленную rate-команду, а не в целевое значение.
            if (inputDeviceMode == InputDeviceKeyboardMouse && !angleMode)
            {
                mouseRateCommand += new Vector2(driftRoll, driftPitch) * Time.deltaTime;
                mouseRateCommand = Vector2.ClampMagnitude(mouseRateCommand, 1f);
            }
            else
            {
                targetPitchInput = Mathf.Clamp(targetPitchInput + driftPitch * Time.deltaTime, -1f, 1f);
                targetRollInput  = Mathf.Clamp(targetRollInput  + driftRoll  * Time.deltaTime, -1f, 1f);
            }
        }
    }

    private void UpdateStickRate(ref float value, float targetAxis, float deltaTime)
    {
        if (Mathf.Abs(targetAxis) > 0.01f)
            value = Mathf.MoveTowards(value, Mathf.Clamp(targetAxis, -1f, 1f), deltaTime * stickSpeed);
        else
            value = Mathf.MoveTowards(value, 0f, deltaTime * centeringSpeed);
    }

    // Клавиатура/мышь: A/D (или левый стик) — рыскание, крен и тангаж — мышь.
    private void ReadKeyboardMouseInput(float yawAxis)
    {
        UpdateStickRate(ref targetYawInput, yawAxis, Time.deltaTime);

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            // Курсор свободен (Alt+Tab, UI без паузы): не «залипаем» на последней команде.
            mouseAttitude = Vector2.zero;
            mouseRateCommand = Vector2.zero;
            targetPitchInput = Mathf.MoveTowards(targetPitchInput, 0f, Time.deltaTime * centeringSpeed);
            targetRollInput = Mathf.MoveTowards(targetRollInput, 0f, Time.deltaTime * centeringSpeed);
            cursorWasLocked = false;
            return;
        }

        // Первый кадр после захвата курсора пропускаем: delta содержит движение до захвата.
        Vector2 delta = Vector2.zero;
        if (Mouse.current != null && cursorWasLocked)
            delta = Mouse.current.delta.ReadValue() * mouseSensitivity;

        cursorWasLocked = true;

        if (invertPitch) delta.y = -delta.y;

        bool mouseMoving = delta.sqrMagnitude > 0.0001f;
        if (mouseMoving) lastMouseMoveTime = Time.unscaledTime;

        // Закон мыши выбирается по фактическому режиму стабилизации:
        // Acro (angleMode = false) — rate-command, Angle (angleMode = true) — attitude.
        // Так у разведчика (всегда Angle) мышь работает как наклон, даже при «Симуляторе».
        if (!angleMode)
        {
            // Rate-command: копим дельту до следующего FixedUpdate — управление не зависит от FPS,
            // а когда мышь остановилась, команда сразу нулевая (никакой «резинки»).
            if (mouseMoving)
            {
                mouseRateCommand += delta * mouseRateGain;
                mouseRateCommand = Vector2.ClampMagnitude(mouseRateCommand, 1f);
            }
            return;
        }

        // Attitude: мышь задаёт наклон, как стик. Затухание — только после паузы без движения.
        mouseRateCommand = Vector2.zero;

        if (mouseMoving)
        {
            mouseAttitude += new Vector2(delta.x, delta.y) * mouseAttitudeGain;
            mouseAttitude = Vector2.ClampMagnitude(mouseAttitude, 1f);
        }
        else if (Time.unscaledTime - lastMouseMoveTime >= mouseIdleReturnDelay)
        {
            mouseAttitude = Vector2.MoveTowards(mouseAttitude, Vector2.zero, Time.deltaTime * mouseReturnSpeed);
        }

        targetPitchInput = mouseAttitude.y;
        targetRollInput = mouseAttitude.x;
    }

    // Газ: клавиатура — W/S (прогрессивная скорость), геймпад — левый стик (центр = висение).
    private void ReadThrottle(float deltaTime)
    {
        if (hoverMode)
        {
            ResetThrottleHold();
            return;
        }

        if (inputDeviceMode == InputDeviceGamepad)
        {
            // Аналоговый стик: без rate-разгона, поведение не менялось.
            ResetThrottleHold();
            float target = Mathf.Clamp01((throttleAxisInput + 1f) * 0.5f);
            throttleInput = Mathf.MoveTowards(throttleInput, target, deltaTime * throttleRate * 3f);
            return;
        }

        if (throttleAxisInput > 0.05f)
        {
            ApplyKeyboardThrottle(1, deltaTime);
        }
        else if (throttleAxisInput < -0.05f)
        {
            ApplyKeyboardThrottle(-1, deltaTime);
        }
        else
        {
            ResetThrottleHold();

            if (throttleMode == 0)
                throttleInput = Mathf.MoveTowards(throttleInput, 0.5f, deltaTime * throttleRate);
            else if (droneType == DroneType.StrikeFPV && flightMode == FlightModeArcade)
                throttleInput = Mathf.MoveTowards(throttleInput, 0.5f, deltaTime * throttleRate);
        }
    }

    // Клавиатурный газ: короткий тап — тонкая подстройка тяги, длинное удержание — быстрый набор/сброс.
    private void ApplyKeyboardThrottle(int direction, float deltaTime)
    {
        // Смена направления (W ↔ S) — новый отсчёт: сначала снова «точная» скорость.
        if (direction != throttleHoldDirection)
        {
            throttleHoldDirection = direction;

            // Сразу после арминга первое удержание W идёт уже раскрученным (середина разгона скорости):
            // моторы на предвзлётных оборотах, и дрон бодро отрывается, а не «ползёт» с нуля и паузы 0.2 с.
            bool armKick = direction > 0 && Time.time <= armThrottleKickUntil;
            throttleHoldTime = armKick
                ? Mathf.Max(0f, throttleRampDelay) + Mathf.Max(0.01f, throttleRampDuration) * 0.5f
                : 0f;
        }
        else
        {
            throttleHoldTime += deltaTime;
        }

        // Скорость роста зависит только от времени удержания: короткий тап = min, длинное удержание = max.
        // Настройка «Скорость газа» из панели остаётся для геймпада (throttleRate) и авто-возврата к висению.
        float rate = Mathf.Lerp(throttleMinRate, throttleMaxRate, ThrottleRampT());
        float step = Mathf.Max(0f, rate) * deltaTime;
        float target = direction > 0 ? 1f : 0f;

        // «Липкая» зона вокруг висения: та часть шага, что попала в зону, идёт медленнее.
        // Считаем по пройденному пути (а не по текущему значению), чтобы замедление не зависело от FPS.
        if (step > 0f && throttleDetentHalfWidth > 0f)
        {
            float factor = Mathf.Clamp(throttleDetentFactor, 0.1f, 1f);
            float next = Mathf.MoveTowards(throttleInput, target, step);
            float bandMin = 0.5f - throttleDetentHalfWidth;
            float bandMax = 0.5f + throttleDetentHalfWidth;
            float overlap = Mathf.Min(Mathf.Max(throttleInput, next), bandMax)
                          - Mathf.Max(Mathf.Min(throttleInput, next), bandMin);

            if (overlap > 0f)
                step = Mathf.Max(0f, step - overlap * (1f - factor));
        }

        throttleInput = Mathf.MoveTowards(throttleInput, target, step);
    }

    // 0 — клавишу только нажали, 1 — вышли на максимальную скорость (smoothstep: без заметного скачка).
    private float ThrottleRampT()
    {
        float delay = Mathf.Max(0f, throttleRampDelay);
        if (throttleHoldTime <= delay) return 0f;

        float duration = Mathf.Max(0.01f, throttleRampDuration);
        float t = Mathf.Clamp01((throttleHoldTime - delay) / duration);
        return t * t * (3f - 2f * t);
    }

    // Сброс таймера удержания: отпускание клавиши, смена направления, блокировка ввода или висение.
    private void ResetThrottleHold()
    {
        throttleHoldDirection = 0;
        throttleHoldTime = 0f;
    }

    // Завод моторов: газ сразу на предвзлётном уровне, первое удержание W — без паузы раскрутки.
    private void ArmMotors()
    {
        // Не опускаем газ ниже: разведчик штатно висит на 0.5 и не должен «просесть» при арминге.
        throttleInput = Mathf.Max(throttleInput, Mathf.Clamp01(armInitialThrottle));
        ResetThrottleHold();
        armThrottleKickUntil = Time.time + Mathf.Max(0f, ArmThrottleKickWindow);
    }

    // «Acro + мышь»: накопленная дельта задаёт скорость вращения ровно на один физический шаг.
    private void ConsumeMouseRateCommand()
    {
        if (inputDeviceMode != InputDeviceKeyboardMouse || angleMode)
            return;

        targetPitchInput = Mathf.Clamp(mouseRateCommand.y, -1f, 1f);
        targetRollInput = Mathf.Clamp(mouseRateCommand.x, -1f, 1f);
        mouseRateCommand = Vector2.zero;
    }

    private void RefreshInputSettings()
    {
        SettingsService service = SettingsService.Instance;
        if (service == null || service.Data == null || service.Data.controls == null)
        {
            stickSpeed = 4f;
            centeringSpeed = 8f;
            throttleRate = throttleSpeed;
            throttleMode = 1;
            invertPitch = false;
            inputDeviceMode = InputDeviceKeyboard;
            flightMode = FlightModeSimulator;
            deadZone = 0f;
            mouseSensitivity = 1f;
            ApplyFlightMode();
            return;
        }

        DroneSimulator.Settings.ControlSettings controls = service.Data.controls;

        stickSpeed = Mathf.Clamp(controls.droneStickSpeed, 0.5f, 20f);
        centeringSpeed = Mathf.Clamp(controls.droneCenteringSpeed, 0.5f, 30f);
        throttleRate = Mathf.Clamp(controls.throttleSpeed, 0.1f, 10f);
        throttleMode = controls.throttleMode;
        invertPitch = controls.droneInvertY;
        inputDeviceMode = Mathf.Clamp(controls.inputDeviceMode, InputDeviceKeyboard, InputDeviceGamepad);
        flightMode = Mathf.Clamp(controls.flightMode, FlightModeSimulator, FlightModeArcade);
        deadZone = Mathf.Clamp(controls.stickDeadZone, 0f, 0.9f);
        mouseSensitivity = Mathf.Clamp(controls.droneMouseSensitivity, 0.05f, 5f);

        ApplyFlightMode();
    }

    // Режим полёта меняется в настройках на лету: у разведчика профиль фиксированный (Angle+Hover).
    private void ApplyFlightMode()
    {
        if (droneType == DroneType.StrikeFPV)
            angleMode = flightMode == FlightModeArcade;
    }

    private void ApplyAerodynamics()
    {
        Vector3 worldVel = rb.linearVelocity;
        Vector3 localVel = transform.InverseTransformDirection(worldVel);

        Vector3 localDrag = new Vector3(
            -localVel.x * lateralDrag,
            -localVel.y * verticalDrag,
            -localVel.z * forwardDrag
        ) * (rb.mass * dragMultiplier);

        rb.AddForce(transform.TransformDirection(localDrag), ForceMode.Force);

        if (maxSpeed > 0f && worldVel.sqrMagnitude > maxSpeed * maxSpeed)
            rb.linearVelocity = worldVel.normalized * maxSpeed;
    }

    private void ApplyThrustAndRotation()
    {
        if (currentInvulnTimer > 0f)
        {
            currentInvulnTimer -= Time.fixedDeltaTime;
        }

        float jam = (enableEWImpact && ewReceiver != null) ? ewReceiver.jamIntensity : 0f;

        float totalGravityForce = rb.mass * Mathf.Abs(Physics.gravity.y);
        float maxTotalThrust = motors.MaxTotalThrust;
        float hoverBase = maxTotalThrust > 0f ? totalGravityForce / maxTotalThrust : 0.5f;

        // Аркада: помощь включается только у ударного борта с заведённым мотором.
        bool arcadeAssist = ArcadeAssistActive;
        bool arcadeHold = arcadeAssist && IsArcadeHoverRequested();

        float effectiveThrottle;

        if (hoverMode)
        {
            // Разведчик: штатное висение (поведение не менялось).
            float verticalDamping = -rb.linearVelocity.y * 0.25f;
            effectiveThrottle = Mathf.Clamp(hoverBase + verticalDamping, 0f, 0.9f);

            Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(-horizontalVel * 5f, ForceMode.Acceleration);
        }
        else if (arcadeHold)
        {
            // Аркада: газ и стики отпущены — удерживаем высоту и гасим горизонтальный ход.
            float verticalDamping = -rb.linearVelocity.y * 0.25f;
            effectiveThrottle = Mathf.Clamp(hoverBase + verticalDamping, 0f, 0.95f);

            Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(-horizontalVel * arcadeHoverBrake, ForceMode.Acceleration);
        }
        else
        {
            effectiveThrottle = ComputeThrottleCurve(throttleInput, hoverBase, jam);

            // Аркада: компенсируем просадку высоты в поворотах (1 / cos(tilt), лимит ×1.5).
            if (arcadeAssist)
                effectiveThrottle = Mathf.Clamp(effectiveThrottle * TiltCompensation(), 0f, 1f);
        }

        Vector3 localAngularVel = transform.InverseTransformDirection(rb.angularVelocity) * Mathf.Rad2Deg;

        if (jam > 0.2f)
        {
            localAngularVel += new Vector3(
                (Random.value - 0.5f) * 40f * jam,
                (Random.value - 0.5f) * 25f * jam,
                (Random.value - 0.5f) * 40f * jam
            );
        }

        float targetPitchRate;
        float targetRollRate;
        float targetYawRate = targetYawInput * maxYawRate;

        if (angleMode)
        {
            float currentPitch = NormalizeAngle(transform.localEulerAngles.x);
            float currentRoll = NormalizeAngle(transform.localEulerAngles.z);

            // Hover отвечает за удержание высоты, но не блокирует крен/тангаж:
            // при отпущенных стиках target*-Input = 0, поэтому авто-выравнивание сохраняется.
            float tiltLimit = arcadeAssist ? arcadeMaxTilt : maxAngle;

            float desiredPitch = targetPitchInput * tiltLimit;
            // Инвертируем desiredRoll, так как наклон вправо в Unity — это отрицательный угол по Z
            float desiredRoll = -targetRollInput * tiltLimit;

            // Аркада: координированный поворот — A/D подмешивают крен в сторону разворота.
            if (arcadeAssist && Mathf.Abs(targetYawInput) > 0.01f)
            {
                desiredRoll -= targetYawInput * arcadeYawBank;
                desiredRoll = Mathf.Clamp(desiredRoll, -tiltLimit, tiltLimit);
            }

            float response = hoverMode ? 6f : (arcadeAssist ? arcadeLevelResponse : 4f);
            targetPitchRate = (desiredPitch - currentPitch) * response;
            targetRollRate  = (desiredRoll  - currentRoll)  * response;
        }
        else
        {
            targetPitchRate = targetPitchInput * maxPitchRate;
            // Инвертируем targetRollRate: нажатие вправо (+1) = отрицательная угловая скорость по Z
            targetRollRate  = -targetRollInput * maxRollRate;
        }

        float pitchError = targetPitchRate - localAngularVel.x;
        float rollError = targetRollRate  - localAngularVel.z;
        float yawError = targetYawRate   - localAngularVel.y;

        float pitchCorr = Mathf.Clamp(pitchPID.Update(pitchError, Time.fixedDeltaTime), -0.9f, 0.9f);
        float rollCorr = Mathf.Clamp(rollPID.Update(rollError, Time.fixedDeltaTime), -0.9f, 0.9f);
        float yawCorr = Mathf.Clamp(yawPID.Update(yawError, Time.fixedDeltaTime), -0.6f, 0.6f);

        if (effectiveThrottle <= 0.01f)
        {
            pitchCorr = 0f;
            rollCorr = 0f;
        }

        rb.AddRelativeTorque(Vector3.up * yawCorr * 8f, ForceMode.Force);

        float motorFL = effectiveThrottle - pitchCorr - rollCorr;
        float motorFR = effectiveThrottle - pitchCorr + rollCorr;
        float motorBL = effectiveThrottle + pitchCorr - rollCorr;
        float motorBR = effectiveThrottle + pitchCorr + rollCorr;

        motors.ApplyMotorsThrust(motorFL, motorFR, motorBL, motorBR);
    }

    // Аркада: газ и стики отпущены — можно держать высоту и тормозить.
    private bool IsArcadeHoverRequested()
    {
        if (Mathf.Abs(throttleAxisInput) > arcadeHoverBand) return false;
        if (Mathf.Abs(targetPitchInput) > 0.05f) return false;
        if (Mathf.Abs(targetRollInput) > 0.05f) return false;
        return true;
    }

    // Компенсация просадки высоты в поворотах: 1 / cos(tilt), ограничено arcadeTiltCompLimit.
    private float TiltCompensation()
    {
        float minCos = 1f / Mathf.Max(1.01f, arcadeTiltCompLimit);
        float cosTilt = Mathf.Clamp(transform.up.y, minCos, 1f);
        return Mathf.Clamp(1f / Mathf.Max(cosTilt, 0.0001f), 1f, arcadeTiltCompLimit);
    }

    private float ComputeThrottleCurve(float throttle, float hoverBase, float jam)
    {
        if (jam > 0.3f && Mathf.PerlinNoise(Time.time * 8f, 50f) < jam * 0.4f)
            throttle *= 1f - jam * 0.35f;

        if (throttle >= 0.5f)
        {
            float t = (throttle - 0.5f) * 2f;
            float eased = 1f - (1f - t) * (1f - t);
            return Mathf.Lerp(hoverBase, 1f, eased);
        }
        else
        {
            float t = throttle * 2f;
            float eased = t * t;
            return Mathf.Lerp(0f, hoverBase, eased);
        }
    }

    private static float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }
}