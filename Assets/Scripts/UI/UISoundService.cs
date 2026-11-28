using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Клики интерфейса идут через AudioService (шина UI), поэтому ползунок
// "Интерфейс" реально влияет на громкость, а клики слышны на паузе
// (AudioListener.pause = true) за счёт ignoreListenerPause.
public static class UISoundService
{
    private const float FallbackClickVolume = 0.45f;

    private static readonly List<Button> boundButtons = new List<Button>();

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
        }
    }

    public static void PlayClick()
    {
        AudioService service = AudioService.EnsureInstance();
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
