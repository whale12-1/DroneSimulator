using UnityEngine;

public class VehicleHealth : MonoBehaviour, IDamageable
{
    [Header("Прочность и Визуал")]
    public float totalHealth = 300f;
    public GameObject explosionVFX;
    [Tooltip("Через сколько секунд удалять клон explosionVFX. 0 = авто: для циклических эффектов время считается по ParticleSystem, одноразовые удаляют себя сами.")]
    [SerializeField] private float explosionVfxLifetime = 0f;
    public Transform turretTransform;
    [SerializeField] private Material overallBurntMaterial;

    [Header("Горение обломков")]
    [Tooltip("Постоянный огонь на уничтоженной машине (например, VFX_Fire_01_Medium_Smoke). Пусто — только взрыв.")]
    [SerializeField] private GameObject wreckFireVFX;
    [Tooltip("Дым на обломках. Пусто — без отдельного дыма.")]
    [SerializeField] private GameObject wreckSmokeVFX;
    [Tooltip("Сколько секунд горит обломок. Перед сменой главы огонь удаляется принудительно.")]
    [Min(1f)]
    [SerializeField] private float wreckBurnLifetime = 14f;
    [Tooltip("Масштаб эффектов горения относительно префаба.")]
    [Min(0.05f)]
    [SerializeField] private float wreckBurnScale = 1f;
    [Tooltip("Смещение точки горения в локальных координатах обломка.")]
    [SerializeField] private Vector3 wreckBurnOffset = new Vector3(0f, 0.6f, 0f);

    [Header("Физика и Движение")]
    [SerializeField] private WheelCollider[] wheelColliders;
    [SerializeField] private MonoBehaviour vehicleDriveScript;
    [SerializeField] private MonoBehaviour vehicleAIScript;

    private bool isDestroyed;
    private Vector3 lastHitPoint = Vector3.zero;

    // Есть ли у машины модули (двигатель/ходовая/оптика/БК). Кэшируется лениво:
    // у учебных макетов и генератора модулей нет, и тогда единственный приёмник
    // урона — корпус.
    private bool hasModules;
    private bool hasModulesCached;

    // Вклад осколочного урона в общий ресурс корпуса (доля от прямого).
    // Близкий разрыв выбивает колёса/оптику и повреждает корпус, но не заменяет
    // проникающее попадание: иначе один FPV, разорвавшийся у колеса, "убивал" бы
    // всю машину, что противоречит и физике, и балансу.
    private const float SplashPoolShare = 0.35f;

    public float currentHealth => totalHealth;

    /// <summary>Машина уничтожена. Читается звуком/эффектами без доступа к VFX-логике.</summary>
    public bool IsDestroyed => isDestroyed;

    // Единый контракт урона — приходит от ExplosionService или любого IDamageable-канала.
    public void ApplyDamage(in DamageData data)
    {
        OnModuleHit(data.Module, data.Amount, isModuleDestroyed: false, data.HitPoint, data.IsSplash);
    }

    public void OnModuleHit(ModuleType module, float damage, bool isModuleDestroyed, Vector3 hitPoint = default,
                            bool isSplash = false)
    {
        if (isDestroyed) return;

        // Осколки и фугас бьют по корпусу вскользь: они выбивают навесное и ходовую,
        // но не «разбирают» машину так, как проникающее попадание.
        //
        // Дробный poolShare имеет смысл только для реальной техники, где модули
        // принимают урон на себя (модуль → корпус). Если модулей нет (учебные мишени,
        // генератор), корпус — единственный приёмник урона, поэтому он получает всё:
        // иначе прямое попадание FPV (250 мм) снимало бы с макета на 100 HP лишь 25,
        // и обучение превращалось в 4–6 самоубийственных заходов на мишень.
        float poolShare = HasModules ? PoolShare(module) : 1f;
        if (isSplash) poolShare *= SplashPoolShare;

        totalHealth -= damage * poolShare;
        if (hitPoint != Vector3.zero) lastHitPoint = hitPoint;

        if (module == ModuleType.AmmoRack && isModuleDestroyed)
        {
            DestroyVehicle(catastrophicAmmoExplosion: true);
            return;
        }

        if (totalHealth <= 0)
        {
            DestroyVehicle(catastrophicAmmoExplosion: false);
        }
    }

    /// <summary>
    /// У машины есть модули — значит корпус принимает урон через них, а не напрямую.
    /// Ленивый кэш: иерархия техники в игре статична, но модули могут создаваться
    /// билдерами сцен позже, поэтому считаем при первом обращении, а не в Awake.
    /// </summary>
    private bool HasModules
    {
        get
        {
            if (!hasModulesCached)
            {
                hasModules = GetComponentInChildren<VehicleModule>(true) != null;
                hasModulesCached = true;
            }

            return hasModules;
        }
    }

    // Доля урона модуля, идущая в общий ресурс корпуса.
    // Ходовая, оптика и навесная броня — расходники: они выбиваются первыми и выводят
    // машину из строя функционально (OnModuleFunctionalityLost), но близкий разрыв,
    // выбивший сразу несколько колёс, не должен "разбирать" корпус как прямое попадание.
    private static float PoolShare(ModuleType module)
    {
        switch (module)
        {
            case ModuleType.Tracks: return 0.1f;
            case ModuleType.Optics: return 0.1f;
            case ModuleType.Armor: return 0.1f;
            case ModuleType.Engine: return 0.35f;
            case ModuleType.Turret: return 0.5f;
            default: return 1f; // MainHull, AmmoRack
        }
    }

    public void OnModuleFunctionalityLost(ModuleType module)
    {
        switch (module)
        {
            case ModuleType.Engine:
            case ModuleType.Tracks:
                DisableVehicleMovement();
                Debug.Log("<color=yellow>ТЕХНИКА ПОТЕРЯЛА ХОД!</color>");
                break;
            case ModuleType.AmmoRack:
                Debug.Log("<color=red>ДЕТОНАЦИЯ БОЕКОМПЛЕКТА!</color>");
                break;
        }
    }

    private void DisableVehicleMovement()
    {
        // 1. Отключаем скрипты, переданные вручную в инспекторе
        if (vehicleDriveScript != null) vehicleDriveScript.enabled = false;
        if (vehicleAIScript != null) vehicleAIScript.enabled = false;

        // 2. ПРИНУДИТЕЛЬНО отключаем наши скрипты движения и ИИ (самый надежный способ)
        var patrol = GetComponent<VehiclePatrol>();
        if (patrol != null) patrol.enabled = false;

        var ai = GetComponent<VehicleSmartAI>();
        if (ai != null) ai.enabled = false;

        // 3. Обнуляем скорость Rigidbody, чтобы машина не катилась по инерции.
        // ВАЖНО: скорости обнуляем ДО перевода в kinematic — у кинематического тела
        // Unity игнорирует запись linearVelocity/angularVelocity и пишет warning
        // "Setting linear velocity of a kinematic body is not supported".
        // Если тело УЖЕ kinematic (VehiclePatrol включает его в OnEnable), запись
        // скорости не выполняется вообще — иначе предупреждение появляется при
        // уничтожении любой патрульной машины.
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
        }

        // 4. Останавливаем колеса (если они есть)
        if (wheelColliders != null)
        {
            foreach (var wheel in wheelColliders)
            {
                if (wheel != null)
                {
                    wheel.motorTorque = 0f;
                    wheel.brakeTorque = 10000f;
                }
            }
        }
    }

    private void DestroyVehicle(bool catastrophicAmmoExplosion)
    {
        if (isDestroyed) return;
        isDestroyed = true;

        // Детонация БК — отдельное событие: звук отличается от обычного уничтожения.
        if (catastrophicAmmoExplosion)
        {
            Vector3 blastPoint = lastHitPoint != Vector3.zero ? lastHitPoint : transform.position + Vector3.up * 1.2f;
            GameEvents.RaiseAmmoDetonation(this, blastPoint);
        }

        // Сначала полностью останавливаем машину
        DisableVehicleMovement();

        if (explosionVFX != null)
        {
            Vector3 spawnPos = lastHitPoint != Vector3.zero ? lastHitPoint : transform.position + Vector3.up * 1.2f;
            GameObject fx = Instantiate(explosionVFX, spawnPos, Quaternion.identity);

            // WildFire и подобные префабы — циклические (loop = true, StopAction = None):
            // без ограничения времени они горят до конца сцены и «переезжают» в следующие главы.
            float lifetime = explosionVfxLifetime;
            if (lifetime <= 0f) lifetime = ResolveLoopingVfxLifetime(explosionVFX);
            if (lifetime > 0f) Destroy(fx, lifetime);
        }

        // Постоянное горение обломка: взрыв даёт вспышку, а огонь/дым делают
        // уничтоженную машину заметной с камеры наблюдателя. Контейнер живёт
        // ребёнком обломка и удаляется по таймеру или принудительно перед
        // сменой главы (WreckBurnVfx.DestroyAll).
        if (wreckFireVFX != null || wreckSmokeVFX != null)
        {
            WreckBurnVfx.Spawn(transform, wreckFireVFX, wreckSmokeVFX, wreckBurnOffset, wreckBurnScale, wreckBurnLifetime);
        }

        EWEmitter emitter = GetComponent<EWEmitter>();
        if (emitter == null) emitter = GetComponentInChildren<EWEmitter>();

        if (emitter != null)
        {
            emitter.isActive = false;  // Отключаем логику излучения
            emitter.enabled = false;   // Полностью отключаем компонент (вызовет OnDisable)
            Debug.Log("<color=cyan>[РЭБ] Передатчик помех уничтожен вместе с техникой!</color>");
        }

        if (overallBurntMaterial != null)
        {
            foreach (Renderer rend in GetComponentsInChildren<Renderer>())
            {
                if (rend.GetComponent<ParticleSystem>() != null) continue;

                var burnt = new Material[rend.sharedMaterials.Length];
                for (int i = 0; i < burnt.Length; i++) burnt[i] = overallBurntMaterial;
                rend.materials = burnt;
            }
        }

        if (catastrophicAmmoExplosion && turretTransform != null)
        {
            turretTransform.SetParent(null);
            Rigidbody turretRb = turretTransform.GetComponent<Rigidbody>();
            if (turretRb == null) turretRb = turretTransform.gameObject.AddComponent<Rigidbody>();

            turretRb.mass = 1200f;
            turretRb.AddForce(Vector3.up * 14000f + Random.insideUnitSphere * 4000f, ForceMode.Impulse);
            turretRb.AddTorque(Random.insideUnitSphere * 6000f, ForceMode.Impulse);
        }

        GameEvents.RaiseVehicleDestroyed(this);
        Debug.Log("<color=red>ТЕХНИКА ПОЛНОСТЬЮ УНИЧТОЖЕНА!</color>");
    }

    // Возвращает безопасное время жизни для эффекта, внутри которого есть
    // циклические ParticleSystem (0 — эффект одноразовый и удаляет себя сам).
    private static float ResolveLoopingVfxLifetime(GameObject prefab)
    {
        if (prefab == null) return 0f;

        bool hasLooping = false;
        float longest = 0f;

        foreach (ParticleSystem particles in prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particles == null) continue;

            ParticleSystem.MainModule main = particles.main;
            if (!main.loop) continue;

            hasLooping = true;
            longest = Mathf.Max(longest, main.duration + main.startLifetime.constantMax);
        }

        if (!hasLooping) return 0f;
        return Mathf.Clamp(longest, 5f, 60f);
    }
}