using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    [SerializeField] private CanvasGroup loadingScreen;
    [Tooltip("Полоса прогресса загрузки: Image с Fill Method = Horizontal. Может быть пустой.")]
    [SerializeField] private Image loadingProgressFill;
    [Tooltip("Длительность плавного УХОДА экрана загрузки (unscaled). Появление всегда мгновенное.")]
    [SerializeField] private float loadingFadeDuration = 0.2f;
    [Tooltip("Сколько секунд шторка остаётся непрозрачной ПОСЛЕ активации новой сцены, прежде чем начать fade out.")]
    [SerializeField] private float postActivationHold = 0.9f;
    [Tooltip("Устаревшее поле: в сцене Boot сохранено 1.5. Используется только как фолбэк, если postActivationHold <= 0. Со старой задержкой НЕ суммируется.")]
    [SerializeField] private float postLoadDelay = 1.5f;
    [SerializeField] private float restoreWaitTimeout = 3f;
    [Tooltip("Приоритет отрисовки шторки. Должен быть выше любого UI сцен (MissionHUD 50, плашка победы 55, бункер 200).")]
    [SerializeField] private int loadingSortingOrder = 30000;

    private bool isLoading;
    private int operationId;
    private Canvas loadingCanvas;

    public bool IsLoading => isLoading;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("[SceneLoader] Обнаружен дубликат SceneLoader. Лишний компонент удаляется, GameObject остаётся.");
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        ResolveLoadingCanvas();

        // В кадре активации новой сцены Unity пересобирает иерархию: если кто-то
        // тронул CanvasGroup шторки, состояние возвращается к непрозрачному.
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (Instance == this) Instance = null;
    }

    public static void EnsureInstance()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("SceneLoader");
            go.AddComponent<SceneLoader>();
        }
    }

    public void LoadAsync(string sceneName)
    {
        if (isLoading)
        {
            Debug.LogWarning($"[SceneLoader] Загрузка уже выполняется, повторный вызов для {sceneName} проигнорирован.");
            return;
        }

        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[SceneLoader] Имя сцены не задано.");
            return;
        }

        if (!IsSceneInBuildSettings(sceneName))
        {
            Debug.LogError($"[SceneLoader] Сцена '{sceneName}' не найдена в Build Settings. Загрузка отменена.");
            return;
        }

        // Шторка накрывает экран в том же кадре, что и нажатие кнопки, и ДО вызова
        // LoadSceneAsync. Раньше она проявлялась 0.2 с уже во время загрузки, и на
        // быстрой сцене активация успевала пройти при alpha ≈ 0.7 — игрок видел
        // кадр новой сцены сквозь полупрозрачную плашку.
        ShowCurtainImmediately();

        isLoading = true;
        StartCoroutine(LoadRoutine(sceneName, ++operationId));
    }

    private static bool IsSceneInBuildSettings(string sceneName)
    {
        int count = SceneManager.sceneCountInBuildSettings;
        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName)
                return true;
        }

        return false;
    }

    private IEnumerator LoadRoutine(string sceneName, int id)
    {
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError($"[SceneLoader] Сцена не найдена или не добавлена в Build Settings: {sceneName}");
            FinishLoading(id);
            yield break;
        }

        op.allowSceneActivation = false;
        while (op.progress < 0.9f)
        {
            AssertCurtainOpaque();
            SetProgress(op.progress / 0.9f);
            yield return null;
        }

        SetProgress(1f);
        AssertCurtainOpaque();

        op.allowSceneActivation = true;
        while (!op.isDone)
        {
            // В кадре активации Unity пересобирает сцену — шторка обязана остаться
            // полностью непрозрачной, иначе виден «просвет» на один кадр.
            AssertCurtainOpaque();
            yield return null;
        }

        // Сцена активна. Держим шторку ещё postActivationHold секунд (unscaled,
        // чтобы пауза и замедление времени не влияли), — за это время успевают
        // инициализироваться камера, освещение, AudioListener и HUD миссии.
        AssertCurtainOpaque();
        yield return new WaitForSecondsRealtime(ResolvePostActivationHold());

        yield return WaitForBunkerRestore();

        // Пока шторка уходит, isLoading остаётся true: HUD/IMGUI миссии не должны
        // проступать сквозь ещё не убранную плашку.
        if (id != operationId) yield break;

        yield return FadeCurtainOut();
        FinishLoading(id);
    }

    // Выдержка после активации сцены. postLoadDelay из сцены Boot (1.5 с) со
    // значением по умолчанию НЕ суммируется и используется только как фолбэк.
    private float ResolvePostActivationHold()
    {
        float hold = postActivationHold > 0f ? postActivationHold : postLoadDelay;
        return Mathf.Clamp(hold, 0.05f, 3f);
    }

    private IEnumerator WaitForBunkerRestore()
    {
        BunkerStateRestorer restorer = FindFirstObjectByType<BunkerStateRestorer>();
        if (restorer == null)
            yield break;

        float deadline = Time.unscaledTime + restoreWaitTimeout;
        while (restorer.IsRestoring && Time.unscaledTime < deadline)
            yield return null;
    }

    private void ResolveLoadingCanvas()
    {
        if (loadingScreen == null) return;

        if (loadingCanvas == null) loadingCanvas = loadingScreen.GetComponent<Canvas>();
        if (loadingCanvas == null) loadingCanvas = loadingScreen.GetComponentInChildren<Canvas>(true);
        if (loadingCanvas == null) loadingCanvas = loadingScreen.GetComponentInParent<Canvas>(true);

        ApplySortingOrder();
    }

    // Шторка должна быть выше любого UI сцен. Раньше это держалось только на
    // значении из сцены Boot (1000) — теперь приоритет гарантируется кодом.
    private void ApplySortingOrder()
    {
        if (loadingCanvas == null) return;

        loadingCanvas.overrideSorting = true;
        loadingCanvas.sortingOrder = loadingSortingOrder;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!isLoading) return;

        AssertCurtainOpaque();
        ApplySortingOrder();
    }

    // Экран загрузки появляется МГНОВЕННО (alpha = 1) ещё до LoadSceneAsync:
    // между кликом и выгрузкой старой сцены не должно быть ни одного кадра просвета.
    private void ShowCurtainImmediately()
    {
        if (loadingScreen == null) return;

        ResolveLoadingCanvas();

        loadingScreen.gameObject.SetActive(true);
        loadingScreen.alpha = 1f;
        loadingScreen.blocksRaycasts = true;
        loadingScreen.interactable = false;

        SetProgress(0f);
    }

    private void AssertCurtainOpaque()
    {
        if (loadingScreen == null) return;

        if (!loadingScreen.gameObject.activeSelf) loadingScreen.gameObject.SetActive(true);
        if (loadingScreen.alpha < 1f) loadingScreen.alpha = 1f;
        if (!loadingScreen.blocksRaycasts) loadingScreen.blocksRaycasts = true;
    }

    private IEnumerator FadeCurtainOut()
    {
        if (loadingScreen == null) yield break;

        float duration = Mathf.Max(0.01f, loadingFadeDuration);
        while (loadingScreen.alpha > 0f)
        {
            loadingScreen.alpha = Mathf.MoveTowards(loadingScreen.alpha, 0f, Time.unscaledDeltaTime / duration);
            yield return null;
        }

        loadingScreen.alpha = 0f;
    }

    // isLoading снимается только ПОСЛЕ ухода шторки: пока она на экране, HUD миссии
    // (MissionHud / ReconHUD / StrikeHUD / плашка победы) не проступает сквозь неё.
    private void FinishLoading(int id)
    {
        if (id != operationId) return;

        isLoading = false;

        if (loadingScreen != null)
        {
            loadingScreen.alpha = 0f;
            loadingScreen.blocksRaycasts = false;
        }

        SetProgress(0f);
    }

    private void SetProgress(float normalized)
    {
        if (loadingProgressFill == null) return;

        loadingProgressFill.fillAmount = Mathf.Clamp01(normalized);
    }
}
