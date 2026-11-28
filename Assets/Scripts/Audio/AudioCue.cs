using UnityEngine;

/// <summary>
/// Data-driven описание звука: клипы, разброс громкости/тона, 2D/3D, шина микшера
/// и политика воспроизведения (кулдаун, лимит копий, фейды).
///
/// Всё, что нужно поменять звук, — правится в инспекторе этого ассета:
/// ни один геймплейный скрипт не должен держать AudioClip напрямую.
/// </summary>
[CreateAssetMenu(fileName = "NewAudioCue", menuName = "DroneSimulator/Audio/Audio Cue")]
public class AudioCue : ScriptableObject
{
    [Header("Клипы")]
    [Tooltip("Один из клипов выбирается случайно. Пустой список — cue не играет: вызывающий код сам решает, чем заменить (например, процедурным звуком).")]
    [SerializeField] private AudioClip[] clips = new AudioClip[0];
    [Tooltip("Не повторять один и тот же клип два раза подряд.")]
    [SerializeField] private bool avoidImmediateRepeat = true;

    [Header("Громкость и тон")]
    [SerializeField, Range(0f, 2f)] private float volume = 1f;
    [Tooltip("Случайный разброс громкости одного запуска (умножается на volume).")]
    [SerializeField] private Vector2 volumeRange = new Vector2(0.95f, 1.05f);
    [Tooltip("One-shot: случайный разброс тона. Loop: диапазон «интенсивность 0..1 → тон».")]
    [SerializeField] private Vector2 pitchRange = new Vector2(0.97f, 1.03f);

    [Header("Пространственность")]
    [SerializeField] private bool spatial = true;
    [SerializeField] private float minDistance = 5f;
    [SerializeField] private float maxDistance = 150f;
    [SerializeField] private AudioRolloffMode rolloffMode = AudioRolloffMode.Linear;
    [SerializeField] private float dopplerLevel = 0f;

    [Header("Политика воспроизведения")]
    [Tooltip("Зацикленный звук (моторы, двигатель, эмбиент, горение). Запускается через AudioService.StartLoop().")]
    [SerializeField] private bool loop;
    [Tooltip("Минимальный интервал между двумя запусками одного cue, сек. Защищает от «пулемёта» одинаковых звуков.")]
    [SerializeField] private float cooldown = 0.03f;
    [Tooltip("Сколько копий cue может звучать одновременно. 0 — без ограничения.")]
    [SerializeField] private int maxInstances = 4;
    [Tooltip("Слышно ли звук при AudioListener.pause = true (пауза). Нужно для UI.")]
    [SerializeField] private bool ignoreListenerPause;
    [SerializeField] private float fadeIn;
    [SerializeField] private float fadeOut = 0.15f;

    [Header("Микшер")]
    [SerializeField] private AudioChannel channel = AudioChannel.Sfx;

    // Индекс последнего клипа — только рантайм, чтобы не сериализовать состояние в ассет.
    private int lastClipIndex = -1;

    public bool HasClips
    {
        get
        {
            if (clips == null) return false;

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) return true;
            }

            return false;
        }
    }

    public bool Loop => loop;
    public float Volume => volume;
    public Vector2 VolumeRange => volumeRange;
    public Vector2 PitchRange => pitchRange;
    public bool Spatial => spatial;
    public float MinDistance => minDistance;
    public float MaxDistance => maxDistance;
    public AudioRolloffMode RolloffMode => rolloffMode;
    public float DopplerLevel => dopplerLevel;
    public float Cooldown => cooldown;
    public int MaxInstances => maxInstances;
    public bool IgnoreListenerPause => ignoreListenerPause;
    public float FadeIn => fadeIn;
    public float FadeOut => fadeOut;
    public AudioChannel Channel => channel;

    /// <summary>Случайный клип без повтора предыдущего (если это возможно).</summary>
    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0) return null;
        if (clips.Length == 1) return clips[0];

        for (int attempt = 0; attempt < 4; attempt++)
        {
            int index = Random.Range(0, clips.Length);
            if (clips[index] == null) continue;
            if (avoidImmediateRepeat && index == lastClipIndex) continue;

            lastClipIndex = index;
            return clips[index];
        }

        int fallback = Random.Range(0, clips.Length);
        lastClipIndex = fallback;
        return clips[fallback];
    }

    /// <summary>Громкость одного запуска: base * случайный разброс.</summary>
    public float PickVolume()
    {
        float min = Mathf.Min(volumeRange.x, volumeRange.y);
        float max = Mathf.Max(volumeRange.x, volumeRange.y);
        return volume * (Mathf.Approximately(min, max) ? min : Random.Range(min, max));
    }

    /// <summary>Тон одного запуска: случайный из диапазона.</summary>
    public float PickPitch()
    {
        float min = Mathf.Min(pitchRange.x, pitchRange.y);
        float max = Mathf.Max(pitchRange.x, pitchRange.y);
        return Mathf.Approximately(min, max) ? min : Random.Range(min, max);
    }

    /// <summary>Громкость loop-источника: база * интенсивность * масштаб.</summary>
    public float EvaluateLoopVolume(float intensity01, float volumeScale)
    {
        return volume * Mathf.Clamp01(intensity01) * Mathf.Max(0f, volumeScale);
    }

    /// <summary>Тон loop-источника: 0 — нижняя граница pitchRange, 1 — верхняя.</summary>
    public float EvaluateLoopPitch(float intensity01)
    {
        float min = Mathf.Min(pitchRange.x, pitchRange.y);
        float max = Mathf.Max(pitchRange.x, pitchRange.y);
        return Mathf.Lerp(min, max, Mathf.Clamp01(intensity01));
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (volumeRange.x < 0f) volumeRange.x = 0f;
        if (volumeRange.y < 0f) volumeRange.y = 0f;
        if (pitchRange.x <= 0f) pitchRange.x = 0.01f;
        if (pitchRange.y <= 0f) pitchRange.y = 0.01f;
        if (maxDistance < minDistance) maxDistance = minDistance;
        if (cooldown < 0f) cooldown = 0f;
        if (maxInstances < 0) maxInstances = 0;
        if (fadeIn < 0f) fadeIn = 0f;
        if (fadeOut < 0f) fadeOut = 0f;
    }
#endif
}
