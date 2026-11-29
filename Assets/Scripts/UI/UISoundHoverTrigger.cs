using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Звук наведения на кнопку. Навешивается UISoundService.Attach на все Button,
/// кулдаун общий (в UISoundService) — при быстром движении мыши не спамит.
/// </summary>
public class UISoundHoverTrigger : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData eventData)
    {
        UISoundService.PlayHover();
    }
}
