using System.Collections.Generic;
using UnityEngine;

public class WheelRotator : MonoBehaviour
{
    [Header("Колёса")]
    [Tooltip("Корпус машины. Если не задан — используется Transform этого объекта.")]
    [SerializeField] private Transform hull;
    [SerializeField] private Transform[] wheels;
    [Tooltip("Радиус колеса, м (используется, если авто-радиус отключён).")]
    [SerializeField] private float wheelRadius = 0.5f;
    [Tooltip("Ось качения колеса в локальных координатах корпуса.")]
    [SerializeField] private Vector3 rotationAxis = Vector3.right;
    [Tooltip("Брать радиус колеса из его реального размера (Renderer.bounds).")]
    [SerializeField] private bool autoWheelRadius = true;

    [Header("Руль")]
    [Tooltip("Ось поворота колёс в локальных координатах корпуса.")]
    [SerializeField] private Vector3 steeringAxis = Vector3.up;
    [Tooltip("Сколько передних осей поворачивать. 0 — руль выключен.")]
    [SerializeField] private int steeredAxles = 2;
    [Tooltip("Максимальный угол поворота передних колёс, градусы.")]
    [SerializeField] private float maxSteerAngle = 30f;
    [Tooltip("Ослабление угла на каждой следующей оси (0.6 = вторая ось на 60%).")]
    [SerializeField] private float steerFalloffPerAxle = 0.6f;
    [Tooltip("Скорость выкручивания руля, градусы в секунду.")]
    [SerializeField] private float steerSpeed = 90f;
    [Tooltip("Множитель угла для широких мешей, где одно колесо-меш содержит оба борта.")]
    [SerializeField] private float pairedMeshSteerScale = 0.45f;
    [Tooltip("Допуск объединения колёс в одну ось, м.")]
    [SerializeField] private float axleTolerance = 0.8f;

    private class WheelData
    {
        public Transform wheel;
        public Transform steerPivot;
        public Transform rollPivot;
        public Vector3 steerAxisLocal;
        public Vector3 rollAxisLocal;
        public float localZ;
        public float radius;
        public float steerScale;
        public float rollAngle;
    }

    private WheelData[] wheelData;
    private bool built;
    private float groundSpeed;
    private bool hasExternalSpeed;
    private float externalSpeedTime = -100f;
    private float targetSteer;
    private float currentSteer;
    private Vector3 lastPosition;

    // Внешнее управление качением (из VehiclePatrol). Значение в м/с.
    public void SetGroundSpeed(float metersPerSecond)
    {
        groundSpeed = Mathf.Abs(metersPerSecond);
        hasExternalSpeed = true;
        externalSpeedTime = Time.time;
    }

    // Внешнее управление рулём: -1 (влево) … +1 (вправо).
    public void SetSteering(float normalizedSteer)
    {
        targetSteer = Mathf.Clamp(normalizedSteer, -1f, 1f);
    }

    // Геометрия для VehiclePatrol: клиренс, точки замера земли и полуширина.
    public bool TryGetContactGeometry(out float clearance, out float frontOffset, out float rearOffset, out float halfWidth)
    {
        EnsureBuilt();

        clearance = 0f;
        frontOffset = 0f;
        rearOffset = 0f;
        halfWidth = 0f;

        if (wheelData == null || wheelData.Length == 0) return false;

        float lowest = float.MaxValue;
        float maxZ = float.MinValue;
        float minZ = float.MaxValue;
        float maxHalfWidth = 0f;
        int count = 0;

        for (int i = 0; i < wheelData.Length; i++)
        {
            WheelData data = wheelData[i];
            if (data.wheel == null) continue;

            Renderer renderer = data.wheel.GetComponentInChildren<Renderer>();
            Vector3 center = renderer != null ? renderer.bounds.center : data.wheel.position;
            Vector3 localCenter = hull.InverseTransformPoint(center);
            float halfExtentX = renderer != null ? renderer.bounds.extents.x : 0f;

            lowest = Mathf.Min(lowest, localCenter.y - data.radius);
            maxZ = Mathf.Max(maxZ, localCenter.z);
            minZ = Mathf.Min(minZ, localCenter.z);
            maxHalfWidth = Mathf.Max(maxHalfWidth, Mathf.Abs(localCenter.x) + halfExtentX);
            count++;
        }

        if (count == 0) return false;

        clearance = Mathf.Max(0f, -lowest);
        frontOffset = maxZ;
        rearOffset = minZ;
        halfWidth = Mathf.Max(0.2f, maxHalfWidth);

        return frontOffset - rearOffset > 0.5f;
    }

    private void Start()
    {
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        if (built) return;
        built = true;

        if (hull == null) hull = transform;
        lastPosition = hull.position;

        if (wheels == null || wheels.Length == 0)
        {
            wheelData = new WheelData[0];
            return;
        }

        List<WheelData> list = new List<WheelData>(wheels.Length);
        float vehicleHalfWidth = 0f;

        for (int i = 0; i < wheels.Length; i++)
        {
            Transform wheel = wheels[i];
            if (wheel == null) continue;

            // В списке бывают чужие колёса (например, после копирования префаба):
            // вращать их вместе с этой машиной нельзя.
            if (wheel != hull && !wheel.IsChildOf(hull))
            {
                Debug.LogWarning($"[{name}] Колесо '{wheel.name}' не принадлежит '{hull.name}' и будет пропущено.", this);
                continue;
            }

            Renderer renderer = wheel.GetComponentInChildren<Renderer>();
            Vector3 center = renderer != null ? renderer.bounds.center : wheel.position;
            float radius = autoWheelRadius && renderer != null
                ? Mathf.Max(0.05f, renderer.bounds.extents.y)
                : Mathf.Max(0.05f, wheelRadius);

            Transform steerPivot;
            Transform rollPivot;

            // Если пивоты уже созданы (например, горячая перекомпиляция в play mode),
            // переиспользуем их, чтобы не наворачивать вращение в два слоя.
            Transform existingRoll = wheel.parent;
            Transform existingSteer = existingRoll != null ? existingRoll.parent : null;
            bool alreadyBuilt = existingRoll != null && existingSteer != null &&
                existingRoll.name == "Pivot_" + wheel.name && existingSteer.name == "Steer_" + wheel.name;

            if (alreadyBuilt)
            {
                rollPivot = existingRoll;
                steerPivot = existingSteer;
                center = steerPivot.position;
            }
            else
            {
                Transform parent = wheel.parent != null ? wheel.parent : hull;

                GameObject steerObject = new GameObject($"Steer_{wheel.name}");
                steerObject.transform.SetParent(parent, false);
                steerObject.transform.position = center;
                steerObject.transform.localRotation = Quaternion.identity;

                GameObject rollObject = new GameObject($"Pivot_{wheel.name}");
                rollObject.transform.SetParent(steerObject.transform, false);
                rollObject.transform.localPosition = Vector3.zero;
                rollObject.transform.localRotation = Quaternion.identity;

                wheel.SetParent(rollObject.transform, true);

                steerPivot = steerObject.transform;
                rollPivot = rollObject.transform;
            }

            Vector3 rollAxisWorld = hull.TransformDirection(rotationAxis.sqrMagnitude > 0.0001f ? rotationAxis.normalized : Vector3.right);
            Vector3 steerAxisWorld = hull.TransformDirection(steeringAxis.sqrMagnitude > 0.0001f ? steeringAxis.normalized : Vector3.up);
            Transform axisSpace = steerPivot.parent != null ? steerPivot.parent : hull;

            WheelData data = new WheelData();
            data.wheel = wheel;
            data.steerPivot = steerPivot;
            data.rollPivot = rollPivot;
            data.steerAxisLocal = axisSpace.InverseTransformDirection(steerAxisWorld).normalized;
            data.rollAxisLocal = axisSpace.InverseTransformDirection(rollAxisWorld).normalized;
            data.localZ = hull.InverseTransformPoint(center).z;
            data.radius = radius;
            data.steerScale = 0f;
            data.rollAngle = 0f;

            list.Add(data);

            float halfExtentX = renderer != null ? renderer.bounds.extents.x : 0f;
            vehicleHalfWidth = Mathf.Max(vehicleHalfWidth, Mathf.Abs(hull.InverseTransformPoint(center).x) + halfExtentX);
        }

        wheelData = list.ToArray();
        AssignSteeredAxles(vehicleHalfWidth);
    }

    // Группируем колёса в оси по локальному Z и выбираем передние (до steeredAxles).
    private void AssignSteeredAxles(float vehicleHalfWidth)
    {
        if (wheelData == null || wheelData.Length == 0 || steeredAxles <= 0) return;

        List<float> sortedZ = new List<float>(wheelData.Length);
        for (int i = 0; i < wheelData.Length; i++) sortedZ.Add(wheelData[i].localZ);
        sortedZ.Sort();

        List<float> axleZ = new List<float>();
        float cluster = sortedZ[0];
        axleZ.Add(cluster);

        for (int i = 1; i < sortedZ.Count; i++)
        {
            if (Mathf.Abs(sortedZ[i] - cluster) > axleTolerance)
            {
                cluster = sortedZ[i];
                axleZ.Add(cluster);
            }
        }

        int axleCount = axleZ.Count;

        for (int i = 0; i < wheelData.Length; i++)
        {
            WheelData data = wheelData[i];
            if (data.wheel == null) continue;

            int axleIndex = 0;
            float bestDelta = float.MaxValue;
            for (int a = 0; a < axleCount; a++)
            {
                float delta = Mathf.Abs(axleZ[a] - data.localZ);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    axleIndex = a;
                }
            }

            int rankFromFront = axleCount - 1 - axleIndex;
            if (rankFromFront < 0 || rankFromFront >= steeredAxles) continue;

            Renderer renderer = data.wheel.GetComponentInChildren<Renderer>();
            float halfExtentX = renderer != null ? renderer.bounds.extents.x : 0f;

            // Один меш на оба борта нельзя повернуть как настоящее колесо —
            // поворачиваем его только частично, чтобы не вылезало из арок.
            bool pairedMesh = vehicleHalfWidth > 0.01f && halfExtentX > vehicleHalfWidth * 0.5f;
            float pairedScale = pairedMesh ? pairedMeshSteerScale : 1f;

            data.steerScale = Mathf.Pow(Mathf.Max(0f, steerFalloffPerAxle), rankFromFront) * pairedScale;
        }
    }

    private void Update()
    {
        EnsureBuilt();

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float speed = ResolveGroundSpeed(dt);

        float steerStep = (steerSpeed / Mathf.Max(1f, maxSteerAngle)) * dt;
        currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, steerStep);

        if (wheelData == null) return;

        for (int i = 0; i < wheelData.Length; i++)
        {
            WheelData data = wheelData[i];
            if (data.wheel == null || data.steerPivot == null || data.rollPivot == null) continue;

            data.rollAngle += (speed / data.radius) * Mathf.Rad2Deg * dt;
            if (data.rollAngle > 360f) data.rollAngle -= 360f;

            if (data.steerScale > 0.0001f)
            {
                float angle = currentSteer * maxSteerAngle * data.steerScale;
                data.steerPivot.localRotation = Quaternion.AngleAxis(angle, data.steerAxisLocal);
            }

            data.rollPivot.localRotation = Quaternion.AngleAxis(data.rollAngle, data.rollAxisLocal);
        }
    }

    private float ResolveGroundSpeed(float dt)
    {
        Vector3 position = hull != null ? hull.position : transform.position;

        if (hasExternalSpeed && Time.time - externalSpeedTime <= 0.25f)
        {
            lastPosition = position;
            return groundSpeed;
        }

        float distance = Vector3.Distance(position, lastPosition);
        lastPosition = position;
        return dt > 0f ? distance / dt : 0f;
    }
}