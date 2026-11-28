using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Страховка политики «один слушатель»: гасит любые чужие AudioListener
/// (камеры дронов, сцены, сторонние префабы).
///
/// Нужен потому, что при двух активных слушателях Unity пишет предупреждение,
/// а 3D-панорама зависит от того, какой слушатель «победил». Штатно слушатели
/// удалены из префабов/сцен editor-инструментом, guard закрывает остатки и
/// будущие ассеты из маркетплейса.
/// </summary>
public class AudioListenerGuard : MonoBehaviour
{
    private const float ScanInterval = 1f;

    private AudioListener owned;
    private float nextScanTime;

    public void Initialize(AudioListener listener)
    {
        owned = listener;
        if (owned != null) owned.enabled = true;

        Scan();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameEvents.DroneSwitched += OnDroneSwitched;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameEvents.DroneSwitched -= OnDroneSwitched;
    }

    private void Update()
    {
        if (owned == null) return;
        if (Time.unscaledTime < nextScanTime) return;

        nextScanTime = Time.unscaledTime + ScanInterval;
        Scan();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Scan();
    }

    private void OnDroneSwitched(GameObject drone)
    {
        Scan();
    }

    private void Scan()
    {
        if (owned == null) return;

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include);

        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener listener = listeners[i];
            if (listener == null || listener == owned) continue;
            if (!listener.enabled) continue;

            listener.enabled = false;
        }
    }
}
