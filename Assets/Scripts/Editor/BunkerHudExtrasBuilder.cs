using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Идемпотентная сборка двух HUD-элементов бункера в Assets/Scenes/Bunker(main).unity:
//
// 1) InteractionCanvas/CenterReticle — точка-прицел в центре экрана. Сиблинг 1:
//    выше StoryClockHUD, ниже подсказок и всех модальных окон. Круглый спрайт
//    ReticleCircle.png генерируется процедурно (в HUF Pack круга нет).
// 2) ComputerOS/TerminalFooter/DesktopClock — системные часы рабочего стола в правом
//    краю футера терминала: одна строка «ДЕНЬ N  |  ЧЧ:ММ» тем же шрифтом и с тем же
//    отступом, что у правого текста TerminalHeader; без плашки и красных полос.
//    Подсказка «Esc / E — выйти» переезжает строго в центр того же футера.
//
// Повторный запуск обновляет существующие объекты и ссылки, дубликаты не создаются.
public static class BunkerHudExtrasBuilder
{
    private const string ScenePath = "Assets/Scenes/Bunker(main).unity";
    private const string CanvasName = "InteractionCanvas";
    private const string ComputerName = "ComputerOS";
    private const string FooterName = "TerminalFooter";
    private const string ReticleName = "CenterReticle";
    private const string ClockName = "DesktopClock";
    private const string ClockLabelName = "Label";
    private const string FooterHintName = "Center";
    private const string FooterLegacyHintName = "Right";

    private const string SpriteFolderParent = "Assets/Textures";
    private const string SpriteFolderChild = "UI";
    private const string ReticleSpritePath = "Assets/Textures/UI/ReticleCircle.png";
    private const int ReticleSpriteSize = 64;

    // Размеры точки в UI-единицах канваса 1920x1080 (= px при 1080p):
    // в покое 7 px, при наведении 7 * 1.65 ≈ 11.6 px.
    private const float ReticleRootSize = 24f;
    private const float ReticleDotSize = 7f;
    private const float ReticleShadowSize = 11.5f;

    private static readonly Color ReticleIdleColor = new Color(1f, 1f, 1f, 0.55f);
    private static readonly Color ReticleFocusColor = new Color(1f, 0.97f, 0.92f, 0.95f);
    private static readonly Color ReticleShadowIdleColor = new Color(0f, 0f, 0f, 0.5f);
    private static readonly Color ReticleShadowFocusColor = new Color(0f, 0f, 0f, 0.7f);

    // Часы — текст прямо на фоне TerminalFooter. Отступ справа (24 px), шрифт 12 pt,
    // цвет white α0.45 и characterSpacing 1.5 повторяют TerminalHeader/Right
    // («СИСТЕМА: ОНЛАЙН»), поэтому виджет читается как часть той же строки терминала.
    private const float ClockWidth = 300f;
    private const float ClockRightInset = 24f;
    private const float FooterHeight = 48f;
    private const float FooterHintWidth = 420f;
    private const float ClockFontSize = 12f;
    private const float ClockCharacterSpacing = 1.5f;
    private const string ClockSampleText = "ДЕНЬ 1  |  06:00";
    private const string ClockLineFormat = "ДЕНЬ {0}  |  {1}";
    private const string FooterHintText = "Esc / E — выйти";

    private static readonly Color ClockTextColor = new Color(1f, 1f, 1f, 0.45f);

    [MenuItem("Tools/DroneSimulator/UI/Build HUD Extras (Bunker)")]
    public static void BuildAll()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        Transform canvas = FindByName(scene, CanvasName);
        if (canvas == null)
        {
            Debug.LogError($"[BunkerHudExtrasBuilder] В сцене не найден объект {CanvasName}.");
            return;
        }

        bool reticleBuilt = BuildReticle(canvas) != null;
        bool clockBuilt = BuildClock(canvas) != null;

        if (!reticleBuilt || !clockBuilt) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerHudExtrasBuilder] HUD собран: CenterReticle (точка 7 px, сиблинг 1) и " +
                  "ComputerOS/TerminalFooter/DesktopClock (правый край футера, «ДЕНЬ N  |  ЧЧ:ММ»). " +
                  "Спрайт точки: " + ReticleSpritePath + ".");
    }

    [MenuItem("Tools/DroneSimulator/UI/Build Center Reticle (Bunker)")]
    public static void BuildCenterReticle()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        Transform canvas = FindByName(scene, CanvasName);
        if (canvas == null)
        {
            Debug.LogError($"[BunkerHudExtrasBuilder] В сцене не найден объект {CanvasName}.");
            return;
        }

        if (BuildReticle(canvas) == null) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerHudExtrasBuilder] CenterReticle собран: точка 7 px (фокус ≈ 11.6 px), " +
                  "тень 11.5 px, сиблинг 1 — под модальными окнами.");
    }

    [MenuItem("Tools/DroneSimulator/UI/Build Desktop Clock (Bunker)")]
    public static void BuildDesktopClock()
    {
        Scene scene = EnsureSceneOpen();
        if (!scene.IsValid()) return;

        Transform canvas = FindByName(scene, CanvasName);
        if (canvas == null)
        {
            Debug.LogError($"[BunkerHudExtrasBuilder] В сцене не найден объект {CanvasName}.");
            return;
        }

        if (BuildClock(canvas) == null) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BunkerHudExtrasBuilder] ComputerOS/TerminalFooter/DesktopClock собран: одна строка " +
                  "«ДЕНЬ N  |  ЧЧ:ММ» в правом краю футера, подсказка «Esc / E — выйти» — по центру.");
    }

    private static Scene EnsureSceneOpen()
    {
        Scene active = EditorSceneManager.GetActiveScene();
        if (string.Equals(active.path, ScenePath)) return active;

        if (active.isDirty)
        {
            Debug.LogError("[BunkerHudExtrasBuilder] Открыта другая сцена с несохранёнными изменениями. Сохраните её и повторите.");
            return default;
        }

        return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    // ------------------------------------------------------------ точка-прицел

    private static GameObject BuildReticle(Transform canvas)
    {
        Sprite sprite = LoadReticleSprite();
        if (sprite == null) return null;

        GameObject root = TacticalUIBuilder.EnsureChild(canvas, ReticleName);
        root.layer = 5;

        DestroyDuplicates(canvas, ReticleName, root);

        RectTransform rect = TacticalUIBuilder.RT(root);
        TacticalUIBuilder.SetCenter(rect, ReticleRootSize, ReticleRootSize, Vector2.zero);

        // Тёмная подложка чуть больше точки: читаемость на светлых экранах,
        // на тёмных стенах бункера остаётся только белая точка.
        Image shadow = BuildDot(root.transform, "Shadow", sprite, ReticleShadowSize, ReticleShadowIdleColor);
        Image dot = BuildDot(root.transform, "Dot", sprite, ReticleDotSize, ReticleIdleColor);
        shadow.transform.SetSiblingIndex(0);
        dot.transform.SetSiblingIndex(1);

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        if (group == null) group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        CenterReticleController controller = root.GetComponent<CenterReticleController>();
        if (controller == null) controller = root.AddComponent<CenterReticleController>();

        var serialized = new SerializedObject(controller);
        serialized.FindProperty("group").objectReferenceValue = group;
        serialized.FindProperty("reticle").objectReferenceValue = rect;
        serialized.FindProperty("dot").objectReferenceValue = dot;
        serialized.FindProperty("shadow").objectReferenceValue = shadow;
        serialized.FindProperty("detector").objectReferenceValue =
            Object.FindAnyObjectByType<PlayerInteractionDetector>(FindObjectsInactive.Include);
        serialized.FindProperty("idleScale").floatValue = 1f;
        serialized.FindProperty("focusScale").floatValue = 1.65f;
        serialized.FindProperty("idleColor").colorValue = ReticleIdleColor;
        serialized.FindProperty("focusColor").colorValue = ReticleFocusColor;
        serialized.FindProperty("idleShadowColor").colorValue = ReticleShadowIdleColor;
        serialized.FindProperty("focusShadowColor").colorValue = ReticleShadowFocusColor;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // Ниже подсказок, субтитров и всех модальных окон; выше StoryClockHUD.
        root.transform.SetSiblingIndex(1);
        return root;
    }

    private static Image BuildDot(Transform parent, string name, Sprite sprite, float size, Color color)
    {
        GameObject go = TacticalUIBuilder.EnsureChild(parent, name);
        go.layer = 5;

        RectTransform rect = TacticalUIBuilder.RT(go);
        TacticalUIBuilder.SetCenter(rect, size, size, Vector2.zero);

        Image image = TacticalUIBuilder.EnsureImage(go, sprite, color, Image.Type.Simple);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Sprite LoadReticleSprite()
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ReticleSpritePath);
        if (sprite != null) return sprite;

        if (!AssetDatabase.IsValidFolder(SpriteFolderParent + "/" + SpriteFolderChild))
            AssetDatabase.CreateFolder(SpriteFolderParent, SpriteFolderChild);

        GenerateReticleSprite();
        AssetDatabase.ImportAsset(ReticleSpritePath, ImportAssetOptions.ForceUpdate);
        ConfigureSpriteImporter(ReticleSpritePath);

        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ReticleSpritePath);
        if (sprite == null)
            Debug.LogError("[BunkerHudExtrasBuilder] Не удалось создать спрайт " + ReticleSpritePath);

        return sprite;
    }

    // Белый круг с аналитическим сглаживанием: 4x4 подвыборки на пиксель.
    // Цвет белый, форма задаётся альфой — Image тонирует её нужным цветом.
    private static void GenerateReticleSprite()
    {
        int size = ReticleSpriteSize;
        var pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = center - 1f;
        const int samples = 4;
        const float sampleCount = samples * samples;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float covered = 0f;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float px = x + (sx + 0.5f) / samples - (center + 0.5f);
                        float py = y + (sy + 0.5f) / samples - (center + 0.5f);
                        if (px * px + py * py <= radius * radius) covered += 1f;
                    }
                }

                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(covered / sampleCount * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        File.WriteAllBytes(ReticleSpritePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }

    private static void ConfigureSpriteImporter(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError("[BunkerHudExtrasBuilder] Нет импортера текстуры для " + assetPath);
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 128;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.sRGBTexture = true;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------ часы рабочего стола

    private static GameObject BuildClock(Transform canvas)
    {
        Transform computer = FindInHierarchy(canvas, ComputerName);
        if (computer == null)
        {
            Debug.LogError($"[BunkerHudExtrasBuilder] В {CanvasName} не найден {ComputerName}.");
            return null;
        }

        Transform footer = FindInHierarchy(computer, FooterName);
        if (footer == null)
        {
            Debug.LogError($"[BunkerHudExtrasBuilder] В {ComputerName} не найден {FooterName}.");
            return null;
        }

        EnsureFooterCenterHint(footer);

        GameObject root = ResolveClockRoot(computer, footer);
        root.layer = 5;

        // Часы — в правом краю футера: тот же отступ 24 px, что у правого текста
        // TerminalHeader («СИСТЕМА: ОНЛАЙН»); по высоте занимают весь футер.
        RectTransform rect = TacticalUIBuilder.RT(root);
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-ClockRightInset, 0f);
        rect.sizeDelta = new Vector2(ClockWidth, 0f);

        // Старая плашка с красной полосой, разделителем и двумя строками не нужна.
        DestroyChild(root.transform, "Plate");
        DestroyChild(root.transform, "Accent");
        DestroyChild(root.transform, "Divider");
        DestroyChild(root.transform, "Time");
        DestroyChild(root.transform, "Day");

        GameObject labelObject = TacticalUIBuilder.EnsureChild(root.transform, ClockLabelName);
        labelObject.layer = 5;

        RectTransform labelRect = TacticalUIBuilder.RT(labelObject);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = TacticalUIBuilder.EnsureText(labelObject, ClockSampleText,
            ClockFontSize, ClockTextColor, TextAlignmentOptions.MidlineRight);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.characterSpacing = ClockCharacterSpacing;
        label.raycastTarget = false;

        // В стилистике шапки текст лежит прямо на фоне футера — без Outline.
        Outline outline = labelObject.GetComponent<Outline>();
        if (outline != null) Object.DestroyImmediate(outline, true);

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        if (group == null) group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        ComputerDesktopClock clock = root.GetComponent<ComputerDesktopClock>();
        if (clock == null) clock = root.AddComponent<ComputerDesktopClock>();

        var serialized = new SerializedObject(clock);
        serialized.FindProperty("group").objectReferenceValue = group;
        serialized.FindProperty("label").objectReferenceValue = label;
        serialized.FindProperty("computerUI").objectReferenceValue = computer.GetComponent<ComputerUIController>();
        serialized.FindProperty("missionMenu").objectReferenceValue =
            Object.FindAnyObjectByType<MissionMenuController>(FindObjectsInactive.Include);
        serialized.FindProperty("droneShop").objectReferenceValue =
            Object.FindAnyObjectByType<DroneShopController>(FindObjectsInactive.Include);
        serialized.FindProperty("timeManager").objectReferenceValue =
            Object.FindAnyObjectByType<BunkerTimeManager>();
        serialized.FindProperty("storyProgress").objectReferenceValue =
            Object.FindAnyObjectByType<BunkerStoryProgress>();
        serialized.FindProperty("lineFormat").stringValue = ClockLineFormat;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // Последний ребёнок футера: часы рисуются над его пластиной.
        root.transform.SetAsLastSibling();
        return root;
    }

    // Идемпотентно возвращает единственный объект часов: сначала ищет его в футере,
    // затем переносит из старого места (ComputerOS) и лишь в крайнем случае создаёт.
    private static GameObject ResolveClockRoot(Transform computer, Transform footer)
    {
        GameObject root = TacticalUIBuilder.FindChild(footer, ClockName);

        if (root == null)
        {
            Transform legacy = FindInHierarchy(computer, ClockName);
            if (legacy != null)
            {
                root = legacy.gameObject;
                root.transform.SetParent(footer, false);
            }
        }

        if (root == null) root = TacticalUIBuilder.CreateRect(ClockName, footer);

        DestroyDuplicates(computer, ClockName, root);
        return root;
    }

    // Подсказка выхода: объект Center строго в центре футера. Старый Right
    // переименовывается (текст, шрифт и цвет сохраняются), Left не затрагивается.
    private static void EnsureFooterCenterHint(Transform footer)
    {
        GameObject center = TacticalUIBuilder.FindChild(footer, FooterHintName);

        if (center == null)
        {
            GameObject legacy = TacticalUIBuilder.FindChild(footer, FooterLegacyHintName);
            if (legacy != null && IsFooterHint(legacy))
            {
                legacy.name = FooterHintName;
                center = legacy;
            }
        }

        if (center == null) center = TacticalUIBuilder.CreateRect(FooterHintName, footer);

        // Частично собранное состояние: вторая подсказка справа больше не нужна.
        GameObject stale = TacticalUIBuilder.FindChild(footer, FooterLegacyHintName);
        if (stale != null && stale != center && IsFooterHint(stale))
            Object.DestroyImmediate(stale, true);

        center.layer = 5;

        RectTransform rect = TacticalUIBuilder.RT(center);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(FooterHintWidth, FooterHeight);

        TextMeshProUGUI label = center.GetComponent<TextMeshProUGUI>();
        if (label == null)
            label = TacticalUIBuilder.EnsureText(center, FooterHintText, ClockFontSize,
                ClockTextColor, TextAlignmentOptions.Midline);

        label.alignment = TextAlignmentOptions.Midline;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        if (string.IsNullOrEmpty(label.text)) label.text = FooterHintText;

        // Слева — «ВЫБЕРИТЕ РАЗДЕЛ», справа — часы, подсказка между ними.
        center.transform.SetSiblingIndex(Mathf.Clamp(1, 0, footer.childCount - 1));
    }

    private static bool IsFooterHint(GameObject candidate)
    {
        TextMeshProUGUI label = candidate.GetComponent<TextMeshProUGUI>();
        return label != null && label.text.StartsWith("Esc", System.StringComparison.Ordinal);
    }

    private static void DestroyChild(Transform parent, string childName)
    {
        GameObject child = TacticalUIBuilder.FindChild(parent, childName);
        if (child != null) Object.DestroyImmediate(child, true);
    }

    // Удаляет лишние объекты с тем же именем, оставляя ровно один (keep).
    private static void DestroyDuplicates(Transform parent, string objectName, GameObject keep)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.gameObject == keep) continue;

            if (child.name == objectName)
            {
                Object.DestroyImmediate(child.gameObject, true);
                continue;
            }

            DestroyDuplicates(child, objectName, keep);
        }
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
        if (current.name == objectName) return current;

        for (int i = 0; i < current.childCount; i++)
        {
            Transform found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null) return found;
        }

        return null;
    }
}
