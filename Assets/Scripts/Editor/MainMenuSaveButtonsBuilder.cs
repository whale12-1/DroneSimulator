using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Собирает в MainMenu две кнопки сохранения — «ПРОДОЛЖИТЬ» и «НОВАЯ ИГРА».
//
// Кнопки клонируются из существующей PlayButton, поэтому спрайт, цвета, шрифт
// и LayoutElement совпадают один-в-один, а VerticalLayoutGroup главной панели
// расставляет их без правок вёрстки. Идемпотентно: повторный запуск обновляет
// подписи и обработчики, а не плодит копии.
//
// Видимость кнопок (ИГРАТЬ / ПРОДОЛЖИТЬ + НОВАЯ ИГРА) переключает
// MainMenuController в рантайме — сцена всегда содержит все три.
public static class MainMenuSaveButtonsBuilder
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";

    private const string PlayButtonName = "PlayButton";
    private const string ContinueButtonName = "ContinueButton";
    private const string NewGameButtonName = "NewGameButton";

    private const string ContinueLabel = "ПРОДОЛЖИТЬ";
    private const string NewGameLabel = "НОВАЯ ИГРА";

    [MenuItem("Tools/DroneSimulator/UI/Build MainMenu Save Buttons", false, 320)]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        MainMenuController controller = Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogError("[MainMenuSaveButtons] В сцене MainMenu нет MainMenuController.");
            return;
        }

        Transform playButton = FindInScene(scene, PlayButtonName);
        if (playButton == null)
        {
            Debug.LogError($"[MainMenuSaveButtons] Не найдена кнопка '{PlayButtonName}'.");
            return;
        }

        Transform container = playButton.parent;
        int playIndex = playButton.GetSiblingIndex();

        Button continueButton = EnsureButton(playButton, container, ContinueButtonName, ContinueLabel);
        Button newGameButton = EnsureButton(playButton, container, NewGameButtonName, NewGameLabel);

        if (continueButton != null)
        {
            WireButton(continueButton, controller.OnContinueGame);
            continueButton.transform.SetSiblingIndex(playIndex);
        }

        if (newGameButton != null)
        {
            WireButton(newGameButton, controller.OnNewGame);
            newGameButton.transform.SetSiblingIndex(playIndex + 1);
        }

        // Сериализованные ссылки контроллера: меню работает и без поиска по имени.
        SerializedObject so = new SerializedObject(controller);
        SetReference(so, "playButton", playButton.GetComponent<Button>());
        if (continueButton != null) SetReference(so, "continueButton", continueButton);
        if (newGameButton != null) SetReference(so, "newGameButton", newGameButton);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[MainMenuSaveButtons] Кнопки «ПРОДОЛЖИТЬ» и «НОВАЯ ИГРА» в MainMenu готовы " +
                  "(порядок: ПРОДОЛЖИТЬ, НОВАЯ ИГРА, ИГРАТЬ).");
    }

    private static void SetReference(SerializedObject so, string propertyName, Object value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            Debug.LogWarning($"[MainMenuSaveButtons] У MainMenuController нет поля '{propertyName}'.");
            return;
        }

        property.objectReferenceValue = value;
    }

    // Кнопка уже есть — обновляем подпись; иначе клонируем PlayButton.
    private static Button EnsureButton(Transform template, Transform container, string name, string label)
    {
        Transform existing = FindChild(container, name);
        GameObject target = existing != null ? existing.gameObject : CloneButton(template, container, name);

        TMP_Text text = target.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = label;

        Button button = target.GetComponent<Button>();
        if (button == null) Debug.LogError($"[MainMenuSaveButtons] У '{name}' нет компонента Button.");

        return button;
    }

    private static GameObject CloneButton(Transform template, Transform container, string name)
    {
        GameObject clone = Object.Instantiate(template.gameObject, container);
        clone.name = name;
        clone.SetActive(true);

        Undo.RegisterCreatedObjectUndo(clone, "Create " + name);
        return clone;
    }

    // Персистентные вызовы клона убираем целиком: иначе «ПРОДОЛЖИТЬ» унаследовала
    // бы OnOpenMissions от PlayButton.
    private static void WireButton(Button button, UnityEngine.Events.UnityAction action)
    {
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);

        button.onClick.RemoveAllListeners();
        UnityEventTools.AddVoidPersistentListener(button.onClick, action);
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChild(root.transform, name);
            if (found != null) return found;
        }

        return null;
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }

        return null;
    }
}
