using UnityEngine;

// Лёгкий тикер игрового времени бункера.
//
// Создаётся один раз за запуск игры из BunkerTimeManager.EnsureTicker()
// (RuntimeInitializeOnLoadMethod.BeforeSceneLoad) и живёт в DontDestroyOnLoad,
// поэтому часы бункера идут и в Bunker(main), и в PreparingDemo /
// FirstMission(Forest). Само состояние хранится в статике BunkerTimeManager и
// сбрасывается при новом запуске Play Mode / игры.
public sealed class BunkerTimeTicker : MonoBehaviour
{
    private void Update()
    {
        BunkerTimeManager.TickSession(Time.deltaTime);
    }
}
