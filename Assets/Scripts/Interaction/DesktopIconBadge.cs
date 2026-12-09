using UnityEngine;

// Красный кружок «непрочитано» на иконке рабочего стола ComputerOS.
//
// Компонент переиспользуемый: вся логика источника уведомления вынесена в
// подписки, а наружу торчит только SetUnread(bool). Сейчас висит на
// ComputerOS/Btn_Missions и загорается, когда:
//   * командир по рации закончил брифинг (BunkerWalkieTalkieEvent.OnCommanderBriefingFinished);
//   * наступил новый день (BunkerStoryProgress.OnDayPassed);
// и гаснет, когда игрок открыл раздел «Миссии» (MissionMenuController.Opened).
//
// События могут произойти, пока рабочий стол закрыт (ComputerOS выключен и
// компонент не активен), поэтому при активации состояние сверяется с
// BunkerStoryProgress: непрочитанный брифинг и новый день не теряются.
public class DesktopIconBadge : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private CanvasGroup group;
    [Tooltip("Контейнер самого кружка (для «дыхания» масштабом).")]
    [SerializeField] private RectTransform badge;

    [Header("Источники уведомлений")]
    [SerializeField] private BunkerStoryProgress storyProgress;
    [SerializeField] private BunkerWalkieTalkieEvent briefing;
    [SerializeField] private MissionMenuController missionMenu;

    [Header("Подача")]
    [Tooltip("Лёгкая пульсация масштаба в строгом стиле ОС.")]
    [SerializeField] private bool breathe = true;
    [Tooltip("Частота пульсации, Гц.")]
    [SerializeField] private float breatheFrequency = 0.55f;
    [Tooltip("Амплитуда пульсации: 0.08 = ±4 % к масштабу 1.")]
    [SerializeField] private float breatheScale = 0.08f;

    // День, на который игрок уже посмотрел «Миссии»; всё, что больше, — новое.
    // Хранится в сессионной статике BunkerStoryProgress: сцена бункера
    // перезагружается при возврате из миссии, и поля инстанса обнулялись бы,
    // заставляя бейдж гореть повторно.

    public bool IsUnread { get; private set; }

    private void Awake()
    {
        ResolveReferences();
        SetUnread(false);
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
        SyncFromState();
    }

    private void OnDisable()
    {
        Unsubscribe();

        if (badge != null) badge.localScale = Vector3.one;
    }

    private void Update()
    {
        if (!IsUnread || !breathe || badge == null) return;

        // Unscaled-время: пульсация не зависит от паузы и открытых окон.
        float wave = Mathf.Sin(Time.unscaledTime * breatheFrequency * Mathf.PI * 2f);
        float scale = 1f + wave * Mathf.Max(0f, breatheScale) * 0.5f;

        badge.localScale = new Vector3(scale, scale, 1f);
    }

    // Публичный API: тот же компонент можно вешать на любые другие иконки.
    public void SetUnread(bool unread)
    {
        IsUnread = unread;

        if (group != null)
        {
            group.alpha = unread ? 1f : 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        if (badge != null) badge.localScale = Vector3.one;
    }

    // ------------------------------------------------------------ состояние

    private void SyncFromState()
    {
        bool unread = BunkerStoryProgress.SessionDay > BunkerStoryProgress.AcknowledgedDay;

        if (briefing != null && briefing.IsBriefingFinished && !BunkerStoryProgress.IsBriefingAcknowledged)
            unread = true;

        // Второй звонок командира (после «Тренировки»): бейдж держится, пока
        // игрок не откроет «Миссии», в том числе после перезапуска игры.
        if (briefing != null && briefing.IsCombatBriefingFinished && !BunkerStoryProgress.IsCombatAcknowledged)
            unread = true;

        SetUnread(unread);
    }

    private void HandleBriefingFinished()
    {
        // Звонок отработан: пока раздел не открыт, кружок горит. Второй звонок
        // командира подсвечивает бейдж отдельным флагом.
        if (briefing != null && briefing.IsCombatBriefingFinished)
            BunkerStoryProgress.MarkCombatUnacknowledged();
        else
            BunkerStoryProgress.MarkBriefingUnacknowledged();

        SetUnread(true);
    }

    private void HandleDayPassed(int day)
    {
        if (day <= BunkerStoryProgress.AcknowledgedDay) return;

        SetUnread(true);
    }

    private void HandleMissionsOpened()
    {
        BunkerStoryProgress.AcknowledgeMissionsOpened();
        SetUnread(false);
    }

    // ------------------------------------------------------------ ссылки и подписки

    private void ResolveReferences()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (badge == null) badge = transform as RectTransform;

        if (storyProgress == null)
            storyProgress = FindAnyObjectByType<BunkerStoryProgress>(FindObjectsInactive.Include);

        if (briefing == null)
            briefing = FindAnyObjectByType<BunkerWalkieTalkieEvent>(FindObjectsInactive.Include);

        if (missionMenu == null)
            missionMenu = FindAnyObjectByType<MissionMenuController>(FindObjectsInactive.Include);
    }

    private void Subscribe()
    {
        if (briefing != null) briefing.OnCommanderBriefingFinished += HandleBriefingFinished;
        if (storyProgress != null) storyProgress.OnDayPassed += HandleDayPassed;
        if (missionMenu != null) missionMenu.Opened += HandleMissionsOpened;
    }

    private void Unsubscribe()
    {
        if (briefing != null) briefing.OnCommanderBriefingFinished -= HandleBriefingFinished;
        if (storyProgress != null) storyProgress.OnDayPassed -= HandleDayPassed;
        if (missionMenu != null) missionMenu.Opened -= HandleMissionsOpened;
    }
}
