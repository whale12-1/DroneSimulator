using UnityEngine;
using TMPro;

public class InteractionUIController : MonoBehaviour
{
    [Header("Center Hint")]
    [SerializeField] private CanvasGroup hintGroup;
    [SerializeField] private TMP_Text hintText;

    [Header("Bottom Sitting Hint")]
    [SerializeField] private CanvasGroup sittingHintGroup;
    [SerializeField] private TMP_Text sittingHintText;

    private void Awake()
    {
        if (hintGroup != null) hintGroup.alpha = 0f;
        if (sittingHintGroup != null) sittingHintGroup.alpha = 0f;
    }

    public void ShowHint(string text)
    {
        SettingsService service = SettingsService.Instance;
        if (service != null && service.Data != null && service.Data.gameplay != null && !service.Data.gameplay.showInteractionHints)
        {
            HideHint();
            return;
        }

        if (hintText != null) hintText.text = text;
        if (hintGroup != null) hintGroup.alpha = 1f;
    }

    public void HideHint()
    {
        if (hintGroup != null) hintGroup.alpha = 0f;
    }

    public void ShowSittingHint(string text)
    {
        SettingsService service = SettingsService.Instance;
        if (service != null && service.Data != null && service.Data.gameplay != null && !service.Data.gameplay.showInteractionHints)
        {
            HideSittingHint();
            return;
        }

        if (sittingHintText != null) sittingHintText.text = text;
        if (sittingHintGroup != null) sittingHintGroup.alpha = 1f;
    }

    public void HideSittingHint()
    {
        if (sittingHintGroup != null) sittingHintGroup.alpha = 0f;
    }
}
