using UnityEngine;

public enum ModuleType { Engine, Tracks, AmmoRack, Turret, Optics, Armor, MainHull }

public class VehicleModule : MonoBehaviour, IDamageable
{
    [Header("Основные Настройки")]
    public ModuleType moduleType;
    public float maxHealth = 100f;
    public float currentHealth;
    [Tooltip("Толщина брони в мм для расчета пробития")]
    public float armorThickness = 30f;

    [Header("Визуализация Повреждений")]
    [SerializeField] private GameObject destroyedVFX;
    [Tooltip("Через сколько секунд удалять клон destroyedVFX. 0 = не удалять (эффект живёт до смены главы/сцены).")]
    [SerializeField] private float destroyedVfxLifetime = 0f;
    [SerializeField] private GameObject smokeVFX;
    [SerializeField] private GameObject detachableMesh;
    [SerializeField] private Material burntMaterial;

    private VehicleHealth mainVehicle;
    private bool isModuleDestroyed;

    private void Awake()
    {
        currentHealth = maxHealth;
        mainVehicle = GetComponentInParent<VehicleHealth>();
    }

    // Единый контракт урона
    public void ApplyDamage(in DamageData data)
    {
        TakeDamage(data.Amount, data.HitPoint, data.HitNormal, data.FlightDirection, data.Warhead, data.IsSplash);
    }

    // Сохранён для совместимости со старыми вызовами: без типа БЧ считаем кумулятивную
    public void TakeDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, Vector3 flightDirection)
    {
        TakeDamage(rawDamage, hitPoint, hitNormal, flightDirection, WarheadType.HEAT, false);
    }

    public void TakeDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, Vector3 flightDirection, WarheadType warhead)
    {
        TakeDamage(rawDamage, hitPoint, hitNormal, flightDirection, warhead, false);
    }

    public void TakeDamage(float rawDamage, Vector3 hitPoint, Vector3 hitNormal, Vector3 flightDirection,
                           WarheadType warhead, bool isSplash)
    {
        if (isModuleDestroyed) return;
        if (rawDamage <= 0f) return;

        // Раньше здесь броня делилась на |dot| (то есть на cos угла встречи), а при
        // |dot| < 0.25 попадание объявлялось рикошетом и не наносило урона вообще.
        // Для FPV с контактным взрывателем это неверно: детонация происходит при касании,
        // а не по касательной к грани BoxCollider-а. Угол встречи теперь даёт лишь
        // ограниченное приведение толщины (ArmorModel), а непробитие — заброневое действие.
        float incidence = ArmorModel.IncidenceCos(flightDirection, hitNormal);
        float damageAfterArmor = ArmorModel.ResolveDamage(rawDamage, armorThickness, incidence, warhead, isSplash);

        // Мангал/решётки: их "толщина" подобрана так, чтобы гасить кумулятивную струю,
        // но сама конструкция — тонкий металл, который от попадания разрушается.
        if (IsJetDeflector)
            damageAfterArmor = Mathf.Max(damageAfterArmor, rawDamage * ArmorModel.DeflectorStructuralShare);

        currentHealth -= damageAfterArmor;

        // Звук попадания: модуль сам сообщает, броня это или мангал (IsJetDeflector).
        GameEvents.RaiseModuleHit(this, damageAfterArmor, hitPoint, isSplash);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            isModuleDestroyed = true;
            OnModuleDestroyed(hitPoint);
        }

        mainVehicle?.OnModuleHit(moduleType, damageAfterArmor, isModuleDestroyed, hitPoint, isSplash);
    }

    // Навесная противокумулятивная броня (мангал, решётки, экраны): её толщина
    // заведомо больше любого урона в игре — это признак гасителя струи, а не плиты.
    // Используется и в ExplosionService: такой модуль даёт «тень» от осколков.
    public bool IsJetDeflector =>
        moduleType == ModuleType.Armor && armorThickness >= ArmorModel.DeflectorArmorThreshold;

    private void OnModuleDestroyed(Vector3 hitPoint)
    {
        Vector3 spawnPos = hitPoint != Vector3.zero ? hitPoint : GetModuleCenter();

        if (destroyedVFX != null)
        {
            if (destroyedVFX.scene.rootCount == 0)
                SpawnEffect(destroyedVFX, spawnPos);
            else
            {
                destroyedVFX.transform.position = spawnPos;
                destroyedVFX.SetActive(true);
            }
        }

        // Раньше smokeVFX указывал на тот же префаб, что и destroyedVFX, поэтому
        // на один модуль спавнилось два одинаковых (и вечных) огненных эффекта.
        if (smokeVFX != null && smokeVFX != destroyedVFX)
            SpawnEffect(smokeVFX, spawnPos);

        if (burntMaterial != null)
        {
            Renderer rend = GetComponent<Renderer>();
            if (rend != null)
            {
                var burntArray = new Material[rend.sharedMaterials.Length];
                for (int i = 0; i < burntArray.Length; i++) burntArray[i] = burntMaterial;
                rend.materials = burntArray;
            }
        }

        if (detachableMesh != null)
        {
            detachableMesh.transform.SetParent(null);

            // ВАЖНО: НЕ использовать ?? для UnityEngine.Object — fake null.
            Rigidbody partRb = detachableMesh.GetComponent<Rigidbody>();
            if (partRb == null) partRb = detachableMesh.AddComponent<Rigidbody>();

            partRb.mass = 15f;
            partRb.AddForce(Vector3.up * 5f + Random.insideUnitSphere * 3f, ForceMode.Impulse);
            partRb.AddTorque(Random.insideUnitSphere * 15f, ForceMode.Impulse);
            Destroy(detachableMesh, 15f);
        }

        Debug.Log($"<color=red>[MODULE]</color> Модуль '{moduleType}' УНИЧТОЖЕН! Отправляем событие.");


        GameEvents.RaiseModuleDestroyed(this);
        mainVehicle?.OnModuleFunctionalityLost(moduleType);
    }

    private GameObject SpawnEffect(GameObject prefab, Vector3 position)
    {
        if (prefab == null) return null;

        GameObject fx = Instantiate(prefab, position, Quaternion.identity);
        if (destroyedVfxLifetime > 0f) Destroy(fx, destroyedVfxLifetime);
        return fx;
    }

    // У модулей glb-модели transform.position совпадает с корнем танка, поэтому
    // при нулевом hitPoint огонь появлялся бы внутри корпуса. Берём центр
    // коллайдера/рендерера самого модуля.
    private Vector3 GetModuleCenter()
    {
        Collider moduleCollider = GetComponent<Collider>();
        if (moduleCollider != null) return moduleCollider.bounds.center;

        Renderer moduleRenderer = GetComponent<Renderer>();
        if (moduleRenderer != null) return moduleRenderer.bounds.center;

        return transform.position;
    }
}