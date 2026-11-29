using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Клики интерфейса идут через AudioService (шина UI), поэтому ползунок
// "Интерфейс" реально влияет на громкость, а клики слышны на паузе
// (AudioListener.pause = true) за счёт ignoreListenerPause.
public static class UISoundService
{
    private const float FallbackClickVolume = 0.45f;
    private const float HoverCooldown = 0.06f;

    private static readonly List<Button> boundButtons = new List<Button>();

    private static float nextHoverTime;

    // Идемпотентно подписывает все Button в иерархии root на клик.
    // Безопасно вызывать повторно (например, после пересборки строк настроек).
    public static void Attach(GameObject root)
    {
        if (root == null) return;

        PruneDestroyed();

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;
            if (boundButtons.Contains(button)) continue;

            boundButtons.Add(button);
            button.onClick.AddListener(PlayClick);

            // Наведение и «недоступно»: отдельные лёгкие компоненты, чтобы не
            // трогать сами кнопки и не плодить подписки при повторном Attach.
            if (button.GetComponent<UISoundHoverTrigger>() == null)
                button.gameObject.AddComponent<UISoundHoverTrigger>();

            if (button.GetComponent<UISoundClickGuard>() == null)
                button.gameObject.AddComponent<UISoundClickGuard>();
        }
    }

    public static void PlayClick()
    {
        AudioService service = AudioService.Instance;
        if (service == null) return;

        SoundLibrary library = SoundLibrary.LoadDefault();
        AudioCue cue = library != null ? library.UiClick : null;

        if (cue != null && cue.HasClips)
        {
            service.Play2D(cue);
            return;
        }

        // Заглушка, пока нет сэмпла: процедурный клик, но уже через сервис и шину UI.
        service.Play2D(ProceduralClips.Click(), AudioChannel.UI, FallbackClickVolume, 1f, ignoreListenerPause: true);
    }

    /// <summary>Наведение на кнопку (общий кулдаун — не спамит при быстром движении мыши).</summary>
    public static void PlayHover()
    {
        if (Time.unscaledTime < nextHoverTime) return;
        nextHoverTime = Time.unscaledTime + HoverCooldown;

        SoundLibrary library = SoundLibrary.LoadDefault();
        PlayCue(library != null ? library.UiHover : null, 0.5f);
    }

    /// <summary>Клик по недоступной кнопке.</summary>
    public static void PlayDenied()
    {
        SoundLibrary library = SoundLibrary.LoadDefault();
        PlayCue(library != null ? library.UiDenied : null, 0.6f);
    }

    public static void PlayPanelOpen()
    {
        SoundLibrary library = SoundLibrary.LoadDefault();
        PlayCue(library != null ? library.UiPanelOpen : null, 0.6f);
    }

    public static void PlayPanelClose()
    {
        SoundLibrary library = SoundLibrary.LoadDefault();
        PlayCue(library != null ? library.UiPanelClose : null, 0.5f);
    }

    public static void PlayPause()
    {
        SoundLibrary library = SoundLibrary.LoadDefault();
        PlayCue(library != null ? library.UiPause : null, 0.6f);
    }

    // Пустой/непривязанный cue — норма (сэмпл ещё не закинули): молча выходим.
    private static void PlayCue(AudioCue cue, float volumeScale)
    {
        if (cue == null || !cue.HasClips) return;

        AudioService service = AudioService.Instance;
        if (service == null) return;

        service.Play2D(cue, volumeScale);
    }

    // Кнопки, пересозданные вместе со сценой/строками настроек, ссылаются на
    // уничтоженные объекты — вычищаем их, чтобы список не рос бесконечно.
    private static void PruneDestroyed()
    {
        for (int i = boundButtons.Count - 1; i >= 0; i--)
        {
            if (boundButtons[i] == null) boundButtons.RemoveAt(i);
        }
    }
}
