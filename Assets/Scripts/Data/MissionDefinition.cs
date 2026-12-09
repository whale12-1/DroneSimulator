// Data/MissionDefinition.cs
using UnityEngine;

[CreateAssetMenu(menuName = "FPV/Mission")]
public class MissionDefinition : ScriptableObject
{
    [Header("Метаданные")]
    public string id;                      // "mission_01_village"
    public string displayName = "Патруль";
    [TextArea] public string description;
    [TextArea] public string tacticalHint;
    public Sprite preview;

    [Header("Сцена")]
    public string sceneName;               // "Gameplay_Village"

    [Header("Условия")]
    public MissionObjectiveType objectiveType = MissionObjectiveType.DestroyAllTargets;
    public int targetCount = 3;
    public float timeLimit = 0f;           // 0 = без лимита

    [Header("Доступный арсенал")]
    public DroneConfig defaultDrone;
    public DroneConfig[] availableDrones;

    [Header("Прогрессия")]
    public MissionDefinition[] prerequisites;   // открывается после этих
    [Tooltip("Миссия открывается только после того, как игрок принял второй звонок командира в бункере " +
             "(BunkerStoryProgress.CombatBriefingDone). Без этого флага prerequisite-ов достаточно.")]
    public bool requiresCombatBriefing;
    public int rewardPoints = 100;
}

public enum MissionObjectiveType
{
    DestroyAllTargets,
    SurviveTime,
    ReachPoint
}
