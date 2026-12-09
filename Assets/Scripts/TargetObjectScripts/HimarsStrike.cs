using UnityEngine;
using System.Collections;

public class HimarsStrike : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private VehiclePatrol himarsPatrol;
    [SerializeField] private VehicleHealth himarsHealth; // <--- ДОБАВИЛИ

    [Header("Звук")]
    [Tooltip("Cue пуска ракеты. Пустой cue безопасен — сервис просто пропустит звук.")]
    [SerializeField] private AudioCue launchCue;

    [Header("Стрельба")]
    [SerializeField] private GameObject rocketVFX;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private int rocketsCount = 4;
    [SerializeField] private float delayBetweenRockets = 1.5f;
    [SerializeField] private float waitBeforeFiring = 3f;

    private bool isFiring = false;

    private void Update()
    {
        // Если патруль закончен и мы еще не стреляем
        if (himarsPatrol != null && himarsPatrol.IsFinished && !isFiring)
        {
            StartCoroutine(FireAndRetreatSequence());
        }
    }

    // Залп — только визуал и звук. Отступление РСЗО запускает AmbushMissionDirector
    // строго после уничтожения БТР прикрытия (фаза 3 MissionSequence), поэтому
    // здесь StartRetreat не вызывается вообще: иначе РСЗО уезжала бы по своему
    // таймеру, пока игрок ещё добивает БТР.
    private IEnumerator FireAndRetreatSequence()
    {
        isFiring = true;

        // БТР уже уничтожен (или РСЗО добивают) — залп не начинаем.
        if (IsRetreating) yield break;

        yield return new WaitForSeconds(waitBeforeFiring);

        for (int i = 0; i < rocketsCount; i++)
        {
            // ЗАЩИТА: если РСЗО уничтожена или уже отступает, залп прекращаем,
            // чтобы ракеты не летели с уезжающей машины.
            if (IsDestroyed || IsRetreating) yield break;

            if (rocketVFX != null && spawnPoint != null)
            {
                GameObject rocket = Instantiate(rocketVFX, spawnPoint.position, spawnPoint.rotation);
                Destroy(rocket, 5f);
            }

            if (launchCue != null && spawnPoint != null)
            {
                AudioService service = AudioService.Instance;
                if (service != null) service.Play3D(launchCue, spawnPoint.position);
            }

            yield return new WaitForSeconds(delayBetweenRockets);
        }
    }

    // РСЗО уже отступает: залп на ходу не продолжается.
    private bool IsRetreating => himarsPatrol != null && himarsPatrol.IsRetreating;

    private bool IsDestroyed => himarsHealth != null && himarsHealth.currentHealth <= 0f;
}