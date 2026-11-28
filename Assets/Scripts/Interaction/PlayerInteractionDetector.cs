using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteractionDetector : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactionRange = 3f;
    [SerializeField] private LayerMask interactableLayer;
    [SerializeField] private InteractionUIController uiController;

    // Наведён ли игрок на доступный для взаимодействия объект (рация, стул, терминал).
    // Читается центральной точкой-прицелом (CenterReticleController), чтобы не делать
    // второй рейкаст из камеры и не расходиться с подсказкой [E].
    public bool HasInteractable { get; private set; }

    private void OnDisable()
    {
        // Пауза выключает детектор (BunkerPauseController.BlockInput): без сброса
        // прицел остался бы «наведённым» после возврата в игру.
        HasInteractable = false;
    }

    private void Update()
    {
        if (playerCamera == null) return;

        // Пока открыто любое модальное окно бункера (рабочий стол, панель миссий,
        // пауза, настройки), подсказка не нужна: раньше она оставалась включённой
        // поверх терминала, а рейкаст продолжал выполняться при Time.timeScale = 0.
        if (BunkerModalStack.AnyOpen)
        {
            HasInteractable = false;
            if (uiController != null) uiController.HideHint();
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactionRange, interactableLayer, QueryTriggerInteraction.Ignore))
        {
            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();

            if (interactable != null && interactable.CanInteract(gameObject))
            {
                HasInteractable = true;

                if (uiController != null)
                    uiController.ShowHint(interactable.GetInteractionPrompt());

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    interactable.Interact(gameObject);
                }

                HandleSecondaryAction(interactable);
                return;
            }
        }

        HasInteractable = false;

        if (uiController != null)
            uiController.HideHint();
    }

    // R и колесо мыши — дополнительное действие при взгляде на объект (радио).
    // Работает только если объект в фокусе и сам подтверждает готовность через
    // ISecondaryInteractable, поэтому остальные интеракторы не затронуты.
    private void HandleSecondaryAction(IInteractable interactable)
    {
        if (!(interactable is ISecondaryInteractable secondary)) return;
        if (!secondary.CanInteractSecondary(gameObject)) return;

        float direction = 0f;
        bool triggered = false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            triggered = true;

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;

            if (scroll > 0.01f)
            {
                direction = 1f;
                triggered = true;
            }
            else if (scroll < -0.01f)
            {
                direction = -1f;
                triggered = true;
            }
        }

        if (triggered) secondary.OnSecondaryInteract(gameObject, direction);
    }
}