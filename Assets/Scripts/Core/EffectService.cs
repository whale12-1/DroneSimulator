using UnityEngine;

/// <summary>
/// Фасад для эффектов и одноразовых звуков.
///
/// Звук больше не держит собственный пул: воспроизведение и пулинг живут в AudioService
/// (2D/3D голоса, лимиты, микшер, «переживание» уничтожения объекта). Здесь остались
/// только совместимые методы для существующих вызовов и спавн VFX.
/// </summary>
public static class EffectService
{
    public static void Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return;
        Object.Instantiate(prefab, position, rotation);
    }

    public static void Spawn(GameObject prefab, Vector3 position)
    {
        Spawn(prefab, position, Quaternion.identity);
    }

    /// <summary>Data-driven звук в точке мира. Возвращает false, если cue пуст или сервис недоступен.</summary>
    public static bool PlayCue(AudioCue cue, Vector3 position, float volumeScale = 1f)
    {
        if (cue == null) return false;

        AudioService service = AudioService.EnsureInstance();
        if (service == null) return false;

        return service.Play3D(cue, position, volumeScale);
    }

    /// <summary>Legacy-путь для готового клипа (процедурные заглушки).</summary>
    public static void PlaySound(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip == null) return;

        AudioService service = AudioService.EnsureInstance();
        if (service != null && service.Play3D(clip, position, AudioChannel.Sfx, volume)) return;

        // Последний фолбэк: сервис недоступен (например, вызов из edit-mode теста).
        AudioSource.PlayClipAtPoint(clip, position, Mathf.Clamp01(volume));
    }
}

