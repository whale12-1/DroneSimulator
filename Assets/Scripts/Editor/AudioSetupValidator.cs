using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Лёгкий QA-инструмент звуковой системы.
///
/// Проверяет то, что чаще всего ломается руками:
/// • дубли AudioListener (в сцене и в префабах дронов);
/// • наличие SoundLibrary/MainMixer и всех 11 групп микшера;
/// • какие AudioCue ещё без клипов — это чек-лист «что закинуть».
/// </summary>
public static class AudioSetupValidator
{
    private const string DroneFolder = "Assets/Prefabs/Drones";
    private const string LibraryPath = "Audio/SoundLibrary";
    private const string MixerPath = "Audio/MainMixer";

    private static readonly string[] ExpectedGroups =
    {
        "Master", "SFX", "SFX_Drones", "SFX_Vehicles", "SFX_Explosions",
        "Ambience", "Radio", "UI", "Voice", "Music", "EW"
    };

    [MenuItem("Tools/DroneSimulator/Audio/Validate Audio Setup", false, 100)]
    public static void Validate()
    {
        StringBuilder report = new StringBuilder();
        int problems = 0;

        report.AppendLine("<b>[AudioSetup] Проверка звуковой системы</b>");

        // ------------------------------------------------------------ Слушатели
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
        report.AppendLine($"Слушателей в открытых сценах: {listeners.Length} (ожидается 1 в Play Mode, 0 в Edit Mode)");

        if (listeners.Length > 1)
        {
            problems++;
            report.AppendLine("  ! Дубли AudioListener — Unity будет ругаться, 3D-панорама непредсказуема:");

            foreach (AudioListener listener in listeners)
            {
                if (listener == null) continue;
                report.AppendLine("    - " + PathOf(listener.transform) + " (" + listener.gameObject.scene.name + ")");
            }
        }

        int prefabListeners = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { DroneFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            int count = prefab.GetComponentsInChildren<AudioListener>(true).Length;
            prefabListeners += count;
            if (count > 0) report.AppendLine("  ! AudioListener в префабе дрона: " + path);
        }

        report.AppendLine($"AudioListener в префабах дронов: {prefabListeners} (ожидается 0)");
        if (prefabListeners > 0) problems++;

        // ------------------------------------------------------------ Сервис и библиотека
        AudioService service = AudioService.Instance;
        report.AppendLine("AudioService: " + (Application.isPlaying
            ? (service != null ? "OK (экземпляр есть)" : "НЕ СОЗДАН")
            : "создаётся автоматически в Play Mode"));

        if (Application.isPlaying && service == null) problems++;

        SoundLibrary library = Resources.Load<SoundLibrary>(LibraryPath);
        report.AppendLine("SoundLibrary: " + (library == null ? "НЕ НАЙДЕНА (Resources/" + LibraryPath + ")" : "OK"));
        if (library == null) problems++;

        // ------------------------------------------------------------ Микшер
        AudioMixer mixer = Resources.Load<AudioMixer>(MixerPath);
        if (mixer == null)
        {
            problems++;
            report.AppendLine("MainMixer: НЕ НАЙДЕН (Resources/" + MixerPath + ")");
        }
        else
        {
            List<string> missing = new List<string>();

            foreach (string groupName in ExpectedGroups)
            {
                bool found = false;
                AudioMixerGroup[] groups = mixer.FindMatchingGroups(groupName);

                if (groups != null)
                {
                    foreach (AudioMixerGroup group in groups)
                    {
                        if (group != null && group.name == groupName) { found = true; break; }
                    }
                }

                if (!found) missing.Add(groupName);
            }

            report.AppendLine("MainMixer: " + (missing.Count == 0
                ? "OK (11 групп на месте)"
                : "не хватает групп: " + string.Join(", ", missing.ToArray())));

            if (missing.Count > 0) problems++;
        }

        // ------------------------------------------------------------ Cue без клипов
        string[] cueGuids = AssetDatabase.FindAssets("t:AudioCue");
        List<string> emptyCues = new List<string>();

        foreach (string guid in cueGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioCue cue = AssetDatabase.LoadAssetAtPath<AudioCue>(path);
            if (cue == null || cue.HasClips) continue;

            emptyCues.Add(path.Replace("Assets/Audio/Cues/", string.Empty).Replace(".asset", string.Empty));
        }

        report.AppendLine($"AudioCue без клипов: {emptyCues.Count} из {cueGuids.Length} — чек-лист для сэмплов:");

        emptyCues.Sort();
        foreach (string cueName in emptyCues)
            report.AppendLine("  · " + cueName);

        // ------------------------------------------------------------ Привязки SoundLibrary
        if (library != null)
        {
            List<string> unbound = new List<string>();
            System.Reflection.PropertyInfo[] properties = typeof(SoundLibrary).GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            foreach (System.Reflection.PropertyInfo property in properties)
            {
                if (property.PropertyType != typeof(AudioCue)) continue;

                AudioCue cue = property.GetValue(library, null) as AudioCue;
                if (cue == null) unbound.Add(property.Name);
            }

            report.AppendLine("SoundLibrary: не привязано полей: " + unbound.Count +
                              (unbound.Count > 0 ? " (" + string.Join(", ", unbound.ToArray()) + ")" : string.Empty));
        }
        if (problems == 0) Debug.Log(report.ToString());
        else Debug.LogWarning(report.ToString());
    }

    private static string PathOf(Transform transform)
    {
        StringBuilder path = new StringBuilder(transform.name);

        while (transform.parent != null)
        {
            transform = transform.parent;
            path.Insert(0, transform.name + "/");
        }

        return path.ToString();
    }
}
