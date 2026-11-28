using UnityEngine;

/// <summary>
/// Набор звуков конкретной машины (БТР, РСЗО). Инспектор — единственное место
/// настройки: подставил другой cue — получил другой звук без правок кода.
/// </summary>
[CreateAssetMenu(fileName = "NewVehicleAudioSet", menuName = "DroneSimulator/Audio/Vehicle Audio Set")]
public class VehicleAudioSet : ScriptableObject
{
    [Header("Двигатель и ход")]
    public AudioCue engineIdle;
    public AudioCue engineLoad;
    public AudioCue tracksLoop;

    [Header("Уничтожение")]
    public AudioCue fireLoop;

    [Header("Бой")]
    public AudioCue shotBurst;
    public AudioCue hitArmor;
    public AudioCue hitCage;
    public AudioCue moduleBreak;
    public AudioCue ammoDetonation;
    public AudioCue rocketLaunch;

    [Header("Лупы: диапазон интенсивности")]
    [Range(0f, 1f)] public float idleIntensity = 0.55f;
    [Range(0f, 1f)] public float idleIntensityAtSpeed = 1f;
}
