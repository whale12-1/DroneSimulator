using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Единый расчёт урона по площади.
/// Убирает дублирование между DroneCollision / InterceptorCollision / DroppedBomb.
/// </summary>
public static class ExplosionService
{
    private struct SplashTarget
    {
        public IDamageable Target;
        public Transform Root;
        public float Distance;      // до поверхности коллайдера, не до transform.position
        public Vector3 Point;       // ближайшая точка на поверхности — она же точка попадания
        public bool IsModule;       // VehicleModule (а не агрегат VehicleHealth)
        public bool IsDeflector;    // мангал/решётка
        public bool IsVehicleHealth;
    }

    // Заряд сработал вплотную к решётке этой машины — её «тень» накрывает модули за ней.
    private struct DeflectorContact
    {
        public Transform Root;
    }

    /// <param name="lethalRadius">Радиус полного поражения; 0 — доля от radius (BlastModel).</param>
    /// <param name="ignoredTarget">Цель, уже получившая прямой урон, — чтобы не платить дважды.</param>
    public static void ApplySplash(Vector3 center, float radius, float baseDamage,
                                   WarheadType warhead,
                                   Collider ignoredCollider = null,
                                   GameObject source = null,
                                   float lethalRadius = 0f,
                                   IDamageable ignoredTarget = null)
    {
        if (radius <= 0f || baseDamage <= 0f) return;

        float lethal = BlastModel.LethalRadius(radius, lethalRadius);
        Collider[] hits = Physics.OverlapSphere(center, radius);
        Transform sourceRoot = source != null ? source.transform.root : null;

        // Один модуль может иметь несколько коллайдеров (у корпуса БТР их четыре).
        // Раньше каждый коллайдер наносил урон отдельно — корпус получал в 2–4 раза
        // больше расчётного. Теперь цель обрабатывается один раз по ближайшему коллайдеру.
        var targets = new List<SplashTarget>(hits.Length);
        var deflectorContacts = new List<DeflectorContact>(4);

        foreach (Collider col in hits)
        {
            if (col == null) continue;
            if (col == ignoredCollider) continue;
            if (sourceRoot != null && col.transform.root == sourceRoot) continue;

            IDamageable target = ResolveDamageable(col);
            if (target == null) continue;
            if (ignoredTarget != null && target.Equals(ignoredTarget)) continue;

            Vector3 point = ClosestSurfacePoint(col, center);
            float distance = Vector3.Distance(center, point);

            VehicleModule module = target as VehicleModule;
            bool isDeflector = module != null && module.IsJetDeflector;
            Transform root = col.transform.root;

            if (isDeflector && distance <= ArmorModel.DeflectorContactRange)
                AddDeflectorContact(deflectorContacts, root);

            int existing = IndexOf(targets, target);
            if (existing >= 0)
            {
                if (distance < targets[existing].Distance)
                {
                    SplashTarget updated = targets[existing];
                    updated.Distance = distance;
                    updated.Point = point;
                    targets[existing] = updated;
                }

                continue;
            }

            targets.Add(new SplashTarget
            {
                Target = target,
                Root = root,
                Distance = distance,
                Point = point,
                IsModule = module != null,
                IsDeflector = isDeflector,
                IsVehicleHealth = target is VehicleHealth
            });
        }

        foreach (SplashTarget hit in targets)
        {
            // Корневой MeshCollider машины дублирует её модули: если модули уже посчитаны,
            // отдельный удар по «силуэту» только зря сливал бы общий ресурс корпуса.
            if (hit.IsVehicleHealth && HasModuleOfRoot(targets, hit.Root)) continue;

            float attenuation = BlastModel.Falloff(hit.Distance, radius, lethal);
            float finalDamage = baseDamage * attenuation;

            // «Тень» навесной брони: осколки от заряда на решётке / за решёткой
            // не должны пробивать бронекорпус под ней.
            if (!hit.IsDeflector && IsSheltered(center, hit, deflectorContacts))
                finalDamage *= ArmorModel.DeflectorBlastShield;

            if (finalDamage <= ArmorModel.MinDamage) continue;

            Vector3 dir = hit.Point - center;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up;
            else dir.Normalize();

            hit.Target.ApplyDamage(new DamageData(
                finalDamage, hit.Point, -dir, dir, warhead, ModuleType.Armor, source, isSplash: true));
        }
    }

    private static void AddDeflectorContact(List<DeflectorContact> contacts, Transform root)
    {
        for (int i = 0; i < contacts.Count; i++)
        {
            if (contacts[i].Root == root) return;
        }

        contacts.Add(new DeflectorContact { Root = root });
    }

    private static bool HasModuleOfRoot(List<SplashTarget> targets, Transform root)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].IsModule && targets[i].Root == root) return true;
        }

        return false;
    }

    private static bool IsSheltered(Vector3 center, SplashTarget hit, List<DeflectorContact> contacts)
    {
        // 1. Заряд сработал вплотную к решётке этой машины.
        for (int i = 0; i < contacts.Count; i++)
        {
            if (contacts[i].Root == hit.Root) return true;
        }

        if (hit.Point == center) return false;

        // 2. Настоящая тень: луч из эпицентра в ближайшую точку цели упирается
        //    в гаситель этой же машины — осколки перехвачены решёткой.
        if (!Physics.Linecast(center, hit.Point, out RaycastHit info, ~0, QueryTriggerInteraction.Ignore))
            return false;

        VehicleModule blocker = ResolveDamageable(info.collider) as VehicleModule;
        if (blocker == null || !blocker.IsJetDeflector) return false;

        return blocker.transform.root == hit.Root && !blocker.Equals(hit.Target);
    }

    /// <summary>
    /// Ближайшая точка на поверхности коллайдера. Если эпицентр внутри — вернёт его же
    /// (дистанция 0, полный урон), что для контактного взрыва и нужно.
    /// </summary>
    private static Vector3 ClosestSurfacePoint(Collider col, Vector3 center)
    {
        // Для невыпуклого MeshCollider (корпус техники) ClosestPoint не поддерживается —
        // берём ближайшую точку его bounding box.
        if (col is MeshCollider mesh && !mesh.convex)
            return col.bounds.ClosestPoint(center);

        return col.ClosestPoint(center);
    }

    private static int IndexOf(List<SplashTarget> list, IDamageable target)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Target.Equals(target)) return i;
        }

        return -1;
    }

    public static IDamageable ResolveDamageable(Collider col)
    {
        if (col == null) return null;

        // Приоритет: сам коллайдер → родители → дети.
        // ВАЖНО: для интерфейсов ?? не ловит "fake null" у уничтоженных компонентов,
        // поэтому проверяем явно.
        IDamageable d = col.GetComponent<IDamageable>();
        if (d != null) return d;

        d = col.GetComponentInParent<IDamageable>();
        if (d != null) return d;

        return col.GetComponentInChildren<IDamageable>();
    }
}