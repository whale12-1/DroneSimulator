using System.Collections.Generic;
using UnityEngine;

// Горение уничтоженной техники: огонь + дым на обломках.
//
// Создаётся из VehicleHealth.DestroyVehicle() и живёт ребёнком обломка, поэтому
// вместе с ним уезжает/скрывается. Время жизни ограничено, а TrainingManager
// перед сменой главы вызывает DestroyAll() — «призрачный» огонь предыдущего
// этапа гарантированно не остаётся в следующих ангарах.
public sealed class WreckBurnVfx : MonoBehaviour
{
    private static readonly List<WreckBurnVfx> Active = new List<WreckBurnVfx>();

    [SerializeField] private float lifetime = 14f;

    private float destroyAt;
    private bool cleared;

    /// <summary>Создаёт источник горения на обломке. Возвращает null, если префабы не заданы.</summary>
    public static WreckBurnVfx Spawn(Transform owner, GameObject firePrefab, GameObject smokePrefab,
                                     Vector3 localOffset, float scale, float lifetimeSeconds)
    {
        if (owner == null) return null;
        if (firePrefab == null && smokePrefab == null) return null;

        GameObject holder = new GameObject("WreckBurn");
        holder.transform.SetParent(owner, false);
        holder.transform.localPosition = localOffset;
        holder.transform.localRotation = Quaternion.identity;

        WreckBurnVfx burn = holder.AddComponent<WreckBurnVfx>();
        burn.lifetime = Mathf.Max(1f, lifetimeSeconds);
        burn.destroyAt = Time.time + burn.lifetime;

        if (firePrefab != null) burn.SpawnChild(firePrefab, scale);
        if (smokePrefab != null) burn.SpawnChild(smokePrefab, scale);

        return burn;
    }

    /// <summary>Немедленно гасит и удаляет всё горение в сцене (перед сменой главы).</summary>
    public static void DestroyAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            WreckBurnVfx burn = Active[i];
            if (burn == null) continue;

            burn.ClearAndDestroy();
        }

        Active.Clear();
    }

    private void SpawnChild(GameObject prefab, float scale)
    {
        GameObject instance = Instantiate(prefab, transform.position, transform.rotation, transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        float clamped = Mathf.Clamp(scale, 0.05f, 5f);
        instance.transform.localScale = Vector3.one * clamped;
    }

    private void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void Update()
    {
        if (cleared || Time.time < destroyAt) return;

        ClearAndDestroy();
    }

    private void ClearAndDestroy()
    {
        if (cleared) return;
        cleared = true;

        // Сначала гасим партиклы (без предупреждений sub-emitters), затем скрываем
        // и удаляем контейнер: следующий кадр уже без огня и дыма.
        foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particles != null) particles.Clear(true);
        }

        gameObject.SetActive(false);

        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    private void OnDestroy()
    {
        Active.Remove(this);
    }
}
