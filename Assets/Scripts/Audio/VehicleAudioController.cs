using UnityEngine;

/// <summary>
/// Звук машины: холостой ход + нагрузка + гусеницы/колёса от скорости, а после
/// уничтожения — ровно один луп горения.
///
/// Все источники живут на AudioService и следуют за машиной; при уничтожении
/// двигатель гаснет плавно, горение остаётся на обломках.
/// </summary>
[DisallowMultipleComponent]
public class VehicleAudioController : MonoBehaviour
{
    [SerializeField] private VehicleAudioSet audioSet;
    [SerializeField] private VehiclePatrol patrol;
    [SerializeField] private VehicleHealth health;

    private AudioLoop idleLoop;
    private AudioLoop loadLoop;
    private AudioLoop tracksLoop;
    private AudioLoop fireLoop;

    private bool burning;
    private float smoothedSpeed;

    public VehicleAudioSet AudioSet => audioSet;
    public bool IsBurning => burning;

    private void Awake()
    {
        if (patrol == null) patrol = GetComponent<VehiclePatrol>();
        if (health == null) health = GetComponent<VehicleHealth>();
    }

    private void Start()
    {
        if (audioSet == null) return;

        AudioService service = AudioService.Instance;
        if (service == null) return;

        idleLoop = service.StartLoop(audioSet.engineIdle, transform, 0.6f);
        loadLoop = service.StartLoop(audioSet.engineLoad, transform, 0.6f);
        tracksLoop = service.StartLoop(audioSet.tracksLoop, transform, 0.6f);

        ApplyIntensity(0f);
    }

    private void Update()
    {
        if (audioSet == null) return;

        if (!burning && health != null && health.IsDestroyed) StartBurning();

        float target = patrol != null ? patrol.NormalizedSpeed : 0f;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, target, Time.deltaTime * 2.5f);

        if (!burning) ApplyIntensity(smoothedSpeed);
    }

    private void ApplyIntensity(float speed01)
    {
        float speed = Mathf.Clamp01(speed01);

        if (idleLoop != null)
            idleLoop.SetIntensity01(Mathf.Lerp(audioSet.idleIntensity, audioSet.idleIntensityAtSpeed, speed));

        if (loadLoop != null) loadLoop.SetIntensity01(speed);

        if (tracksLoop != null) tracksLoop.SetIntensity01(speed < 0.05f ? 0f : speed);
    }

    private void StartBurning()
    {
        burning = true;

        StopLoop(ref idleLoop);
        StopLoop(ref loadLoop);
        StopLoop(ref tracksLoop);

        // Один голос горения на машину: maxInstances=1 задан на самом cue.
        AudioService service = AudioService.Instance;
        if (service == null || audioSet.fireLoop == null) return;

        fireLoop = service.StartLoop(audioSet.fireLoop, transform, 1.5f);
    }

    private void OnDisable()
    {
        StopLoop(ref idleLoop);
        StopLoop(ref loadLoop);
        StopLoop(ref tracksLoop);
        StopLoop(ref fireLoop);
    }

    private static void StopLoop(ref AudioLoop loop)
    {
        if (loop == null) return;

        loop.Stop();
        loop = null;
    }
}
