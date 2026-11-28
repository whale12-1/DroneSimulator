using UnityEngine;

public class CloseMissionBoardButton : MonoBehaviour
{
    [SerializeField] private GameObject missionBoardWindow;
    [SerializeField] private GameObject computerOS;

    public void OnCloseClicked()
    {
        if (missionBoardWindow != null)
        {
            missionBoardWindow.SetActive(false);
        }

        if (computerOS != null)
        {
            computerOS.SetActive(true);
        }

        // Время и курсор оставлены BunkerModalStack: прямое timeScale = 0 здесь
        // конфликтовало с открытыми окнами бункера (компонент в сценах не используется).
    }
}
