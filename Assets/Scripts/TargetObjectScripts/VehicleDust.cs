using UnityEngine;

public class VehicleDust : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private ParticleSystem dustParticles;
    [Tooltip("Если ссылка не задана (или ведёт на префаб-ассет) — искать ParticleSystem в детях.")]
    [SerializeField] private bool autoFindParticles = true;

    [Header("Настройки")]
    [SerializeField] private float minSpeedForDust = 0.5f;
    [SerializeField] private float maxEmissionRate = 30f;
    [Tooltip("Скорость, на которой плотность пыли максимальная, м/с.")]
    [SerializeField] private float speedForMaxDust = 15f;
    [Tooltip("Скорость сглаживания плотности пыли.")]
    [SerializeField] private float emissionSmoothness = 4f;
    [Tooltip("Перевести частицы в мировые координаты, чтобы пыль оставалась позади машины.")]
    [SerializeField] private bool worldSpaceParticles = true;

    private Vector3 lastPosition;
    private float currentEmission;
    private bool prepared;
    private bool prefabReferenceWarned;
    private float nextResolveTime;

    private void Awake()
    {
        Prepare();
    }

    private void OnEnable()
    {
        Prepare();
    }

    private void Prepare()
    {
        ResolveParticles();
        lastPosition = transform.position;

        if (prepared || !IsSceneInstance(dustParticles)) return;
        prepared = true;

        // Модули ParticleSystem можно менять только у экземпляра в сцене.
        // У префаб-ассета они не инициализированы — именно это и давало
        // NullReferenceException при обращении к EmissionModule.
        ParticleSystem.MainModule main = dustParticles.main;
        main.playOnAwake = false;
        if (worldSpaceParticles) main.simulationSpace = ParticleSystemSimulationSpace.World;

        dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        currentEmission = 0f;
    }

    private void ResolveParticles()
    {
        if (IsSceneInstance(dustParticles)) return;

        if (dustParticles != null && !prefabReferenceWarned)
        {
            prefabReferenceWarned = true;
            Debug.LogWarning(
                $"[{name}] VehicleDust: ссылка '{dustParticles.name}' ведёт на префаб-ассет, а не на объект сцены. " +
                "Пыль будет искаться среди дочерних объектов.", this);
        }

        if (!autoFindParticles)
        {
            dustParticles = null;
            return;
        }

        ParticleSystem[] candidates = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < candidates.Length; i++)
        {
            if (!IsSceneInstance(candidates[i])) continue;
            dustParticles = candidates[i];
            prepared = false;
            return;
        }

        dustParticles = null;
    }

    private static bool IsSceneInstance(ParticleSystem particles)
    {
        if (particles == null) return false;
        GameObject target = particles.gameObject;
        return target != null && target.scene.IsValid();
    }

    private void Update()
    {
        if (!IsSceneInstance(dustParticles))
        {
            // Повторный поиск — не каждый кадр, чтобы не аллоцировать массивы впустую.
            if (Time.time >= nextResolveTime)
            {
                nextResolveTime = Time.time + 2f;
                ResolveParticles();
            }

            if (!IsSceneInstance(dustParticles)) return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float currentSpeed = Vector3.Distance(transform.position, lastPosition) / dt;
        lastPosition = transform.position;

        bool emitting = currentSpeed > minSpeedForDust;

        if (emitting)
        {
            if (!dustParticles.isPlaying) dustParticles.Play();
        }
        else if (dustParticles.isPlaying)
        {
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        float normalizedSpeed = speedForMaxDust > 0.01f ? Mathf.Clamp01(currentSpeed / speedForMaxDust) : 0f;
        float targetEmission = emitting ? Mathf.Lerp(5f, maxEmissionRate, normalizedSpeed) : 0f;
        currentEmission = Mathf.Lerp(currentEmission, targetEmission, Mathf.Clamp01(dt * emissionSmoothness));

        // Модуль читаем каждый кадр, а не кэшируем структуру: кэшированный
        // EmissionModule держит внутренний указатель и падает после уничтожения PS.
        ParticleSystem.EmissionModule emission = dustParticles.emission;
        emission.rateOverTimeMultiplier = currentEmission;
    }
}