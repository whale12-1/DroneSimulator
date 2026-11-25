using UnityEngine;

public enum DroneType
{
    StrikeFPV,  // Ударный FPV: чистый Acro, без авто-выравнивания и зависания
    ReconDrop   // Разведчик/сбросник: Angle/Hover, плавное управление
}

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(DroneMotors))]
public class DroneFlightController : MonoBehaviour
{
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

    [Header("Управление Мышью")]
    [SerializeField] private bool useMouseControl = false;
    [Tooltip("Чувствительность мыши. 2-5 - оптимально.")]
    [SerializeField] private float mouseSensitivity = 3.0f;
    [SerializeField] private KeyCode unlockCursorKey = KeyCode.Escape;

    private float stickSpeed = 4f;
    private float centeringSpeed = 8f;
    private float throttleRate = 1.8f;
    private int throttleMode = 1;
    private bool invertPitch;

    [Header("Влияние РЭБ")]
    [SerializeField] private bool enableEWImpact = true;

    [Header("Состояние")]
    public bool isInputLocked = false;

    private float targetPitchInput;
    private float targetRollInput;
    private float targetYawInput;
    private float throttleInput;

    [Header("Арминг (Заведение мотора)")]
    public bool isMotorStarted = false;
    public float invulnerabilityTime = 4f;
    [HideInInspector] public float currentInvulnTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        motors = GetComponent<DroneMotors>();

        ewReceiver = GetComponentInChildren<EWReceiver>();
        if (ewReceiver == null) ewReceiver = GetComponent<EWReceiver>();

        ApplyDroneProfile();
    }

    private void Start()
    {
        // Блокируем курсор при старте игры
        LockCursor(true);
    }

    public void ApplyDroneProfile()
    {
        if (droneType == DroneType.ReconDrop)
        {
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
            angleMode = false;
            hoverMode = false;
            maxPitchRate = 220f;
            maxRollRate  = 220f;
            maxYawRate   = 140f;
            throttleInput = 0f;
        }
    }

    private void Update()
    {
        // Управление курсором (Esc - освободить, ЛКМ - захватить обратно)
        if (Input.GetKeyDown(unlockCursorKey))
            LockCursor(false);
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.None)
            LockCursor(true);

        ReadInput();
    }

    private void FixedUpdate()
    {
        ApplyAerodynamics();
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
            if (Input.GetKeyDown(KeyCode.W))
            {
                isMotorStarted = true;
                currentInvulnTimer = invulnerabilityTime;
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

            if (droneType == DroneType.ReconDrop)
            {
                hoverMode = true;
                angleMode = true;
            }
            throttleInput = Mathf.MoveTowards(throttleInput, 0.5f, Time.deltaTime * throttleRate);
            return;
        }

        if (droneType == DroneType.ReconDrop && Input.GetKeyDown(KeyCode.H))
        {
            hoverMode = !hoverMode;
            if (hoverMode) angleMode = true;
        }

        if (droneType == DroneType.ReconDrop && Input.GetKeyDown(KeyCode.M))
        {
            angleMode = !angleMode;
            if (!angleMode) hoverMode = false;
        }

        // --- УПРАВЛЕНИЕ МЫШЬЮ (Pitch и Roll) ---
        if (useMouseControl && Cursor.lockState == CursorLockMode.Locked)
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            if (invertPitch) mouseY *= -1f;

            // Накапливаем положение стиков от мыши
            targetRollInput = Mathf.Clamp(targetRollInput + mouseX, -1f, 1f);
            targetPitchInput = Mathf.Clamp(targetPitchInput + mouseY, -1f, 1f);

            // Плавный возврат в центр (как пружина на пульте), если мышь не двигается
            if (Mathf.Abs(mouseX) < 0.01f) targetRollInput = Mathf.MoveTowards(targetRollInput, 0f, Time.deltaTime * centeringSpeed);
            if (Mathf.Abs(mouseY) < 0.01f) targetPitchInput = Mathf.MoveTowards(targetPitchInput, 0f, Time.deltaTime * centeringSpeed);

            // При управлении мышью A/D всё равно остаются рысканием.
            UpdateStickRate(ref targetYawInput, Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A), Time.deltaTime);
        }
        else
        {
            // Если мышь отключена/разблокирована, работают стрелки
            KeyCode pitchUpKey = KeyCode.UpArrow;
            KeyCode pitchDownKey = KeyCode.DownArrow;

            if (invertPitch)
            {
                pitchUpKey = KeyCode.DownArrow;
                pitchDownKey = KeyCode.UpArrow;
            }

            // Явная раскладка: стрелки — Pitch/Roll, A/D — Yaw.
            ApplyStickInput(
                Input.GetKey(pitchUpKey),
                Input.GetKey(pitchDownKey),
                Input.GetKey(KeyCode.LeftArrow),
                Input.GetKey(KeyCode.RightArrow),
                Input.GetKey(KeyCode.A),
                Input.GetKey(KeyCode.D),
                Time.deltaTime);
        }

        if (!hoverMode)
        {
            if (Input.GetKey(KeyCode.W))
                throttleInput = Mathf.MoveTowards(throttleInput, 1f, Time.deltaTime * throttleRate);
            else if (Input.GetKey(KeyCode.S))
                throttleInput = Mathf.MoveTowards(throttleInput, 0f, Time.deltaTime * throttleRate);
            else if (throttleMode == 0)
                throttleInput = Mathf.MoveTowards(throttleInput, 0.5f, Time.deltaTime * throttleRate);
        }

        float jam = (enableEWImpact && ewReceiver != null) ? ewReceiver.jamIntensity : 0f;
        if (jam > 0f)
        {
            float noiseTime = Time.time * 2.5f;
            float driftPitch = (Mathf.PerlinNoise(noiseTime, 0f) - 0.5f) * 0.6f * jam;
            float driftRoll = (Mathf.PerlinNoise(0f, noiseTime) - 0.5f) * 0.6f * jam;
            float driftYaw = (Mathf.PerlinNoise(noiseTime, noiseTime) - 0.5f) * 0.8f * jam;

            targetPitchInput = Mathf.Clamp(targetPitchInput + driftPitch * Time.deltaTime, -1f, 1f);
            targetRollInput  = Mathf.Clamp(targetRollInput  + driftRoll  * Time.deltaTime, -1f, 1f);
            targetYawInput   = Mathf.Clamp(targetYawInput   + driftYaw   * Time.deltaTime, -1f, 1f);
        }
    }

    // Единая точка раскладки: A/D — Yaw, стрелки — Pitch/Roll.
    private void ApplyStickInput(bool pitchUp, bool pitchDown, bool rollLeft, bool rollRight, bool yawLeft, bool yawRight, float deltaTime)
    {
        UpdateStickRate(ref targetPitchInput, pitchUp, pitchDown, deltaTime);
        UpdateStickRate(ref targetRollInput, rollRight, rollLeft, deltaTime);
        UpdateStickRate(ref targetYawInput, yawRight, yawLeft, deltaTime);
    }

    private void UpdateStickRate(ref float value, bool positive, bool negative, float deltaTime)
    {
        if (positive ^ negative)
            value = Mathf.MoveTowards(value, positive ? 1f : -1f, deltaTime * stickSpeed);
        else
            value = Mathf.MoveTowards(value, 0f, deltaTime * centeringSpeed);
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
            return;
        }

        DroneSimulator.Settings.ControlSettings controls = service.Data.controls;

        stickSpeed = Mathf.Clamp(controls.droneStickSpeed, 0.5f, 20f);
        centeringSpeed = Mathf.Clamp(controls.droneCenteringSpeed, 0.5f, 30f);
        throttleRate = Mathf.Clamp(controls.throttleSpeed, 0.1f, 10f);
        throttleMode = controls.throttleMode;
        invertPitch = controls.droneInvertY;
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

        float effectiveThrottle;

        if (hoverMode)
        {
            float verticalDamping = -rb.linearVelocity.y * 0.25f;
            effectiveThrottle = Mathf.Clamp(hoverBase + verticalDamping, 0f, 0.9f);

            Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(-horizontalVel * 5f, ForceMode.Acceleration);
        }
        else
        {
            effectiveThrottle = ComputeThrottleCurve(throttleInput, hoverBase, jam);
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
            float desiredPitch = targetPitchInput * maxAngle;
            // Инвертируем desiredRoll, так как наклон вправо в Unity — это отрицательный угол по Z
            float desiredRoll = -targetRollInput * maxAngle;

            float response = hoverMode ? 6f : 4f;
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