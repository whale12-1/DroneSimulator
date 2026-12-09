using UnityEditor;
using UnityEngine;

// Пункт меню для быстрого сброса игрового прогресса в редакторе.
//
// Чистит ТОЛЬКО прогресс игры: progress.json (миссии, очки, разблокировки),
// ключи PlayerPrefs BunkerStory.* (сюжет, звонки, бейджи, день) и
// BunkerTime.* (игровое время). Настройки игрока (settings.json) и PlayerPrefs
// настроек не затрагиваются, PlayerPrefs.DeleteAll() не используется.
public static class SaveProgressMenu
{
    [MenuItem("Tools/DroneSimulator/Reset Save Progress", false, 30)]
    public static void ResetSaveProgress()
    {
        GameSave.ResetAllProgress();

        Debug.Log("[GameSave] Прогресс игры сброшен: progress.json удалён, ключи BunkerStory.* и BunkerTime.* удалены. " +
                  "Настройки игрока (settings.json) не тронуты.");
    }
}
