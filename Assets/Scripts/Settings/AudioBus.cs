using UnityEngine;
using UnityEngine.Audio;

public static class AudioBus
{
    // Exposed-параметры микшера (Assets/Resources/Audio/MainMixer.mixer).
    public const string MasterParameter = "MasterVolume";
    public const string MusicParameter = "MusicVolume";
    public const string SfxParameter = "SfxVolume";
    public const string DronesParameter = "DronesVolume";
    public const string VehiclesParameter = "VehiclesVolume";
    public const string ExplosionsParameter = "ExplosionsVolume";
    public const string AmbienceParameter = "AmbienceVolume";
    public const string UiParameter = "UiVolume";
    public const string RadioParameter = "RadioVolume";
    public const string VoiceParameter = "VoiceVolume";
    public const string EwParameter = "EwVolume";

    private const string ResourcePath = "Audio/MainMixer";

    private static bool loadAttempted;
    private static AudioMixer mixer;
    private static AudioMixerGroup masterGroup;
    private static AudioMixerGroup musicGroup;
    private static AudioMixerGroup sfxGroup;
    private static AudioMixerGroup dronesGroup;
    private static AudioMixerGroup vehiclesGroup;
    private static AudioMixerGroup explosionsGroup;
    private static AudioMixerGroup ambienceGroup;
    private static AudioMixerGroup radioGroup;
    private static AudioMixerGroup ewGroup;
    private static AudioMixerGroup uiGroup;
    private static AudioMixerGroup voiceGroup;

    public static AudioMixer Mixer
    {
        get
        {
            Load();
            return mixer;
        }
    }

    public static AudioMixerGroup Master
    {
        get
        {
            Load();
            return masterGroup;
        }
    }

    public static AudioMixerGroup Music
    {
        get
        {
            Load();
            return musicGroup;
        }
    }

    public static AudioMixerGroup Sfx
    {
        get
        {
            Load();
            return sfxGroup;
        }
    }

    public static AudioMixerGroup Drones
    {
        get
        {
            Load();
            return dronesGroup != null ? dronesGroup : sfxGroup;
        }
    }

    public static AudioMixerGroup Vehicles
    {
        get
        {
            Load();
            return vehiclesGroup != null ? vehiclesGroup : sfxGroup;
        }
    }

    public static AudioMixerGroup Explosions
    {
        get
        {
            Load();
            return explosionsGroup != null ? explosionsGroup : sfxGroup;
        }
    }

    public static AudioMixerGroup Ambience
    {
        get
        {
            Load();
            return ambienceGroup != null ? ambienceGroup : masterGroup;
        }
    }

    public static AudioMixerGroup Radio
    {
        get
        {
            Load();
            if (radioGroup != null) return radioGroup;
            return voiceGroup != null ? voiceGroup : masterGroup;
        }
    }

    public static AudioMixerGroup EW
    {
        get
        {
            Load();
            return ewGroup;
        }
    }

    public static AudioMixerGroup UI
    {
        get
        {
            Load();
            return uiGroup;
        }
    }

    public static AudioMixerGroup Voice
    {
        get
        {
            Load();
            return voiceGroup;
        }
    }

    /// <summary>
    /// Группа по логической шине. Если новая группа ещё не создана в микшере
    /// (например, AudioMixerBuilder не запускали), отдаём ближайшего родителя —
    /// звук не пропадает, просто идёт через SFX/Master.
    /// </summary>
    public static AudioMixerGroup Get(AudioChannel channel)
    {
        Load();

        switch (channel)
        {
            case AudioChannel.Master: return masterGroup;
            case AudioChannel.Sfx: return sfxGroup;
            case AudioChannel.Drones: return Drones;
            case AudioChannel.Vehicles: return Vehicles;
            case AudioChannel.Explosions: return Explosions;
            case AudioChannel.Ambience: return Ambience;
            case AudioChannel.UI: return uiGroup != null ? uiGroup : masterGroup;
            case AudioChannel.Radio: return Radio;
            case AudioChannel.Voice: return voiceGroup != null ? voiceGroup : Radio;
            case AudioChannel.Music: return musicGroup != null ? musicGroup : masterGroup;
            case AudioChannel.EW: return ewGroup != null ? ewGroup : masterGroup;
            default: return sfxGroup != null ? sfxGroup : masterGroup;
        }
    }

    public static bool Ready
    {
        get
        {
            Load();
            return mixer != null;
        }
    }

    public static bool SetVolume(string parameter, float linear)
    {
        Load();
        if (mixer == null || string.IsNullOrEmpty(parameter)) return false;

        float clamped = Mathf.Clamp01(linear);
        float decibels = clamped <= 0.0001f ? -80f : 20f * Mathf.Log10(clamped);
        return mixer.SetFloat(parameter, decibels);
    }

    public static void Reset()
    {
        loadAttempted = false;
        mixer = null;
        masterGroup = null;
        musicGroup = null;
        sfxGroup = null;
        dronesGroup = null;
        vehiclesGroup = null;
        explosionsGroup = null;
        ambienceGroup = null;
        radioGroup = null;
        ewGroup = null;
        uiGroup = null;
        voiceGroup = null;
    }

    private static void Load()
    {
        if (loadAttempted) return;
        loadAttempted = true;

        mixer = Resources.Load<AudioMixer>(ResourcePath);
        if (mixer == null)
        {
            Debug.LogWarning("[AudioBus] Не найден Assets/Resources/Audio/MainMixer.mixer. Ползунки категорий не действуют, общая громкость идёт через AudioListener.volume.");
            return;
        }

        masterGroup = FindGroup("Master");
        sfxGroup = FindGroup("Master/SFX");
        dronesGroup = FindGroup("Master/SFX/SFX_Drones");
        vehiclesGroup = FindGroup("Master/SFX/SFX_Vehicles");
        explosionsGroup = FindGroup("Master/SFX/SFX_Explosions");
        ambienceGroup = FindGroup("Master/Ambience");
        musicGroup = FindGroup("Master/Music");
        radioGroup = FindGroup("Master/Radio");
        uiGroup = FindGroup("Master/UI");
        voiceGroup = FindGroup("Master/Voice");
        ewGroup = FindGroup("Master/EW");
    }

    private static AudioMixerGroup FindGroup(string path)
    {
        if (mixer == null || string.IsNullOrEmpty(path)) return null;

        AudioMixerGroup[] groups = mixer.FindMatchingGroups(path);
        if (groups != null && groups.Length > 0) return groups[0];

        // FindMatchingGroups понимает и полный путь, и короткое имя — пробуем оба.
        string shortName = path.Substring(path.LastIndexOf('/') + 1);
        if (shortName == path) return null;

        groups = mixer.FindMatchingGroups(shortName);
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }
}
