using UnityEngine;

public class VehiclePatrol : MonoBehaviour
{
    [Header("Маршрут")]
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private float speed = 12f;

    [Header("Инерция и траектория")]
    [Tooltip("Время сглаживания при разгоне/торможении. Больше = тяжелее машина.")]
    [SerializeField] private float smoothTime = 0.6f;
    [Tooltip("Максимальное ускорение, м/с².")]
    [SerializeField] private float acceleration = 3.5f;
    [Tooltip("Максимальное замедление (торможение), м/с².")]
    [SerializeField] private float brakeDeceleration = 6f;
    [Tooltip("Максимальная скорость поворота корпуса в градусах в секунду.")]
    [SerializeField] private float maxRotationSpeed = 45f;
    [Tooltip("За сколько метров до точки машина начнет поворачивать к следующей.")]
    [SerializeField] private float lookAheadDistance = 15f;
    [Tooltip("Угол излома маршрута, с которого начинаем сбрасывать скорость.")]
    [SerializeField] private float cornerSlowdownAngle = 25f;
    [Tooltip("Угол излома маршрута, при котором скорость падает до минимальной.")]
    [SerializeField] private float cornerFullSlowdownAngle = 90f;
    [Tooltip("Минимальная скорость прохождения крутого поворота, м/с.")]
    [SerializeField] private float minCornerSpeed = 5f;
    [Tooltip("Угол до цели, после которого машина перестаёт разгоняться и доворачивает.")]
    [SerializeField] private float alignmentSlowdownAngle = 45f;
    [Tooltip("Угол до цели, при котором машина полностью останавливается и доворачивает на месте.")]
    [SerializeField] private float alignmentStopAngle = 100f;
    [Tooltip("Базовый радиус переключения на следующую точку маршрута, м.")]
    [SerializeField] private float waypointSwitchRadius = 4f;
    [Tooltip("Прибавка к радиусу переключения за скорость (0.25 = +5 м при 20 м/с). Больше = плавнее срез углов.")]
    [SerializeField] private float waypointSwitchSpeedFactor = 0.25f;
    [Tooltip("Радиус прибытия в последнюю точку маршрута, м.")]
    [SerializeField] private float arriveRadius = 2.5f;

    [Header("Привязка к Земле и Подвеска")]
    [SerializeField] private LayerMask groundLayer;
    [Tooltip("Дополнительный клиренс поверх реальной геометрии колёс, м.")]
    [SerializeField] private float heightOffset = 0.05f;
    [Tooltip("Дальность луча вниз. Должна быть больше клиренса + перепада рельефа.")]
    [SerializeField] private float raycastDistance = 15f;
    [Tooltip("С какой высоты над корпусом начинать замер земли, м.")]
    [SerializeField] private float probeStartHeight = 5f;
    [Tooltip("Резервное смещение точек замера вперёд/назад, если геометрия колёс недоступна.")]
    [SerializeField] private float frontRearOffset = 2.5f;
    [Tooltip("Скорость сглаживания высоты и наклона корпуса.")]
    [SerializeField] private float suspensionSmoothness = 6f;
    [Tooltip("Считать клиренс и точки замера по реальной геометрии колёс (WheelRotator).")]
    [SerializeField] private bool useWheelGeometry = true;

    [Header("Эффект веса (крен и приседание)")]
    [Tooltip("Максимальный крен корпуса в повороте, градусы.")]
    [SerializeField] private float bodyRollAngle = 2.5f;
    [Tooltip("Максимальный клевок/приседание при разгоне-торможении, градусы.")]
    [SerializeField] private float bodyPitchAngle = 1.8f;
    [Tooltip("Скорость сглаживания крена/приседания.")]
    [SerializeField] private float bodyTiltSmoothness = 4f;

    [Header("Руль")]
    [Tooltip("Угол до цели, при котором передние колёса выкручиваются полностью.")]
    [SerializeField] private float steerFullLockAngle = 25f;
    [Tooltip("Скорость реакции руля (1/с).")]
    [SerializeField] private float steerResponse = 3f;

    [Header("Конец маршрута")]
    [SerializeField] private bool stopAtLastWaypoint = true;

    public bool IsFinished { get; private set; }

    /// <summary>Машина отступает по развёрнутому маршруту (см. StartRetreat).</summary>
    public bool IsRetreating { get; private set; }

    /// <summary>Текущая скорость хода, м/с (только чтение — для звука двигателя).</summary>
    public float CurrentSpeed => currentSpeed;

    /// <summary>Скорость в долях от крейсерской (0..1): база для интенсивности звука.</summary>
    public float NormalizedSpeed => speed > 0.01f ? Mathf.Clamp01(currentSpeed / speed) : 0f;

    private Rigidbody rb;
    private WheelRotator wheelRotator;

    private int currentWaypointIndex;
    private float currentSpeed;
    private float smoothedTargetSpeed;
    private float targetSpeedVelocity;
    private float steering;
    private float currentAcceleration;
    private float smoothedRoll;
    private float smoothedPitch;
    private Quaternion smoothedTilt = Quaternion.identity;

    private bool geometryInitialized;
    private bool geometryValid;
    private float groundClearance = 0.5f;
    private float frontProbeOffset = 2.5f;
    private float rearProbeOffset = -2.5f;
    private float probeHalfWidth = 1.5f;

    private struct GroundSample
    {
        public bool valid;
        public float height;
        public Vector3 normal;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        wheelRotator = GetComponent<WheelRotator>();
    }

    private void Start()
    {
        EnsureGeometry();
    }

    private void OnEnable()
    {
        if (rb != null) rb.isKinematic = true;
        currentSpeed = 0f;
        smoothedTargetSpeed = 0f;
        targetSpeedVelocity = 0f;
        steering = 0f;
        currentAcceleration = 0f;
    }

    private void OnDisable()
    {
        currentSpeed = 0f;
        smoothedTargetSpeed = 0f;
        targetSpeedVelocity = 0f;
        steering = 0f;
        currentAcceleration = 0f;

        if (wheelRotator != null)
        {
            wheelRotator.SetGroundSpeed(0f);
            wheelRotator.SetSteering(0f);
        }

        if (rb != null) rb.isKinematic = true;
    }

    private void FixedUpdate()
    {
        if (IsFinished || waypoints == null || waypoints.Length == 0) return;

        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;

        if (!geometryInitialized) EnsureGeometry();

        Transform target = waypoints[currentWaypointIndex];
        if (target == null)
        {
            AdvanceWaypoint();
            return;
        }

        Vector3 position = transform.position;
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector3 toTarget = new Vector3(target.position.x - position.x, 0f, target.position.z - position.z);
        float distanceToTarget = toTarget.magnitude;
        Vector3 dirToTarget = distanceToTarget > 0.001f ? toTarget / distanceToTarget : flatForward;

        bool lastWaypoint = currentWaypointIndex == waypoints.Length - 1;
        bool stopHere = lastWaypoint && stopAtLastWaypoint;

        // Радиус переключения растёт со скоростью: тяжёлая машина начинает
        // поворот заранее и не «клюёт» в точку маршрута.
        float switchRadius = stopHere
            ? Mathf.Max(0.5f, arriveRadius)
            : Mathf.Max(arriveRadius, waypointSwitchRadius + currentSpeed * waypointSwitchSpeedFactor);

        // На последней точке look-ahead не нужен: иначе взгляд уводится на первую точку зацикленного маршрута.
        Vector3 desiredDir = stopHere
            ? dirToTarget
            : ComputeDesiredDirection(target, dirToTarget, distanceToTarget, switchRadius);

        float angleToTarget = Vector3.Angle(flatForward, desiredDir);
        float signedAngle = Vector3.SignedAngle(flatForward, desiredDir, Vector3.up);
        float cornerAngle = ComputeCornerAngle();

        float targetSpeed = ComputeTargetSpeed(distanceToTarget, angleToTarget, cornerAngle, stopHere);
        UpdateSpeed(targetSpeed, dt);

        float steerTarget = steerFullLockAngle > 0.01f
            ? Mathf.Clamp(signedAngle / steerFullLockAngle, -1f, 1f)
            : 0f;
        steering = Mathf.MoveTowards(steering, steerTarget, Mathf.Max(0.1f, steerResponse) * dt);

        GroundSample ground = SampleGround();
        ApplyHullRotation(desiredDir, ground, steering, dt);
        ApplyMotion(ground, dt);

        if (wheelRotator != null)
        {
            wheelRotator.SetGroundSpeed(currentSpeed);
            wheelRotator.SetSteering(steering);
        }

        float remainingDistance = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(target.position.x, 0f, target.position.z));

        bool arrived = remainingDistance <= switchRadius;
        bool stalledAtFinish = stopHere && currentSpeed < 0.25f && remainingDistance <= switchRadius + 3f;

        if (arrived || stalledAtFinish) AdvanceWaypoint();
    }

    private Vector3 ComputeDesiredDirection(Transform target, Vector3 dirToTarget, float distanceToTarget, float switchRadius)
    {
        if (waypoints.Length < 2) return dirToTarget;

        Transform next = waypoints[(currentWaypointIndex + 1) % waypoints.Length];
        if (next == null) return dirToTarget;

        Vector3 toNext = new Vector3(next.position.x - target.position.x, 0f, next.position.z - target.position.z);
        if (toNext.sqrMagnitude < 0.001f) return dirToTarget;

        Vector3 dirToNext = toNext.normalized;

        // Между радиусом переключения и lookAhead плавно уводим взгляд на следующий сегмент.
        float blendStart = Mathf.Max(0.01f, switchRadius);
        float lookAhead = Mathf.Max(blendStart + 0.01f, lookAheadDistance);
        if (distanceToTarget >= lookAhead) return dirToTarget;

        float blend = Mathf.Clamp01((lookAhead - distanceToTarget) / (lookAhead - blendStart));
        Vector3 blended = Vector3.Slerp(dirToTarget, dirToNext, blend);
        blended.y = 0f;
        return blended.sqrMagnitude > 0.0001f ? blended.normalized : dirToTarget;
    }

    private float ComputeCornerAngle()
    {
        if (waypoints.Length < 3) return 0f;

        Transform previous = waypoints[(currentWaypointIndex - 1 + waypoints.Length) % waypoints.Length];
        Transform current = waypoints[currentWaypointIndex];
        Transform next = waypoints[(currentWaypointIndex + 1) % waypoints.Length];
        if (previous == null || current == null || next == null) return 0f;

        Vector3 incoming = current.position - previous.position;
        incoming.y = 0f;
        Vector3 outgoing = next.position - current.position;
        outgoing.y = 0f;

        if (incoming.sqrMagnitude < 0.01f || outgoing.sqrMagnitude < 0.01f) return 0f;
        return Vector3.Angle(incoming, outgoing);
    }

    private float ComputeTargetSpeed(float distanceToTarget, float angleToTarget, float cornerAngle, bool stopHere)
    {
        float fullAngle = Mathf.Max(cornerSlowdownAngle + 1f, cornerFullSlowdownAngle);
        float cornerSpeed = Mathf.Lerp(speed, minCornerSpeed, Mathf.InverseLerp(cornerSlowdownAngle, fullAngle, cornerAngle));

        // Тормозной профиль до поворота: v = sqrt(v_поворота² + 2*a*s).
        float brakingLimit = Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * brakeDeceleration * Mathf.Max(0f, distanceToTarget));

        // Пока корпус не довернул на цель — не разгоняемся (тяжёлая машина доворачивает на месте).
        float alignmentLimit = Mathf.Lerp(speed, 0f, Mathf.InverseLerp(alignmentSlowdownAngle, Mathf.Max(alignmentSlowdownAngle + 1f, alignmentStopAngle), angleToTarget));

        float result = Mathf.Min(speed, Mathf.Min(brakingLimit, alignmentLimit));

        if (stopHere)
        {
            float finishRadius = Mathf.Max(0.5f, arriveRadius);
            float stopLimit = Mathf.Sqrt(2f * brakeDeceleration * Mathf.Max(0f, distanceToTarget - finishRadius));
            result = Mathf.Min(result, stopLimit);
        }

        return Mathf.Max(0f, result);
    }

    private void UpdateSpeed(float targetSpeed, float dt)
    {
        smoothedTargetSpeed = Mathf.SmoothDamp(
            smoothedTargetSpeed,
            targetSpeed,
            ref targetSpeedVelocity,
            Mathf.Max(0.01f, smoothTime),
            Mathf.Infinity,
            dt);

        float previousSpeed = currentSpeed;
        float rate = smoothedTargetSpeed > currentSpeed ? acceleration : brakeDeceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, smoothedTargetSpeed, Mathf.Max(0.01f, rate) * dt);
        currentAcceleration = dt > 0f ? (currentSpeed - previousSpeed) / dt : 0f;
    }

    private GroundSample SampleGround()
    {
        GroundSample sample = new GroundSample();
        sample.valid = false;
        sample.normal = Vector3.up;
        sample.height = transform.position.y;

        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, flatForward).normalized;
        float front = geometryValid ? frontProbeOffset : frontRearOffset;
        float rear = geometryValid ? rearProbeOffset : -frontRearOffset;
        float half = geometryValid ? probeHalfWidth : Mathf.Max(0.5f, frontRearOffset * 0.6f);
        float startY = transform.position.y + probeStartHeight;

        Vector3 center = transform.position;
        center.y = 0f;

        int hits = 0;
        float sumHeight = 0f;
        Vector3 sumNormal = Vector3.zero;

        AccumulateProbe(center + flatForward * front, right, half, startY, ref hits, ref sumHeight, ref sumNormal);
        AccumulateProbe(center + flatForward * rear, right, half, startY, ref hits, ref sumHeight, ref sumNormal);

        if (hits > 0)
        {
            sample.valid = true;
            sample.height = sumHeight / hits;
            Vector3 normal = sumNormal.sqrMagnitude > 0.0001f ? sumNormal.normalized : Vector3.up;
            if (normal.y < 0.2f) normal = Vector3.up;
            sample.normal = normal;
        }

        return sample;
    }

    // Один «угол» машины: два луча (левый и правый борт) в передней или задней точке.
    private void AccumulateProbe(Vector3 centerLine, Vector3 right, float half, float startY, ref int hits, ref float sumHeight, ref Vector3 sumNormal)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 point = centerLine + right * (half * side);
            Ray ray = new Ray(new Vector3(point.x, startY, point.z), Vector3.down);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, raycastDistance, groundLayer, QueryTriggerInteraction.Ignore)) continue;

            hits++;
            sumHeight += hit.point.y;
            sumNormal += hit.normal;
        }
    }

    private void ApplyHullRotation(Vector3 desiredDir, GroundSample ground, float steerNormalized, float dt)
    {
        // --- Yaw: точный и быстрый, ограничен только maxRotationSpeed ---
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        Quaternion currentYaw = flatForward.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
            : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        Quaternion desiredYaw = Quaternion.LookRotation(desiredDir, Vector3.up);
        Quaternion newYaw = Quaternion.RotateTowards(currentYaw, desiredYaw, maxRotationSpeed * dt);

        // --- Наклон по рельефу: медленный, со сглаживанием (подвеска) ---
        // Сглаживаем только локальную поправку наклона, иначе страдает скорость разворота корпуса.
        Vector3 up = ground.valid ? ground.normal : Vector3.up;
        Vector3 forward = newYaw * Vector3.forward;
        Vector3 forwardOnGround = Vector3.ProjectOnPlane(forward, up);
        if (forwardOnGround.sqrMagnitude < 0.0001f) forwardOnGround = forward;

        Quaternion groundRotation = Quaternion.LookRotation(forwardOnGround.normalized, up);
        Quaternion terrainTilt = groundRotation * Quaternion.Inverse(newYaw);

        smoothedTilt = Quaternion.Slerp(smoothedTilt, terrainTilt, Mathf.Clamp01(dt * suspensionSmoothness));

        // --- Эффект веса: крен наружу в повороте и клевок/приседание по ускорению ---
        float speedFactor = speed > 0.01f ? Mathf.Clamp01(currentSpeed / speed) : 0f;
        float rollTarget = steerNormalized * bodyRollAngle * speedFactor;
        float accelNorm = Mathf.Clamp(currentAcceleration / Mathf.Max(0.01f, brakeDeceleration), -1f, 1f);
        float pitchTarget = -accelNorm * bodyPitchAngle;

        smoothedRoll = Mathf.Lerp(smoothedRoll, rollTarget, Mathf.Clamp01(dt * bodyTiltSmoothness));
        smoothedPitch = Mathf.Lerp(smoothedPitch, pitchTarget, Mathf.Clamp01(dt * bodyTiltSmoothness));

        transform.rotation = newYaw * smoothedTilt * Quaternion.Euler(smoothedPitch, 0f, smoothedRoll);
    }

    private void ApplyMotion(GroundSample ground, float dt)
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 position = transform.position + forward * (currentSpeed * dt);

        if (ground.valid)
        {
            float targetY = ground.height + groundClearance;
            position.y = Mathf.Lerp(position.y, targetY, Mathf.Clamp01(dt * suspensionSmoothness));
        }

        transform.position = position;
    }

    private void EnsureGeometry()
    {
        geometryInitialized = true;

        float wheelClearance;
        float front;
        float rear;
        float halfWidth;

        if (useWheelGeometry && wheelRotator != null &&
            wheelRotator.TryGetContactGeometry(out wheelClearance, out front, out rear, out halfWidth))
        {
            geometryValid = true;
            groundClearance = wheelClearance + heightOffset;
            frontProbeOffset = front;
            rearProbeOffset = rear;
            probeHalfWidth = Mathf.Max(0.3f, halfWidth);
            return;
        }

        // Резерв: считаем клиренс по коллайдерам, если геометрия колёс недоступна.
        geometryValid = false;
        groundClearance = Mathf.Max(0.05f, heightOffset);
        frontProbeOffset = frontRearOffset;
        rearProbeOffset = -frontRearOffset;
        probeHalfWidth = Mathf.Max(0.5f, frontRearOffset * 0.6f);

        float lowest = float.MaxValue;
        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            if (collider == null || collider.isTrigger) continue;
            Bounds bounds = collider.bounds;
            Vector3 localBottom = transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            lowest = Mathf.Min(lowest, localBottom.y);
        }

        if (lowest < float.MaxValue) groundClearance = Mathf.Max(0f, -lowest) + heightOffset;
    }

    private void AdvanceWaypoint()
    {
        if (currentWaypointIndex >= waypoints.Length - 1)
        {
            if (stopAtLastWaypoint)
            {
                CompleteRoute();
                return;
            }

            currentWaypointIndex = 0;
            return;
        }

        currentWaypointIndex++;
    }

    private void CompleteRoute()
    {
        IsFinished = true;
        currentSpeed = 0f;
        smoothedTargetSpeed = 0f;
        steering = 0f;

        if (wheelRotator != null)
        {
            wheelRotator.SetGroundSpeed(0f);
            wheelRotator.SetSteering(0f);
        }

        Debug.Log($"[{gameObject.name}] Прибыл в конечную точку и остановился.");
        this.enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (waypoints != null && waypoints.Length > 1)
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                Vector3 current = waypoints[i].position;
                Vector3 next = waypoints[(i + 1) % waypoints.Length].position;
                Gizmos.DrawSphere(current, 0.8f);
                Gizmos.DrawLine(current, next);
            }
        }

        float front = geometryValid ? frontProbeOffset : frontRearOffset;
        float rear = geometryValid ? rearProbeOffset : -frontRearOffset;
        float half = geometryValid ? probeHalfWidth : Mathf.Max(0.5f, frontRearOffset * 0.6f);

        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, flatForward).normalized;
        Vector3 basePos = transform.position + Vector3.up * probeStartHeight;

        Gizmos.color = Color.cyan;
        Vector3[] probes = new Vector3[]
        {
            basePos + flatForward * front + right * half,
            basePos + flatForward * front - right * half,
            basePos + flatForward * rear + right * half,
            basePos + flatForward * rear - right * half
        };

        for (int i = 0; i < probes.Length; i++)
        {
            Gizmos.DrawRay(probes[i], Vector3.down * raycastDistance);
        }
    }

    public void StartRetreat(float retreatSpeed)
    {
        if (waypoints == null || waypoints.Length < 2) return;

        // Повторный вызов (например, из сцены и из директора) не должен
        // разворачивать маршрут второй раз — только обновляем скорость.
        if (IsRetreating)
        {
            speed = Mathf.Max(0.1f, retreatSpeed);
            return;
        }

        // Отступать можно и с середины маршрута: БТР прикрытия могут уничтожить,
        // пока РСЗО ещё едет к огневой позиции. Запоминаем текущую точку ДО
        // инверсии массива, иначе машина поедет «вперёд по старому пути».
        int passedIndex = Mathf.Clamp(currentWaypointIndex, 0, waypoints.Length - 1);

        System.Array.Reverse(waypoints);

        // В развёрнутом массиве физический участок идёт в обратном порядке:
        // точка, к которой ехали (passedIndex), стала (n-1-passedIndex), значит
        // следующая «назад» — (n-passedIndex). Для завершённого маршрута
        // (passedIndex = n-1) это по-прежнему индекс 1.
        currentWaypointIndex = Mathf.Clamp(waypoints.Length - passedIndex, 1, waypoints.Length - 1);

        IsRetreating = true;
        speed = Mathf.Max(0.1f, retreatSpeed);
        // Отход ЗАКАНЧИВАЕТСЯ на точке выхода (последняя точка развёрнутого
        // маршрута), а не превращается в бесконечный круг по маршруту.
        stopAtLastWaypoint = true;
        IsFinished = false;

        currentSpeed = 0f;
        smoothedTargetSpeed = 0f;
        targetSpeedVelocity = 0f;
        steering = 0f;
        currentAcceleration = 0f;

        this.enabled = true;
        Debug.Log($"[{gameObject.name}] НАЧИНАЕТ ОТСТУПЛЕНИЕ!");
    }
}