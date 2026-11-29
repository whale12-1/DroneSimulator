using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Клик по недоступной кнопке: стандартный Button не вызывает onClick при
/// interactable = false, поэтому «нельзя» озвучиваем отдельным обработчиком.
/// </summary>
public class UISoundClickGuard : MonoBehaviour, IPointerClickHandler
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (button == null) button = GetComponent<Button>();
        if (button == null || button.interactable) return;

        UISoundService.PlayDenied();
    }
}
