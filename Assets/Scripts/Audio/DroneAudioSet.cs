using UnityEngine;

/// <summary>
/// Набор звуков конкретного типа борта (ударный FPV, разведчик, перехватчик).
///
/// Меняется в инспекторе префаба/контроллера: другой мотор, другой ветер, другой
/// арминг — это просто другой ассет, код не правится.
/// </summary>
[CreateAssetMenu(fileName = "NewDroneAudioSet", menuName = "DroneSimulator/Audio/Drone Audio Set")]
public class DroneAudioSet : ScriptableObject
{
    [Header("Разовые звуки")]
    public AudioCue arm;
    public AudioCue disarm;

    [Header("Циклы")]
    public AudioCue motorLoop;
    public AudioCue windLoop;

    [Header("Мотор: процедурная заглушка, пока нет сэмпла")]
    [Tooltip("Диапазон тона лупа: 0 — холостой газ, 1 — полный.")]
    public Vector2 motorPitchRange = new Vector2(0.75f, 1.6f);
    [Range(0f, 1f)] public float motorVolume = 0.35f;
    public float motorMaxDistance = 150f;

    [Header("Ветер на скорости")]
    [Tooltip("Скорость, с которой ветер начинает слышаться, м/с.")]
    public float windMinSpeed = 6f;
    [Tooltip("Скорость, на которой ветер выходит на полную, м/с.")]
    public float windMaxSpeed = 45f;
}
