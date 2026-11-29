using UnityEngine;

/// <summary>
/// Зацикленный звук, которым владеет AudioService, а не игровой объект.
///
/// Источник живёт на корне сервиса (DontDestroyOnLoad), позиция и поворот берутся
/// у follow-трансформа. Поэтому звук мотора/двигателя не обрывается в момент
/// Destroy(gameObject): объект исчез — луп плавно гаснет и голос возвращается в пул.
/// </summary>
public class AudioLoop : MonoBehaviour
{
    private AudioSource source;

    private AudioCue cue;
    private Transform follow;
    private bool hasFollow;

    // Режим «прямой клип» — для процедурных заглушек, которых нет в ассетах.
    private bool directClip;
    private float directVolume = 1f;
    private float directPitchMin = 1f;
    private float directPitchMax = 1f;
    private float directFadeOut = 0.2f;

    private float intensity = 1f;
    private float volumeScale = 1f;
    private float fadeMultiplier;
    private float fadeSpeed;
    private bool fadingOut;
    private bool playing;

    public bool IsPlaying => playing;
    public AudioCue Cue => cue;

    public void Initialize(AudioSource audioSource)
    {
        source = audioSource;

        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
    }

    /// <summary>Запускает cue. Возвращает null, если клипа не найден.</summary>
    public AudioLoop Play(AudioCue newCue, Transform followTransform, float fadeIn)
    {
        if (newCue == null || !newCue.HasClips)
        {
            // Пустой cue не запускает ничего — и не оставляет в голосе старый клип.
            StopNow();
            return null;
        }

        AudioClip clip = newCue.PickClip();
        if (clip == null)
        {
            StopNow();
            return null;
        }

        cue = newCue;
        directClip = false;
        follow = followTransform;
        hasFollow = followTransform != null;
        intensity = 1f;
        volumeScale = 1f;
        playing = true;
        fadingOut = false;

        source.Stop();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = cue.Spatial ? 1f : 0f;
        source.minDistance = Mathf.Max(0.01f, cue.MinDistance);
        source.maxDistance = Mathf.Max(source.minDistance, cue.MaxDistance);
        source.rolloffMode = cue.RolloffMode;
        source.dopplerLevel = cue.DopplerLevel;
        source.ignoreListenerPause = cue.IgnoreListenerPause;
        source.outputAudioMixerGroup = AudioBus.Get(cue.Channel);
        source.pitch = cue.EvaluateLoopPitch(intensity);
        source.volume = 0f;
        source.Play();

        fadeMultiplier = 0f;
        fadeSpeed = fadeIn > 0.01f ? 1f / fadeIn : 1000f;

        if (follow != null) transform.SetPositionAndRotation(follow.position, follow.rotation);
        return this;
    }

    /// <summary>
    /// Запускает готовый клип без AudioCue (процедурные заглушки моторов/шума РЭБ).
    /// spatial=false — 2D-луп (шум приёмника), иначе 3D с линейным затуханием.
    /// </summary>
    public AudioLoop PlayClip(AudioClip clip, Transform followTransform, AudioChannel channel,
                              float volume, Vector2 pitchRange, float minDistance, float maxDistance,
                              float fadeIn, bool spatial = true)
    {
        if (clip == null)
        {
            StopNow();
            return null;
        }

        cue = null;
        directClip = true;
        follow = followTransform;
        hasFollow = followTransform != null;
        intensity = 1f;
        volumeScale = 1f;
        playing = true;
        fadingOut = false;

        directVolume = Mathf.Max(0f, volume);
        directPitchMin = Mathf.Min(pitchRange.x, pitchRange.y);
        directPitchMax = Mathf.Max(pitchRange.x, pitchRange.y);
        directFadeOut = 0.25f;

        source.Stop();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = spatial ? 1f : 0f;
        source.minDistance = Mathf.Max(0.01f, minDistance);
        source.maxDistance = Mathf.Max(source.minDistance, maxDistance);
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.ignoreListenerPause = false;
        source.outputAudioMixerGroup = AudioBus.Get(channel);
        source.pitch = directPitchMin;
        source.volume = 0f;
        source.Play();

        fadeMultiplier = 0f;
        fadeSpeed = fadeIn > 0.01f ? 1f / fadeIn : 1000f;

        if (follow != null) transform.SetPositionAndRotation(follow.position, follow.rotation);
        return this;
    }

    public void SetIntensity01(float value01)
    {
        intensity = Mathf.Clamp01(value01);
    }

    public void SetVolumeScale(float scale)
    {
        volumeScale = Mathf.Max(0f, scale);
    }

    /// <summary>Плавно погасить. fadeOut < 0 — взять значение из cue.</summary>
    public void Stop(float fadeOut = -1f)
    {
        if (!playing) return;

        float duration = fadeOut >= 0f ? fadeOut : (cue != null ? cue.FadeOut : directFadeOut);
        fadingOut = true;
        fadeSpeed = duration > 0.01f ? 1f / duration : 1000f;
    }

    public void StopImmediate()
    {
        StopNow();
    }

    private void Update()
    {
        if (!playing) return;

        // follow уничтожен или выключен (дрон/машина пропали) — гасим без щелчка.
        // Если follow не задан (2D-эмбиент), луп живёт до явного Stop().
        if (hasFollow && (follow == null || !follow.gameObject.activeInHierarchy)) Stop();

        float target = fadingOut ? 0f : 1f;
        fadeMultiplier = Mathf.MoveTowards(fadeMultiplier, target, fadeSpeed * Time.unscaledDeltaTime);

        if (fadingOut && fadeMultiplier <= 0f)
        {
            StopNow();
            return;
        }

        if (source == null) return;

        float targetVolume;
        float targetPitch;

        if (directClip)
        {
            targetVolume = directVolume * intensity * volumeScale;
            targetPitch = Mathf.Lerp(directPitchMin, directPitchMax, intensity);
        }
        else if (cue != null)
        {
            targetVolume = cue.EvaluateLoopVolume(intensity, volumeScale);
            targetPitch = cue.EvaluateLoopPitch(intensity);
        }
        else
        {
            return;
        }

        source.volume = Mathf.Clamp01(targetVolume * fadeMultiplier);
        source.pitch = Mathf.Clamp(targetPitch, 0.1f, 3f);

        if (follow != null) transform.SetPositionAndRotation(follow.position, follow.rotation);
    }

    private void StopNow()
    {
        playing = false;
        fadingOut = false;
        cue = null;
        directClip = false;
        follow = null;
        hasFollow = false;
        fadeMultiplier = 0f;

        if (source == null) return;

        // Голос возвращается в общий пул: мало остановить источник — нужно снять клип
        // и loop, иначе следующий запуск (например, пустой AudioCue у эмбиента)
        // подхватит старый зацикленный клип из пула.
        source.Stop();
        source.clip = null;
        source.loop = false;
        source.volume = 0f;
    }
}
