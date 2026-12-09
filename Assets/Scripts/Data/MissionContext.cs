using UnityEngine;

public enum MissionResult
{
    None,
    Success,
    Failed
}

public static class MissionContext
{
    public static MissionDefinition Current { get; private set; }
    public static DroneConfig SelectedDrone { get; private set; }

    // Результаты последней сессии
    public static MissionResult LastResult { get; private set; } = MissionResult.None;
    public static float LastTimeElapsed { get; private set; }
    public static int LastTargetsDestroyed { get; private set; }

    /// <summary>
    /// Человекочитаемая причина последнего поражения (заполняет директор миссии).
    /// Дебриф показывает её отдельной строкой: титр с причиной живёт всего
    /// несколько секунд и до панели разбора не доживает.
    /// </summary>
    public static string LastFailureReason { get; private set; }

    public static bool ReturnedFromMission { get; set; }

    // При выключенном Domain Reload статические поля переживают перезапуск
    // Play Mode. Новая сессия всегда начинается с пустого контекста миссии,
    // чтобы в бункере не сработал возврат из прошлого прогона.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewSession()
    {
        Current = null;
        SelectedDrone = null;
        LastResult = MissionResult.None;
        LastTimeElapsed = 0f;
        LastTargetsDestroyed = 0;
        LastFailureReason = null;
        ReturnedFromMission = false;
    }

    public static void Begin(MissionDefinition mission, DroneConfig drone)
    {
        Current = mission;
        SelectedDrone = drone;
        LastResult = MissionResult.None;
        LastTimeElapsed = 0;
        LastTargetsDestroyed = 0;
        LastFailureReason = null;
    }

    /// <summary>Причина поражения для дебрифа (null — причины нет / миссия успешна).</summary>
    public static void SetFailureReason(string reason)
    {
        LastFailureReason = string.IsNullOrEmpty(reason) ? null : reason;
    }

    public static void MarkResult(MissionResult result, int targetsDestroyed, float timeElapsed)
    {
        LastResult = result;
        LastTargetsDestroyed = targetsDestroyed;
        LastTimeElapsed = timeElapsed;
    }

    public static void Clear()
    {
        Current = null;
        SelectedDrone = null;
        LastResult = MissionResult.None;
    }
}