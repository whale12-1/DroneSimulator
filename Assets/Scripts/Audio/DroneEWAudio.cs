using UnityEngine;

/// <summary>
/// Шум помех бортового приёмника (2D, шина EW) + полоса «сигнал теряется» за границей
/// полигона. Заменяет старый EWAudio: источник живёт на AudioService, а не на камере.
/// </summary>
[DisallowMultipleComponent]
public class DroneEWAudio : MonoBehaviour
{
    [SerializeField] private EWReceiver receiver;
    [SerializeField] private AudioCue ewLoopCue;

    [Header("Процедурная заглушка (пока нет сэмпла)")]
    [SerializeField, Range(0f, 1f)] private float maxVolume = 0.3f;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.2f);
    [SerializeField] private float smoothing = 6f;

    private AudioLoop loop;
    private float smoothedJam;

    private void Awake()
    {
        if (receiver == null) receiver = GetComponent<EWReceiver>();
        if (receiver == null) receiver = GetComponentInParent<EWReceiver>();
        if (receiver == null) receiver = GetComponentInChildren<EWReceiver>();
    }

    private void Start()
    {
        AudioService service = AudioService.Instance;
        if (service == null) return;

        if (ewLoopCue != null && ewLoopCue.HasClips)
        {
            loop = service.StartLoop(ewLoopCue, transform, 0.5f);
        }
        else
        {
            loop = service.StartLoop(ProceduralClips.EWNoiseLoop(), transform, AudioChannel.EW,
                maxVolume, pitchRange, 5f, 120f, 0.5f, spatial: false);
        }

        if (loop != null) loop.SetIntensity01(0f);
    }

    private void Update()
    {
        if (loop == null) return;

        float receiverJam = receiver != null ? Mathf.Clamp01(receiver.jamIntensity) : 0f;
        float jam = Mathf.Max(receiverJam, Mathf.Clamp01(EWService.BoundaryJamIntensity));

        smoothedJam = Mathf.Lerp(smoothedJam, jam, Time.deltaTime * smoothing);
        loop.SetIntensity01(smoothedJam);
    }

    private void OnDisable()
    {
        if (loop == null) return;

        loop.Stop();
        loop = null;
    }
}
