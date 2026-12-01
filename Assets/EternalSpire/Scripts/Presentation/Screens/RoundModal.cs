using UnityEngine;
using Object = UnityEngine.Object;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class RoundModal
    {
        private readonly RectTransform shade;
        private readonly float width;
        private readonly float height;
        private RectTransform panel;
        private readonly ModalInputLayer focus;

        public bool IsOpen { get; private set; }

        public RoundModal(RectTransform parent, string name, float width, float height)
        {
            var blocker = Panel(parent, name, new Color32(9, 14, 23, 236));
            blocker.raycastTarget = true;
            shade = blocker.rectTransform;
            focus = shade.gameObject.AddComponent<ModalInputLayer>();
            this.width = width;
            this.height = height;
            shade.gameObject.SetActive(false);
        }

        public RectTransform Show(string title, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Object.Destroy(panel.gameObject);
            }
            shade.SetAsLastSibling();
            IsOpen = true;
            panel = HudArt.FramePanel(shade, "Dialog", 0, -15, width, height);
            Label(panel, "Title", title, 26, Foreground, 0, height / 2 - 33, width - 54, 42, FontStyle.Bold, alignment);
            UiMotion.Fade(shade, panel, true);
            focus.SetOpen(true);
            return panel;
        }

        public void Close(System.Action closed = null)
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            focus.SetOpen(false);
            UiMotion.Fade(shade, panel, false, () =>
            {
                shade.gameObject.SetActive(false);
                closed?.Invoke();
            });
        }
    }

    // Modal siblings share a parent. The highest open one owns navigation and pointer input.
    internal sealed class ModalInputLayer : MonoBehaviour
    {
        private bool open;

        public void SetOpen(bool value)
        {
            open = value;
            bool topFound = false;
            var parent = transform.parent;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var layer = parent.GetChild(i).GetComponent<ModalInputLayer>();
                if (!layer || !layer.TryGetComponent<CanvasGroup>(out var group))
                    continue;

                bool foreground = layer.open && !topFound;
                group.interactable = group.blocksRaycasts = foreground;
                topFound |= foreground;
            }
        }
    }
}
