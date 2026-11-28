using UnityEngine;

/// <summary>
/// Единственный AudioListener в игре живёт на AudioService и следует за активной камерой.
///
/// Политика «один слушатель» решает сразу две проблемы:
/// 1) Unity не пишет «There are 2 audio listeners in the scene» и 3D-панорама не прыгает;
/// 2) звук не глохнет, когда камера дрона уничтожается вместе с дроном.
/// </summary>
[DefaultExecutionOrder(1000)]
public class ListenerFollower : MonoBehaviour
{
    private const float ResolveInterval = 0.5f;

    private Transform target;
    private float nextResolveTime;

    public Transform Target => target;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        Apply();
    }

    private void LateUpdate()
    {
        ResolveTarget();
        Apply();
    }

    private void Apply()
    {
        if (target == null) return;
        transform.SetPositionAndRotation(target.position, target.rotation);
    }

    private void ResolveTarget()
    {
        if (target != null && target.gameObject.activeInHierarchy) return;
        if (Time.unscaledTime < nextResolveTime) return;

        nextResolveTime = Time.unscaledTime + ResolveInterval;

        // Камеры дронов и меню помечены MainCamera, поэтому Camera.main — самый дешёвый путь.
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.isActiveAndEnabled)
        {
            target = mainCamera.transform;
            return;
        }

        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i];
            if (camera == null || !camera.isActiveAndEnabled) continue;

            target = camera.transform;
            return;
        }

        target = null;
    }
}
