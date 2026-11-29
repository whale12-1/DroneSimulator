using System;
using UnityEngine;

/// <summary>
/// Единая шина сигналов. Все системы общаются через неё, а не через прямые ссылки.
/// События намеренно приватные — дёргать их можно только через Raise-методы.
/// </summary>
public static class GameEvents
{
    public static event Action<ExplosionEventData> ExplosionOccurred;
    public static event Action<Vector3, MonoBehaviour> DroneExploded;
    public static event Action<DamageData> DamageApplied;
    public static event Action<VehicleHealth> VehicleDestroyed;
    public static event Action<VehicleModule> ModuleDestroyed;
    public static event Action<GameObject> DroneSwitched;

    /// <summary>Попадание по модулю техники (для звука: мангал vs броня).</summary>
    public static event Action<VehicleModule, float, Vector3, bool> ModuleHit;

    /// <summary>Детонация боеукладки (уничтожение машины через AmmoRack).</summary>
    public static event Action<VehicleHealth, Vector3> AmmoDetonation;

    /// <summary>Показано сообщение в субтитрах — радио-бип.</summary>
    public static event Action RadioMessage;

    /// <summary>Началась новая глава обучения.</summary>
    public static event Action TrainingChapterStarted;

    /// <summary>Обучение завершено.</summary>
    public static event Action TrainingCompleted;

    public static void RaiseExplosion(in ExplosionEventData data) => ExplosionOccurred?.Invoke(data);
    public static void RaiseDroneExploded(Vector3 pos, MonoBehaviour drone) => DroneExploded?.Invoke(pos, drone);
    public static void RaiseDamage(in DamageData data) => DamageApplied?.Invoke(data);
    public static void RaiseVehicleDestroyed(VehicleHealth v) => VehicleDestroyed?.Invoke(v);
    public static void RaiseModuleDestroyed(VehicleModule m) => ModuleDestroyed?.Invoke(m);
    public static void RaiseDroneSwitched(GameObject drone) => DroneSwitched?.Invoke(drone);

    public static void RaiseModuleHit(VehicleModule module, float damage, Vector3 point, bool isSplash)
        => ModuleHit?.Invoke(module, damage, point, isSplash);

    public static void RaiseAmmoDetonation(VehicleHealth vehicle, Vector3 point)
        => AmmoDetonation?.Invoke(vehicle, point);

    public static void RaiseRadioMessage() => RadioMessage?.Invoke();

    public static void RaiseTrainingChapterStarted() => TrainingChapterStarted?.Invoke();

    public static void RaiseTrainingCompleted() => TrainingCompleted?.Invoke();

    /// <summary>Сброс между сценами/тестами — статика не должна протекать.</summary>
    public static void ClearAll()
    {
        ExplosionOccurred = null;
        DroneExploded = null;
        DamageApplied = null;
        VehicleDestroyed = null;
        ModuleDestroyed = null;
        DroneSwitched = null;
        ModuleHit = null;
        AmmoDetonation = null;
        RadioMessage = null;
        TrainingChapterStarted = null;
        TrainingCompleted = null;
    }
}