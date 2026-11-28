using UnityEngine;

public static class AudioApplier
{
    private static bool warningLogged;

    public static void Apply(DroneSimulator.Settings.AudioSettings audio)
    {
        if (audio == null) return;

        if (!AudioBus.Ready)
        {
            AudioListener.volume = Mathf.Clamp01(audio.masterVolume);

            if (!warningLogged)
            {
                warningLogged = true;
                Debug.LogWarning("[AudioApplier] AudioMixer не найден: работает только общая громкость через AudioListener.volume.");
            }

            return;
        }

        warningLogged = false;
        // Мастер применяется через параметр микшера; AudioListener не дублирует его,
        // иначе громкость возводилась бы в квадрат.
        AudioListener.volume = 1f;

        AudioBus.SetVolume(AudioBus.MasterParameter, audio.masterVolume);
        AudioBus.SetVolume(AudioBus.MusicParameter, audio.musicVolume * MusicDuckFactor(audio));
        AudioBus.SetVolume(AudioBus.SfxParameter, audio.sfxVolume);
        AudioBus.SetVolume(AudioBus.DronesParameter, audio.motorsVolume);
        AudioBus.SetVolume(AudioBus.VehiclesParameter, audio.vehiclesVolume);
        AudioBus.SetVolume(AudioBus.ExplosionsParameter, audio.explosionsVolume);
        AudioBus.SetVolume(AudioBus.AmbienceParameter, audio.ambienceVolume);
        AudioBus.SetVolume(AudioBus.EwParameter, audio.ewVolume);
        AudioBus.SetVolume(AudioBus.UiParameter, audio.uiVolume);
        AudioBus.SetVolume(AudioBus.RadioParameter, audio.radioVolume);
        AudioBus.SetVolume(AudioBus.VoiceParameter, audio.voiceVolume);
    }

    // Приглушение музыки — только на паузе. В меню музыка не проваливается:
    // это единственная сцена, где она вообще звучит (аудио-дорожка видеофона).
    private const float PausedMusicDuck = 0.35f;

    private static float MusicDuckFactor(DroneSimulator.Settings.AudioSettings audio)
    {
        if (audio == null || !audio.duckOnMenus) return 1f;
        return GameStateMachine.Current == GameState.Paused ? PausedMusicDuck : 1f;
    }
}
