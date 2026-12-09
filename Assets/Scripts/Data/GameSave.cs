using System.IO;
using UnityEngine;

// Координатор сохранений игры.
//
// Сам ничего не хранит: сводит в одну точку уже существующие хранилища —
// progress.json (ProgressService), PlayerPrefs сюжета бункера
// (BunkerStoryProgress) и PlayerPrefs времени бункера (BunkerTimeManager).
// Здесь же живёт ответ «есть ли сохранение» для кнопки «ПРОДОЛЖИТЬ» и
// точечный сброс игрового прогресса для «НОВОЙ ИГРЫ».
//
// Настройки игрока (settings.json, SettingsService) сюда не входят и НИКОГДА
// не сбрасываются: PlayerPrefs.DeleteAll() в проекте не используется.
public static class GameSave
{
    // Признак «сохранение существует». Ставится только реальным сохранением
    // игровой сессии, а не открытием главного меню.
    public const string ExistsKey = "BunkerSave.Exists";
    public const string SchemaKey = "BunkerSave.Schema";

    private const int SchemaVersion = 1;

    public static string ProgressFilePath => Path.Combine(Application.persistentDataPath, "progress.json");

    // Игровая сессия реально началась: игрок зашёл в бункер или в миссию.
    // Нужна, чтобы выход из MainMenu на чистом запуске не создавал фантомный сейв.
    public static bool SessionActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        SessionActive = false;
    }

    // Вызывается при входе в бункер/миссию и при ходе игрового времени.
    public static void MarkSessionActive()
    {
        SessionActive = true;
    }

    // Есть ли что «продолжать»: только так MainMenu решает, показывать ли
    // «ПРОДОЛЖИТЬ»/«НОВАЯ ИГРА» вместо «ИГРАТЬ».
    public static bool HasSave()
    {
        if (!ProgressPolicy.PersistProgress) return false;
        return PlayerPrefs.GetInt(ExistsKey, 0) == 1;
    }

    // Полное сохранение всех игровых данных. Из главного меню на чистом
    // запуске ничего не пишет: SessionActive = false.
    public static void SaveAll()
    {
        if (!ProgressPolicy.PersistProgress) return;
        if (!SessionActive) return;

        ProgressService.Save();
        BunkerStoryProgress.SaveSession();
        BunkerTimeManager.SaveSession();

        PlayerPrefs.SetInt(ExistsKey, 1);
        PlayerPrefs.SetInt(SchemaKey, SchemaVersion);
        PlayerPrefs.Save();
    }

    // «НОВАЯ ИГРА» и Tools ▸ DroneSimulator ▸ Reset Save Progress.
    // Чистит только игровой прогресс; настройки звука/графики/управления и
    // settings.json остаются нетронутыми.
    public static void ResetAllProgress()
    {
        SessionActive = false;

        ProgressService.ResetProgress();
        ProgressService.DeleteStoredProgressFile();

        BunkerStoryProgress.DeleteAllStoredKeys();
        BunkerTimeManager.ResetPersistedTime();

        PlayerPrefs.DeleteKey(ExistsKey);
        PlayerPrefs.DeleteKey(SchemaKey);
        PlayerPrefs.Save();

        Debug.Log("[GameSave] Игровой прогресс сброшен: progress.json, BunkerStory.*, BunkerTime.*. " +
                  "Настройки игрока (settings.json) не тронуты.");
    }
}
