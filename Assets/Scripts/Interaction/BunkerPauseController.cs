using UnityEngine;
using UnityEngine.InputSystem;

public class BunkerPauseController : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private ComputerUIController computerUI;
    [SerializeField] private MissionMenuController missionMenu;
    [SerializeField] private BunkerStateRestorer restorer;
    [SerializeField] private PlayerInteractionDetector interactionDetector;
    [SerializeField] private ChairInteractable chair;
    [SerializeField] private InteractionUIController uiController;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private GameObject settingsNotice;
    [SerializeField] private SettingsPanel settingsPanel;
    [Tooltip("Кровать бункера: пока идёт сон, пауза не открывается, чтобы не мешать переходу на следующий день.")]
    [SerializeField] private BunkerBedInteractable bed;

    public static bool IsPaused { get; private set; }

    public bool IsOpen => pausePanel != null && pausePanel.activeSelf;

    private bool computerWasOpen;
    private float startTime;

    private void Awake()
    {
        if (bed == null) bed = FindAnyObjectByType<BunkerBedInteractable>(FindObjectsInactive.Include);

        BunkerModalStack.Register(this);
    }

    private void OnDestroy()
    {
        BunkerModalStack.Unregister(this);
    }

    private void OnEnable()
    {
        IsPaused = false;
        startTime = Time.unscaledTime;
        GameStateMachine.StateChanged += OnStateChanged;

        // Клики по кнопкам панели паузы ("Продолжить" / "Настройки" / "В главное меню").
        if (pausePanel != null) UISoundService.Attach(pausePanel);
    }

    private void OnDisable()
    {
        GameStateMachine.StateChanged -= OnStateChanged;

        // Пауза звука не должна «протечь» в следующую сцену или в MainMenu.
        AudioListener.pause = false;

        ReleaseInput();
    }

    private void LateUpdate()
    {
        computerWasOpen = computerUI != null && computerUI.IsOpen;
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (restorer != null && restorer.IsRestoring)
            return;

        // Сон на кровати ведёт собственную последовательность (затемнение, перемотка
        // до 06:00, AdvanceDay). Пауза поверх неё конфликтовала бы с переходом на
        // следующий день, поэтому во время сна Esc игнорируется.
        if (bed != null && bed.IsSleeping)
            return;

        if (GameStateMachine.Current != GameState.Gameplay && GameStateMachine.Current != GameState.Paused)
            return;

        if (!Keyboard.current.escapeKey.wasPressedThisFrame)
            return;

        if (IsOpen)
        {
            if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Hide();
                return;
            }

            Resume();
            return;
        }

        if (missionMenu != null && (missionMenu.IsOpen || Time.unscaledTime - missionMenu.LastClosedTime < 0.2f))
            return;

        if (computerUI != null && computerUI.IsOpen)
            return;

        if (computerWasOpen)
            return;

        if (playerController != null && playerController.isSitting)
            return;

        if (Time.unscaledTime - startTime < 0.25f)
            return;

        OpenPause();
    }

    public void Resume()
    {
        bool wasPaused = IsPaused;

        if (settingsPanel != null) settingsPanel.Hide();

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (settingsNotice != null)
            settingsNotice.SetActive(false);

        IsPaused = false;

        // Звук возвращается вместе с игрой: AudioListener.pause глушит весь мир,
        // а клики UI остаются слышны благодаря ignoreListenerPause в UISoundService.
        AudioListener.pause = false;

        if (wasPaused) UISoundService.PlayPause();

        // Общий координатор: если поверх паузы случайно осталось другое окно,
        // timeScale не разморозится, пока оно не закрыто.
        BunkerModalStack.Apply();

        if (GameStateMachine.CanTransitionTo(GameState.Gameplay))
            GameStateMachine.TransitionTo(GameState.Gameplay);

        ReleaseInput();
    }

    public void OpenSettings()
    {
        if (settingsPanel != null)
        {
            settingsPanel.Show();
            return;
        }

        if (settingsNotice == null)
            return;

        settingsNotice.SetActive(!settingsNotice.activeSelf);
    }

    public void ExitToMainMenu()
    {
        if (settingsPanel != null) settingsPanel.Hide();

        // Выход в меню — точка сохранения прогресса и времени бункера.
        GameSave.SaveAll();

        if (pausePanel != null)
            pausePanel.SetActive(false);

        IsPaused = false;

        AudioListener.pause = false;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (GameStateMachine.CanTransitionTo(GameState.MainMenu))
            GameStateMachine.TransitionTo(GameState.MainMenu);

        SceneLoader.EnsureInstance();
        SceneLoader.Instance.LoadAsync("MainMenu");
    }

    private void OpenPause()
    {
        if (settingsPanel != null) settingsPanel.Hide();

        if (pausePanel != null)
            pausePanel.SetActive(true);

        UISoundService.PlayPause();

        IsPaused = true;

        // Пауза глушит игровой звук. Субтитры и анимация руки переведены на scaled-время,
        // поэтому замирают синхронно; клики по кнопкам паузы идут через
        // UISoundService с ignoreListenerPause = true и остаются слышны.
        AudioListener.pause = true;

        BunkerModalStack.Apply();

        if (GameStateMachine.CanTransitionTo(GameState.Paused))
            GameStateMachine.TransitionTo(GameState.Paused);

        BlockInput();
    }

    private void OnStateChanged(GameState prev, GameState next)
    {
        if (!IsPaused && !IsOpen)
            return;

        if (next == GameState.Loading || next == GameState.MainMenu || next == GameState.MissionSelect || next == GameState.Debrief)
        {
            if (settingsPanel != null) settingsPanel.Hide();

            if (pausePanel != null)
                pausePanel.SetActive(false);

            IsPaused = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
            ReleaseInput();
        }
    }

    private void BlockInput()
    {
        if (interactionDetector != null)
            interactionDetector.enabled = false;

        if (chair != null)
            chair.enabled = false;

        if (uiController != null)
        {
            uiController.HideHint();
            uiController.HideSittingHint();
        }
    }

    private void ReleaseInput()
    {
        if (interactionDetector != null)
            interactionDetector.enabled = true;

        if (chair != null)
            chair.enabled = true;

        if (uiController != null && playerController != null && playerController.isSitting)
            uiController.ShowSittingHint("Встать [Пробел]");
    }
}
