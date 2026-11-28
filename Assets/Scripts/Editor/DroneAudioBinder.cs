using UnityEditor;
using UnityEngine;

public static class DroneAudioBinder
{
    private const string DroneFolder = "Assets/Prefabs/Drones";
    private const string StrikeSetPath = "Assets/Audio/Cues/Drones/StrikeDroneAudio.asset";
    private const string ReconSetPath = "Assets/Audio/Cues/Drones/ReconDroneAudio.asset";
    private const string EWCuePath = "Assets/Audio/Cues/Drones/DroneEWNoise.asset";

    [MenuItem("Tools/DroneSimulator/Impact/2. Attach Drone Audio Sources", false, 201)]
    public static void AttachDroneAudio()
    {
        if (!AssetDatabase.IsValidFolder(DroneFolder))
        {
            Debug.LogError($"[DroneAudioBinder] Папка не найдена: {DroneFolder}");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { DroneFolder });
        int controllers = 0;
        int ewControllers = 0;
        int processed = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".prefab")) continue;

            processed++;
            BindPrefab(path, ref controllers, ref ewControllers);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=lime>[DroneAudioBinder]</color> Обработано префабов: {processed}. " +
                  $"Добавлено DroneAudioController: {controllers}, DroneEWAudio: {ewControllers}.");
    }

    private static void BindPrefab(string path, ref int controllers, ref int ewControllers)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (root == null)
        {
            Debug.LogWarning($"[DroneAudioBinder] Не удалось загрузить префаб: {path}");
            return;
        }

        bool changed = false;

        // 1. Старые компоненты убираем: звук теперь живёт на AudioService.
        //    Ищем по имени типа, чтобы биндер компилировался и после удаления старых скриптов.
        foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;

            string typeName = behaviour.GetType().Name;
            if (typeName != "DroneMotorAudio" && typeName != "EWAudio") continue;

            Object.DestroyImmediate(behaviour);
            changed = true;
        }

        // 2. Корень: DroneAudioController + набор по роли борта.
        DroneAudioController controller = root.GetComponent<DroneAudioController>();
        if (controller == null)
        {
            controller = root.AddComponent<DroneAudioController>();
            changed = true;
            controllers++;
            Debug.Log($"[DroneAudioBinder] {path}: добавлен DroneAudioController.");
        }

        if (AssignField(controller, "motors", root.GetComponent<DroneMotors>())) changed = true;
        if (AssignField(controller, "flightController", root.GetComponent<DroneFlightController>())) changed = true;
        if (AssignField(controller, "audioSet", ResolveDroneSet(path, root))) changed = true;

        // 3. Камера с EWReceiver: DroneEWAudio (2D-шум помех).
        Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
        Camera camera = cameras.Length > 0 ? cameras[0] : null;

        if (camera == null)
        {
            Debug.Log($"[DroneAudioBinder] {path}: камера не найдена — DroneEWAudio не добавлен.");
        }
        else
        {
            EWReceiver receiver = camera.GetComponent<EWReceiver>();
            if (receiver == null) receiver = camera.GetComponentInParent<EWReceiver>();
            if (receiver == null) receiver = root.GetComponentInChildren<EWReceiver>(true);

            DroneEWAudio ewAudio = camera.GetComponent<DroneEWAudio>();
            if (ewAudio == null)
            {
                ewAudio = camera.gameObject.AddComponent<DroneEWAudio>();
                changed = true;
                ewControllers++;
                Debug.Log($"[DroneAudioBinder] {path}: добавлен DroneEWAudio на '{camera.gameObject.name}'.");
            }

            if (AssignField(ewAudio, "receiver", receiver)) changed = true;
            if (AssignField(ewAudio, "ewLoopCue", LoadAsset<AudioCue>(EWCuePath))) changed = true;
        }

        // 4. Пустые локальные AudioSource старой схемы больше не нужны.
        if (RemoveOrphanAudioSources(root)) changed = true;

        if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);

        PrefabUtility.UnloadPrefabContents(root);
    }

    private static DroneAudioSet ResolveDroneSet(string path, GameObject root)
    {
        DroneAudioSet strike = LoadAsset<DroneAudioSet>(StrikeSetPath);
        DroneAudioSet recon = LoadAsset<DroneAudioSet>(ReconSetPath);

        DroneConfig config = null;
        DroneCollision collision = root.GetComponent<DroneCollision>();
        if (collision != null)
        {
            SerializedObject serialized = new SerializedObject(collision);
            SerializedProperty property = serialized.FindProperty("config");
            if (property != null) config = property.objectReferenceValue as DroneConfig;
        }

        if (config != null) return config.droneRole == DroneRole.Recon ? recon : strike;

        if (path.IndexOf("Recon", System.StringComparison.OrdinalIgnoreCase) >= 0) return recon;
        if (path.IndexOf("Gimbal", System.StringComparison.OrdinalIgnoreCase) >= 0) return recon;

        return strike;
    }

    private static bool RemoveOrphanAudioSources(GameObject root)
    {
        bool removed = false;

        foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
        {
            if (source.clip != null || source.playOnAwake) continue;

            Object.DestroyImmediate(source);
            removed = true;
        }

        return removed;
    }

    private static T LoadAsset<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogWarning($"[DroneAudioBinder] Ассет не найден: {path}");
        return asset;
    }

    private static bool AssignField(Object target, string field, Object value)
    {
        if (value == null) return false;

        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null) return false;
        if (property.objectReferenceValue == value) return false;

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }
}
