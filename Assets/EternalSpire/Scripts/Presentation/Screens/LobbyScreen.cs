using System;
using UnityEngine;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    public sealed class LobbyScreen
    {
        internal static readonly Color Background = new Color32(14, 20, 31, 255);
        internal static readonly Color Surface = new Color32(35, 46, 64, 255);
        internal static readonly Color Foreground = new Color32(239, 243, 249, 255);
        internal static readonly Color Muted = new Color32(169, 183, 204, 255);
        internal static readonly Color Accent = new Color32(230, 184, 106, 255);
        private readonly Button continueButton;
        private readonly Text continueLabel;

        public event Action OnStartClicked;
        public event Action OnContinueClicked;

        public LobbyScreen(RectTransform parent)
        {
            var root = UiKit.Panel(parent, "Lobby", Background).rectTransform;
            var title = UiKit.Text(root, "Title", "ETERNAL SPIRE", 62, Foreground, FontStyle.Bold);
            UiKit.Center(title.rectTransform, 117, 620, 82);
            var subtitle = UiKit.Text(root, "Subtitle", "이터널 리턴 팬게임 · 덱빌딩 로그라이크", 20, Muted);
            UiKit.Center(subtitle.rectTransform, 59, 620, 34);

            var rule = UiKit.Panel(root, "TitleRule", Accent);
            UiKit.Center(rule.rectTransform, 24, 48, 2);

            var startButton = UiKit.Button(root, "StartRun", "새 게임 시작 (Start Run)", Accent, Background,
                () => OnStartClicked?.Invoke());
            UiKit.Center((RectTransform)startButton.transform, -29, 300, 48);

            continueButton = UiKit.Button(root, "Continue", "이어하기 (Continue)", Surface, Foreground,
                () => OnContinueClicked?.Invoke());
            UiKit.Center((RectTransform)continueButton.transform, -89, 300, 48);
            continueLabel = continueButton.GetComponentInChildren<Text>();
            SetContinueAvailable(false);

            var quitButton = UiKit.Button(root, "Quit", "종료 (Quit)", Surface, Foreground, Application.Quit);
            UiKit.Center((RectTransform)quitButton.transform, -149, 300, 48);
        }

        public void SetContinueAvailable(bool available)
        {
            continueButton.interactable = available;
            continueLabel.color = available ? Foreground : Muted;
        }
    }
}
