using UnityEngine;

public abstract class UIScreen : MonoBehaviour
{
    // Панели при старте сцены массово Show/Hide — это не действие игрока,
    // поэтому звук открытия/закрытия в первые мгновения не играем.
    private const float PanelSoundDelay = 0.35f;

    [SerializeField] protected CanvasGroup group;

    public virtual void Show()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group == null) { Debug.LogError($"[UIScreen] У '{name}' нет компонента CanvasGroup — Show() не сработает.", this); return; }

        bool wasVisible = group.blocksRaycasts && group.alpha > 0.001f;

        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        if (!wasVisible && Time.timeSinceLevelLoad > PanelSoundDelay) UISoundService.PlayPanelOpen();
    }

    public virtual void Hide()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group == null) { Debug.LogError($"[UIScreen] У '{name}' нет компонента CanvasGroup — Hide() не сработает.", this); return; }

        bool wasVisible = group.blocksRaycasts || group.alpha > 0.001f;

        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        if (wasVisible && Time.timeSinceLevelLoad > PanelSoundDelay) UISoundService.PlayPanelClose();
    }
}
