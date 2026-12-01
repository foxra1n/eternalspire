using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    // The combat model resolves one transaction. This replays its feedback in the same enemy order.
    internal sealed class TurnPlayback
    {
        private const float BannerDuration = 0.25f;
        private const float BeatDuration = 0.18f;
        private readonly RectTransform banner;
        private readonly CanvasGroup alpha;
        private readonly Text caption;
        private Queue<Action> beats;
        private Action refresh;
        private Action done;
        private float time;
        private bool ending, showPlayerBanner;

        public bool IsPlaying => beats != null;

        public TurnPlayback(RectTransform parent)
        {
            banner = PanelAt(parent, "TurnBanner", new Color32(19, 28, 42, 245), 0, 47, 288, 48).rectTransform;
            PanelAt(banner, "BannerRule", Accent, 0, -22, 288, 2);
            caption = Text(banner, "Notice", "", 23, Foreground, FontStyle.Bold);
            alpha = banner.gameObject.AddComponent<CanvasGroup>();
            alpha.interactable = alpha.blocksRaycasts = false;
            banner.gameObject.SetActive(false);
        }

        public void Play(Queue<Action> actions, Action refresh, Action done, bool showPlayerBanner)
        {
            beats = actions;
            this.refresh = refresh;
            this.done = done;
            ending = false;
            this.showPlayerBanner = showPlayerBanner;
            Banner("적 턴", new Color32(255, 178, 157, 255));
        }

        public bool Tick(float deltaTime)
        {
            if (!IsPlaying)
                return false;

            time -= deltaTime;
            if (banner.gameObject.activeSelf)
            {
                float t = Mathf.Clamp01(1 - time / BannerDuration);
                alpha.alpha = Mathf.Min(UiMotion.EaseOut(t * 4f), (1f - t) * 5f);
                banner.anchoredPosition = new Vector2(Mathf.Lerp(25, 0, UiMotion.EaseOut(t * 2)), 47);
            }
            if (time > 0)
                return true;

            banner.gameObject.SetActive(false);
            if (beats.Count > 0)
            {
                beats.Dequeue().Invoke();
                time = BeatDuration;
            }
            else if (!ending)
            {
                ending = true;
                refresh();
                if (showPlayerBanner)
                    Banner("내 턴", Foreground);
            }
            else
            {
                beats = null;
                var finished = done;
                refresh = done = null;
                finished();
            }
            return true;
        }

        private void Banner(string message, Color ink)
        {
            caption.text = message;
            caption.color = ink;
            alpha.alpha = 0;
            time = BannerDuration;
            banner.SetAsLastSibling();
            banner.gameObject.SetActive(true);
        }
    }
}
