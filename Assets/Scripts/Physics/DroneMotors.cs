using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DroneMotors : MonoBehaviour
{
    [Header("Точки Моторов")]
    [SerializeField] private Transform motorFL;
    [SerializeField] private Transform motorFR;
    [SerializeField] private Transform motorBL;
    [SerializeField] private Transform motorBR;

    [Header("Настройки Максимальной Тяги (Ньютоны)")]
    [SerializeField] private float maxThrust = 10f;

    [Header("Инерция (стабильность PID после смены коллайдера)")]
    [Tooltip("Если включено, тензор инерции задаётся вручную вместо расчёта по коллайдерам. Нужно, чтобы уменьшение коллайдера не делало управление дёрганым.")]
    [SerializeField] private bool overrideInertiaTensor = false;
    [Tooltip("Тензор инерции в локальных осях, кг·м². X — тангаж, Y — рыскание, Z — крен.")]
    [SerializeField] private Vector3 inertiaTensor = new Vector3(0.05f, 0.07f, 0.04f);

    [Header("Лимиты физики")]
    [Tooltip("Ограничение угловой скорости и скорости выталкивания из пересечений. Задаётся в коде, чтобы не зависеть от сериализации префаба.")]
    [SerializeField] private bool overridePhysicsLimits = true;
    [SerializeField] private float maxAngularVelocity = 20f;
    [SerializeField] private float maxDepenetrationVelocity = 2f;

    private Rigidbody rb;
    private bool inertiaLogged;
    public float MaxTotalThrust => maxThrust * 4f;
    public float CurrentThrust01 { get; private set; }
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Принудительно центрируем центр масс, чтобы BoxCollider не сбивал баланс
        rb.centerOfMass = Vector3.zero;
    }

    private void OnEnable()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();

        // При деактивации/активации дрона (смена борта) Unity сбрасывает ручной
        // тензор инерции и лимиты — восстанавливаем их при каждом включении.
        ApplyInertiaOverride();
        ApplyPhysicsLimits();
    }

    private void ApplyPhysicsLimits()
    {
        if (!overridePhysicsLimits || rb == null) return;

        rb.maxAngularVelocity = Mathf.Max(1f, maxAngularVelocity);
        rb.maxDepenetrationVelocity = Mathf.Max(0.1f, maxDepenetrationVelocity);
    }

    private void ApplyInertiaOverride()
    {
        if (!overrideInertiaTensor || rb == null) return;

        Vector3 autoInertia = rb.inertiaTensor;
        Vector3 target = new Vector3(
            Mathf.Max(0.0001f, inertiaTensor.x),
            Mathf.Max(0.0001f, inertiaTensor.y),
            Mathf.Max(0.0001f, inertiaTensor.z));

        rb.inertiaTensor = target;
        rb.inertiaTensorRotation = Quaternion.identity;

        if (!inertiaLogged)
        {
            inertiaLogged = true;
            Debug.Log($"[DroneMotors] {name}: inertia auto={autoInertia.ToString("F4")} -> override={target.ToString("F4")}", this);
        }
    }

    /// <summary>
    /// Применение силы тяги к каждому мотору
    /// Сигнал от 0.0 до 1.0 для каждого мотора
    /// </summary>
    public void ApplyMotorsThrust(float thrustFL, float thrustFR, float thrustBL, float thrustBR)
    {
        CurrentThrust01 = Mathf.Clamp01(Mathf.Max(Mathf.Max(thrustFL, thrustFR), Mathf.Max(thrustBL, thrustBR)));

        ApplyForceToMotor(motorFL, thrustFL);
        ApplyForceToMotor(motorFR, thrustFR);
        ApplyForceToMotor(motorBL, thrustBL);
        ApplyForceToMotor(motorBR, thrustBR);
    }

    private void ApplyForceToMotor(Transform motorTransform, float thrustPercent)
    {
        if (motorTransform == null) return;

        thrustPercent = Mathf.Clamp01(thrustPercent);

        // Чистая физическая тяга без искусственного умножения/деления
        Vector3 force = motorTransform.up * (maxThrust * thrustPercent);

        rb.AddForceAtPosition(force, motorTransform.position, ForceMode.Force);
    }
}