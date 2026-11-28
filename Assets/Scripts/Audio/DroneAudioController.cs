using UnityEngine;

/// <summary>
/// Звук борта: арминг/дизарминг, луп моторов от газа, ветер от скорости.
///
/// Источники живут на AudioService и «следуют» за дроном, поэтому уничтожение объекта
/// не обрывает звук: мотор плавно гаснет, разовые звуки дослушиваются.
/// </summary>
[DisallowMultipleComponent]
public class DroneAudioController : MonoBehaviour
{
    [SerializeField] private DroneAudioSet audioSet;
    [SerializeField] private DroneMotors motors;
    [SerializeField] private DroneFlightController flightController;

    private Rigidbody body;
    private AudioLoop motorLoop;
    private AudioLoop windLoop;
    private bool motorRunning;
    private float smoothedThrust;

    private void Awake()
    {
        if (motors == null) motors = GetComponent<DroneMotors>();
        if (flightController == null) flightController = GetComponent<DroneFlightController>();
        body = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        if (flightController == null) return;

        flightController.MotorArmed += HandleMotorArmed;
        flightController.MotorDisarmed += HandleMotorDisarmed;
    }

    private void Start()
    {
        // Борт мог быть уже заведён до появления контроллера (респавн/повторный слот).
        if (flightController != null && flightController.isMotorStarted) HandleMotorArmed();
    }

    private void OnDisable()
    {
        if (flightController != null)
        {
            flightController.MotorArmed -= HandleMotorArmed;
            flightController.MotorDisarmed -= HandleMotorDisarmed;
        }

        HandleMotorDisarmed();
    }

    private void Update()
    {
        if (!motorRunning || audioSet == null) return;

        float thrust = motors != null ? Mathf.Clamp01(motors.CurrentThrust01) : 0f;
        smoothedThrust = Mathf.Lerp(smoothedThrust, thrust, Time.deltaTime * 4f);

        if (motorLoop != null)
        {
            // На нулевом газе мотор всё равно слышно на холостых.
            const float idle = 0.25f;
            motorLoop.SetIntensity01(idle + (1f - idle) * smoothedThrust);
        }

        if (windLoop != null && body != null)
        {
            float speed = body.linearVelocity.magnitude;
            float max = Mathf.Max(audioSet.windMinSpeed + 1f, audioSet.windMaxSpeed);
            windLoop.SetIntensity01(Mathf.InverseLerp(audioSet.windMinSpeed, max, speed));
        }
    }

    private void HandleMotorArmed()
    {
        if (motorRunning) return;
        motorRunning = true;

        if (audioSet == null) return;

        PlayOneShot(audioSet.arm);

        // На выходе из Play Mode сервиса уже нет — молча выходим, ничего не создаём.
        AudioService service = AudioService.Instance;
        if (service == null) return;

        if (audioSet.motorLoop != null && audioSet.motorLoop.HasClips)
        {
            motorLoop = service.StartLoop(audioSet.motorLoop, transform, 0.2f);
        }
        else
        {
            // Пока нет сэмпла — процедурный луп с кроссфейдом (моторы уже слышны).
            motorLoop = service.StartLoop(
                ProceduralClips.DroneMotorLoop(), transform, AudioChannel.Drones,
                audioSet.motorVolume, audioSet.motorPitchRange,
                3f, audioSet.motorMaxDistance, 0.2f);
        }

        if (audioSet.windLoop != null && audioSet.windLoop.HasClips)
            windLoop = service.StartLoop(audioSet.windLoop, transform, 0.4f);
    }

    private void HandleMotorDisarmed()
    {
        if (!motorRunning) return;
        motorRunning = false;

        if (audioSet != null) PlayOneShot(audioSet.disarm);

        if (motorLoop != null) { motorLoop.Stop(); motorLoop = null; }
        if (windLoop != null) { windLoop.Stop(); windLoop = null; }
    }

    private void PlayOneShot(AudioCue cue)
    {
        if (cue == null || !cue.HasClips) return;

        AudioService service = AudioService.Instance;
        if (service != null) service.Play3D(cue, transform.position);
    }
}
