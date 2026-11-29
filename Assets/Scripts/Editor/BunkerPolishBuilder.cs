using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Идемпотентный билдер «атмосферы» бункера в Assets/Scenes/Bunker(main).unity:
//
// 1) BunkerDustParticles — лёгкие полупрозрачные пылинки (URP-совместимый
//    Sprites/Default, мягкий радиальный спрайт), ~60–80 частиц в объёме зала.
// 2) BunkerLampFlicker — редкое мерцание на двух потолочных лампах
//    (дальняя зона у кровати и проход у стола). Настройки Light НЕ меняются:
//    компонент только читает intensity в Awake и возвращает её же.
// 3) DesktopIconBadge — красный кружок «непрочитано» в правом верхнем углу
//    ComputerOS/Btn_Missions (спрайт точки-прицела, #DB143D).
//
// Пункт меню: Tools ▸ DroneSimulator ▸ Bunker ▸ Build Atmosphere and Badge (Bunker)
public static class BunkerPolishBuilder
{
    private const string ScenePath = "Assets/Scenes/Bunker(main).unity";
    private const string CanvasName = "InteractionCanvas";
    private const string ComputerName = "ComputerOS";
    private const string MissionsIconName = "Btn_Missions";
    private const string BadgeName = "Badge";
    private const string DustObjectName = "BunkerDustParticles";

    private const string TextureFolderParent = "Assets/Textures";
    private const string TextureFolderChild = "UI";
    private const string DustTexturePath = "Assets/Textures/UI/DustParticle.png";
    private const string DustMaterialPath = "Assets/Materials/BunkerDust.mat";
    private const string CircleSpritePath = "Assets/Textures/UI/ReticleCircle.png";

    private const int DustTextureSize = 64;

    // Кружок: 18 px контейнер, 20 px тёмная окантовка, 16 px заливка.
    private const float BadgeRootSize = 18f;
    private const float BadgeOutlineSize = 20f;
    private const float BadgeDotSize = 16f;
    private const float BadgeInset = 12f;

    private static readonly Color BadgeColor = new Color(0.858824f, 0.078431f, 0.239216f, 1f); // #DB143D
    private static readonly Color BadgeOutlineColor = new Color(0.05f, 0.05f, 0.06f, 0.92f);

    // Пылинки: 80 частиц максимум, ~65–70 живых при lifetime 22–40 с.
    private const int DustMaxParticles = 80;
    private const float DustRatePerSecond = 2.2f;
    private const float DustLifetimeMin = 22f;
    private const float DustLifetimeMax = 40f;
    private const float DustSizeMin = 0.006f;
    private const float DustSizeMax = 0.018f;
    private const float DustAlphaMin = 0.05f;
    private const float DustAlphaMax = 0.16f;

    private static readonly Vector3 DustVolumeCenter = new Vector3(-0.2f, -0.25f, 0.5f);
    private static readonly Vector3 DustVolumeSize = new Vector3(5.2f, 2.2f, 9.4f);

    // Лампы: дальняя зона у кровати и проход у стола/радио. Над экраном
    // компьютера (Light_Lamp_03) мерцания нет специально.
    private static readonly string[] FlickerLampNames = { "Light_Lamp_04", "Light_Lamp_02" };

    [MenuItem("Tools/DroneSimulator/Bunker/Build Atmosphere and Badge (Bunker)")]
    public static void BuildAll()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        Transform canvas = FindByName(scene, CanvasName);
        if (canvas == null)
        {
            Debug.LogError($"[BunkerPolishBuilder] В сцене не найден объект {CanvasName}.");
            return;
        }

        bool badge = BuildMissionsBadge(canvas) != null;
        bool dust = BuildDust(scene) != null;
        int lamps = BuildLampFlicker(scene);

        if (!badge || !dust || lamps == 0) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[BunkerPolishBuilder] Готово: пылинки " + DustObjectName + " (максимум " + DustMaxParticles +
                  " частиц), мерцание на " + lamps + " лампах, красный бейдж на " + MissionsIconName + ".");
    }

    [MenuItem("Tools/DroneSimulator/Bunker/Build Ambient Dust (Bunker)")]
    public static void BuildDustOnly()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        if (BuildDust(scene) == null) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerPolishBuilder] Пылинки собраны: " + DustObjectName + ".");
    }

    [MenuItem("Tools/DroneSimulator/Bunker/Build Lamp Flicker (Bunker)")]
    public static void BuildLampFlickerOnly()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        int lamps = BuildLampFlicker(scene);
        if (lamps == 0) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerPolishBuilder] Мерцание повешено на " + lamps + " ламп(ы); настройки Light не менялись.");
    }

    [MenuItem("Tools/DroneSimulator/Bunker/Build Missions Badge (Bunker)")]
    public static void BuildBadgeOnly()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        Transform canvas = FindByName(scene, CanvasName);
        if (canvas == null)
        {
            Debug.LogError($"[BunkerPolishBuilder] В сцене не найден объект {CanvasName}.");
            return;
        }

        if (BuildMissionsBadge(canvas) == null) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerPolishBuilder] Бейдж «непрочитано» собран на " + MissionsIconName + ".");
    }

    private static Scene EnsureSceneOpen()
    {
        Scene active = EditorSceneManager.GetActiveScene();
        if (string.Equals(active.path, ScenePath)) return active;

        if (active.isDirty)
        {
            Debug.LogError("[BunkerPolishBuilder] Открыта другая сцена с несохранёнными изменениями. Сохраните её и повторите.");
            return default;
        }

        return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    // ------------------------------------------------------------ бейдж «непрочитано»

    private static GameObject BuildMissionsBadge(Transform canvas)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
        if (sprite == null)
        {
            Debug.LogError("[BunkerPolishBuilder] Не найден спрайт " + CircleSpritePath +
                           ". Сначала выполните Tools ▸ DroneSimulator ▸ UI ▸ Build HUD Extras (Bunker).");
            return null;
        }

        Transform computer = FindInHierarchy(canvas, ComputerName);
        if (computer == null)
        {
            Debug.LogError($"[BunkerPolishBuilder] В {CanvasName} не найден {ComputerName}.");
            return null;
        }

        Transform icon = FindInHierarchy(computer, MissionsIconName);
        if (icon == null)
        {
            Debug.LogError($"[BunkerPolishBuilder] В {ComputerName} не найдена иконка {MissionsIconName}.");
            return null;
        }

        GameObject badge = TacticalUIBuilder.EnsureChild(icon, BadgeName);
        badge.layer = 5;

        RectTransform rect = TacticalUIBuilder.RT(badge);
        TacticalUIBuilder.SetTopRight(rect, BadgeInset, BadgeInset, BadgeRootSize, BadgeRootSize);

        // Тёмная окантовка: чуть больший круг под заливкой.
        GameObject outlineObject = TacticalUIBuilder.EnsureChild(badge.transform, "Outline");
        outlineObject.layer = 5;
        TacticalUIBuilder.SetCenter(TacticalUIBuilder.RT(outlineObject), BadgeOutlineSize, BadgeOutlineSize, Vector2.zero);

        Image outline = TacticalUIBuilder.EnsureImage(outlineObject, sprite, BadgeOutlineColor, Image.Type.Simple);
        outline.preserveAspect = true;
        outline.raycastTarget = false;

        // Заливка #DB143D.
        GameObject dotObject = TacticalUIBuilder.EnsureChild(badge.transform, "Dot");
        dotObject.layer = 5;
        TacticalUIBuilder.SetCenter(TacticalUIBuilder.RT(dotObject), BadgeDotSize, BadgeDotSize, Vector2.zero);

        Image dot = TacticalUIBuilder.EnsureImage(dotObject, sprite, BadgeColor, Image.Type.Simple);
        dot.preserveAspect = true;
        dot.raycastTarget = false;

        outlineObject.transform.SetSiblingIndex(0);
        dotObject.transform.SetSiblingIndex(1);

        CanvasGroup group = badge.GetComponent<CanvasGroup>();
        if (group == null) group = badge.AddComponent<CanvasGroup>();

        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        DesktopIconBadge component = badge.GetComponent<DesktopIconBadge>();
        if (component == null) component = badge.AddComponent<DesktopIconBadge>();

        var serialized = new SerializedObject(component);
        serialized.FindProperty("group").objectReferenceValue = group;
        serialized.FindProperty("badge").objectReferenceValue = rect;
        serialized.FindProperty("storyProgress").objectReferenceValue =
            Object.FindAnyObjectByType<BunkerStoryProgress>(FindObjectsInactive.Include);
        serialized.FindProperty("briefing").objectReferenceValue =
            Object.FindAnyObjectByType<BunkerWalkieTalkieEvent>(FindObjectsInactive.Include);
        serialized.FindProperty("missionMenu").objectReferenceValue =
            Object.FindAnyObjectByType<MissionMenuController>(FindObjectsInactive.Include);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // Поверх иконки и подписи.
        badge.transform.SetAsLastSibling();
        return badge;
    }

    // ------------------------------------------------------------ лампы

    private static int BuildLampFlicker(Scene scene)
    {
        int count = 0;

        for (int i = 0; i < FlickerLampNames.Length; i++)
        {
            Transform lamp = FindByName(scene, FlickerLampNames[i]);
            if (lamp == null)
            {
                Debug.LogWarning("[BunkerPolishBuilder] Не найдена лампа " + FlickerLampNames[i] + " — пропущена.");
                continue;
            }

            if (lamp.GetComponent<Light>() == null)
            {
                Debug.LogWarning("[BunkerPolishBuilder] На объекте " + FlickerLampNames[i] + " нет Light — пропущен.");
                continue;
            }

            if (lamp.GetComponent<BunkerLampFlicker>() == null)
                lamp.gameObject.AddComponent<BunkerLampFlicker>();

            count++;
        }

        return count;
    }

    // ------------------------------------------------------------ пылинки

    private static GameObject BuildDust(Scene scene)
    {
        Texture2D texture = EnsureDustTexture();
        if (texture == null) return null;

        Material material = EnsureDustMaterial(texture);
        if (material == null) return null;

        Transform existing = FindByName(scene, DustObjectName);
        GameObject root = existing != null ? existing.gameObject : new GameObject(DustObjectName);

        root.transform.position = DustVolumeCenter;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        ParticleSystem system = root.GetComponent<ParticleSystem>();
        if (system == null) system = root.AddComponent<ParticleSystem>();

        ConfigureDust(system, material);
        return root;
    }

    private static void ConfigureDust(ParticleSystem system, Material material)
    {
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(DustLifetimeMin, DustLifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(DustSizeMin, DustSizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 1f, 1f, DustAlphaMin),
            new Color(1f, 1f, 1f, DustAlphaMax));
        main.maxParticles = DustMaxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = DustRatePerSecond;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = DustVolumeSize;
        shape.position = Vector3.zero;

        // Очень медленный дрейф: пылинки «висят» и почти не двигаются.
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.006f, 0.006f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.03f;
        noise.frequency = 0.2f;
        noise.scrollSpeed = 0.02f;
        noise.damping = true;

        ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
        rotation.enabled = false;

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = material;
            renderer.sortingFudge = 0f;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 0.05f;
        }

        system.Play();
    }

    private static Texture2D EnsureDustTexture()
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);
        if (texture != null) return texture;

        if (!AssetDatabase.IsValidFolder(TextureFolderParent + "/" + TextureFolderChild))
            AssetDatabase.CreateFolder(TextureFolderParent, TextureFolderChild);

        GenerateDustTexture();
        AssetDatabase.ImportAsset(DustTexturePath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(DustTexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 128;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);
        if (texture == null)
            Debug.LogError("[BunkerPolishBuilder] Не удалось создать текстуру " + DustTexturePath);

        return texture;
    }

    // Мягкий радиальный градиент: плотный центр, плавно затухающая к нулю кромка.
    private static void GenerateDustTexture()
    {
        int size = DustTextureSize;
        var pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = center;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / radius;

                float alpha = Mathf.Clamp01(1f - distance);
                alpha = Mathf.Pow(alpha, 2.2f);

                byte value = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, value);
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        File.WriteAllBytes(DustTexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }

    private static Material EnsureDustMaterial(Texture2D texture)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);

        if (material == null)
        {
            // Sprites/Default уже используется процедурными винтами витрины:
            // unlit, alpha-blend, без ZWrite — в URP не даёт «розового» шейдера.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogError("[BunkerPolishBuilder] Не найден шейдер Sprites/Default для материала пылинок.");
                return null;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            material = new Material(shader);
            AssetDatabase.CreateAsset(material, DustMaterialPath);
        }

        material.mainTexture = texture;
        material.color = Color.white;

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    // ------------------------------------------------------------ поиск в сцене

    private static Transform FindByName(Scene scene, string objectName)
    {
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            Transform found = FindInHierarchy(rootObject.transform, objectName);
            if (found != null) return found;
        }

        return null;
    }

    private static Transform FindInHierarchy(Transform current, string objectName)
    {
        // У части объектов сцены в имени остался хвостовой пробел
        // (например, "Light_Lamp_02 "), поэтому сравниваем без него.
        if (string.Equals(current.name.Trim(), objectName, System.StringComparison.Ordinal)) return current;

        for (int i = 0; i < current.childCount; i++)
        {
            Transform found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null) return found;
        }

        return null;
    }
}
