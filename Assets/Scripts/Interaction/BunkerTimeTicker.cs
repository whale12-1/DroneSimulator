using UnityEngine;
using UnityEngine.SceneManagement;

// Лёгкий тикер игрового времени бункера.
//
// Создаётся один раз за запуск игры из BunkerTimeManager.EnsureTicker()
// (RuntimeInitializeOnLoadMethod.BeforeSceneLoad) и живёт в DontDestroyOnLoad,
// поэтому часы бункера идут и в Bunker(main), и в PreparingDemo /
// FirstMission(Forest). Само состояние хранится в статике BunkerTimeManager и
// сохраняется на диск через GameSave.
//
// Здесь же — точки сохранения прогресса: раз в 10–15 секунд геймплея, перед
// выгрузкой сцены, при сворачивании и при выходе из игры. GameSave сам не даёт
// создать «фантомный» сейв из главного меню на чистом запуске.
public sealed class BunkerTimeTicker : MonoBehaviour
{
    [Tooltip("Как часто писать сохранение во время геймплея, секунды реального времени.")]
    [SerializeField] private float saveIntervalSeconds = 12f;

    private float nextSaveTime;

    private void Awake()
    {
        nextSaveTime = Time.unscaledTime + SaveInterval;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
    }

    private void Update()
    {
        BunkerTimeManager.TickSession(Time.deltaTime);

        if (Time.unscaledTime < nextSaveTime) return;

        nextSaveTime = Time.unscaledTime + SaveInterval;
        GameSave.SaveAll();
    }

    private void OnApplicationQuit()
    {
        GameSave.SaveAll();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) GameSave.SaveAll();
    }

    // Переход между сценами (бункер -> миссия, миссия -> бункер, выход в меню):
    // пишем прогресс сразу после выгрузки сцены. Состояние часов и сюжета живёт
    // в статике, поэтому выгрузка сцены его не портит.
    private void HandleSceneUnloaded(Scene scene)
    {
        GameSave.SaveAll();
    }

    private float SaveInterval => Mathf.Clamp(saveIntervalSeconds, 5f, 60f);
}
