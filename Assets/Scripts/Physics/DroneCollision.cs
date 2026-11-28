using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DroneCollision : MonoBehaviour, IPrimaryActionHandler
{
    [Header("Профиль Дрона")]
    [SerializeField] private DroneConfig config;

    [Header("Порог удара")]
    [Tooltip("Единый порог полной относительной скорости удара. Ниже — касание/аккуратная посадка, выше — детонация.")]
    [SerializeField] private float structureImpactVelocity = 3f;
    [Tooltip("Временный лог контактов: имя объекта, слой, полная скорость удара.")]
    [SerializeField] private bool debugContacts = false;

    private bool isExploded;
    private DroneFlightController flightController;
    private DroneMotors motors;

    public int PrimaryPriority => 10;

    public bool CanDetonateManually => !isExploded && (config == null || config.allowManualDetonation);

    public WarheadType CurrentWarhead => config != null ? config.warheadType : WarheadType.HEAT;
    public float DirectDamage => config != null ? config.directDamage : 250f;
    public float SplashRadius => config != null ? config.splashRadius : 4f;
    public float SplashDamage => config != null ? config.splashDamage : 230f;
    public float SplashLethalRadius => config != null ? config.splashLethalRadius : 0f;


    private void Awake()
    {
        flightController = GetComponent<DroneFlightController>();
        motors = GetComponent<DroneMotors>();
    }

    private void OnEnable()
    {
        GameInput.RegisterPrimaryHandler(this);
    }

    private void OnDisable()
    {
        GameInput.UnregisterPrimaryHandler(this);
    }

    public bool WantsPrimaryAction()
    {
        return CanDetonateManually;
    }

    public void OnPrimaryAction()
    {
        if (!CanDetonateManually) return;
        Explode(transform.position);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (flightController != null)
        {
            // Если мотор не заведен, вообще игнорируем столкновения
            if (!flightController.isMotorStarted) return;

            // Если мотор заведен, но таймер неуязвимости еще идет, тоже игнорируем
            if (flightController.currentInvulnTimer > 0f) return;
        }

        if (isExploded) return;

        Collider other = collision.collider;
        Transform otherRoot = other != null ? other.transform.root : collision.transform.root;

        // Удар считаем по полной относительной скорости: касание на малой скорости безопасно,
        // а удар/скольжение на скорости выше порога детонирует.
        float impactVelocity = collision.relativeVelocity.magnitude;

        bool explodeAny = config != null && config.explodeOnAnyCollision;
        string[] hazardTags = (config != null && config.instantExplodeTags != null)
            ? config.instantExplodeTags
            : new[] { "Hazard" };

        bool hitHazardTag = MatchesAnyTag(hazardTags, otherRoot, other != null ? other.gameObject : collision.gameObject);
        float minVelocity = config != null ? config.minImpactVelocity : structureImpactVelocity;

        if (debugContacts)
        {
            Debug.Log($"[DroneCollision] {name}: contact '{other?.name}', layer={LayerMask.LayerToName(other != null ? other.gameObject.layer : 0)}, rootTag={otherRoot.tag}, " +
                      $"impactVelocity={impactVelocity:F2}, threshold={minVelocity:F2}, hazard={hitHazardTag}, explodeAny={explodeAny}", this);
        }

        if (!explodeAny && !hitHazardTag && impactVelocity < minVelocity) return;

        ResolveContact(collision, out Vector3 contactPoint, out Vector3 hitNormal);
        IDamageable directTarget = ApplyDirectDamage(other, contactPoint, hitNormal, transform.forward);
        ExplodeAt(contactPoint, other, directTarget);
    }

    // Теги берём с корня объекта: тег на дочернем коллайдере (модуль техники) тоже учитывается.
    // Сравниваем строки, а не CompareTag: для несуществующего в проекте тега CompareTag пишет ошибку в консоль.
    private static bool MatchesAnyTag(string[] tags, Transform root, GameObject colliderObject)
    {
        if (tags == null) return false;

        for (int i = 0; i < tags.Length; i++)
        {
            string tag = tags[i];
            if (string.IsNullOrEmpty(tag)) continue;
            if (root != null && root.gameObject.tag == tag) return true;
            if (colliderObject != null && colliderObject.tag == tag) return true;
        }

        return false;
    }

    private void ResolveContact(Collision collision, out Vector3 point, out Vector3 normal)
    {
        if (collision.contacts.Length > 0)
        {
            point = collision.contacts[0].point;
            normal = collision.contacts[0].normal;
            return;
        }

        point = transform.position;
        normal = -transform.forward;

        if (collision.collider == null) return;

        Ray ray = new Ray(transform.position - transform.forward, transform.forward);
        if (collision.collider.Raycast(ray, out RaycastHit hit, 5.0f))
        {
            point = hit.point;
            normal = hit.normal;
        }
    }

    private IDamageable ApplyDirectDamage(Collider hitCollider, Vector3 point, Vector3 normal, Vector3 flightDir)
    {
        if (hitCollider == null) return null;

        // Термобарический заряд игнорирует острые углы брони
        Vector3 effectiveNormal = CurrentWarhead == WarheadType.Thermobaric ? -flightDir : normal;

        IDamageable target = ExplosionService.ResolveDamageable(hitCollider);
        if (target == null) return null;

        target.ApplyDamage(new DamageData(
            DirectDamage, point, effectiveNormal, flightDir, CurrentWarhead, ModuleType.Armor, gameObject));

        return target;
    }

    public void Explode(Vector3 contactPoint, Collider directHitCollider = null)
    {
        ExplodeAt(contactPoint, directHitCollider, null);
    }

    // directTarget — модуль, уже получивший прямой урон: по нему не считаем ещё и осколки.
    private void ExplodeAt(Vector3 contactPoint, Collider directHitCollider, IDamageable directTarget)
    {
        if (isExploded) return;
        isExploded = true;

        DisableDrone();

        ExplosionService.ApplySplash(contactPoint, SplashRadius, SplashDamage,
                                     CurrentWarhead, directHitCollider, gameObject,
                                     SplashLethalRadius, directTarget);

        SpawnReconDrone(contactPoint);

        EffectService.Spawn(config?.explosionPrefab, contactPoint);

        // Приоритет — data-driven cue (шина SFX_Explosions, рандом тона/громкости),
        // legacy-клип остаётся фолбэком для старых конфигов.
        AudioCue explosionCue = config != null ? config.explosionCue : null;
        if (!EffectService.PlayCue(explosionCue, contactPoint))
        {
            EffectService.PlaySound(config?.explosionSound, contactPoint);
        }

        GameEvents.RaiseExplosion(new ExplosionEventData(contactPoint, SplashRadius, SplashDamage, CurrentWarhead, gameObject));
        GameEvents.RaiseDroneExploded(contactPoint, this);

        Destroy(gameObject, 0.1f);
    }

    private void DisableDrone()
    {
        foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var rend in GetComponentsInChildren<Renderer>()) rend.enabled = false;
        if (flightController != null) flightController.enabled = false;
        if (motors != null) motors.enabled = false;
    }

    private void SpawnReconDrone(Vector3 contactPoint)
    {
        GameObject reconPrefab = config != null ? config.reconDronePrefab : null;
        if (reconPrefab == null) return;

        Vector3 offset = config != null ? config.reconOffset : new Vector3(0f, 35f, -20f);
        Vector3 spawnPos = contactPoint + offset;
        Quaternion spawnRot = Quaternion.LookRotation(contactPoint - spawnPos);
        GameObject recon = Instantiate(reconPrefab, spawnPos, spawnRot);

        var cameraModule = recon.GetComponentInChildren<DroneCameraModule>();
        if (cameraModule != null) cameraModule.transform.LookAt(contactPoint);
    }
}