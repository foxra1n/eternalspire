using System;
using System.Collections.Generic;
using UnityEngine;

namespace EternalSpire.Presentation
{
    internal sealed class UiMotion : MonoBehaviour
    {
        private static readonly HashSet<UiMotion> Playing = new HashSet<UiMotion>();
        private CanvasGroup group;
        private RectTransform panel;
        private Vector2 home;
        private float from, to, elapsed, duration;
        private bool move;
        private Vector3 startScale;
        private Vector2 startPosition;
        private Action finished;

        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        public static bool IsPlayingWithin(Transform root)
        {
            foreach (var motion in Playing)
                if (motion.transform.IsChildOf(root))
                    return true;
            return false;
        }

        public static void Fade(RectTransform root, RectTransform panel, bool show, Action finished = null,
            float duration = 0.16f)
        {
            var group = root.GetComponent<CanvasGroup>();
            if (!group)
                group = root.gameObject.AddComponent<CanvasGroup>();
            var motion = root.GetComponent<UiMotion>();
            if (!motion)
                motion = root.gameObject.AddComponent<UiMotion>();

            bool inactive = !root.gameObject.activeSelf;
            if (show && inactive)
                group.alpha = 0;
            root.gameObject.SetActive(true);
            motion.Begin(group, panel, show, finished, duration);
        }

        private void Begin(CanvasGroup group, RectTransform panel, bool show, Action finished, float duration)
        {
            bool wasPlaying = Playing.Contains(this);
            if (!wasPlaying || this.panel != panel)
                home = panel ? panel.anchoredPosition : Vector2.zero;
            this.group = group;
            this.panel = panel;
            this.finished = finished;
            this.duration = duration;
            from = group.alpha;
            to = show ? 1 : 0;
            elapsed = 0;
            move = panel;
            startScale = move && wasPlaying ? panel.localScale : Vector3.one * (show ? 0.97f : 1f);
            startPosition = move && wasPlaying ? panel.anchoredPosition : home + Vector2.down * (show ? 9 : 0);
            Playing.Add(this);
            enabled = true;
            Apply(0);
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            Apply(EaseOut(progress));
            if (progress < 1f)
                return;

            var done = finished;
            finished = null;
            enabled = false;
            done?.Invoke();
        }

        private void Apply(float t)
        {
            group.alpha = Mathf.Lerp(from, to, t);
            if (move && panel)
            {
                panel.localScale = Vector3.Lerp(startScale, Vector3.one * (to > 0 ? 1 : 0.985f), t);
                panel.anchoredPosition = Vector2.Lerp(startPosition, home + Vector2.down * (to > 0 ? 0 : 5), t);
            }
        }

        private void OnDisable()
        {
            Playing.Remove(this);
            finished = null;
            if (panel)
            {
                panel.anchoredPosition = home;
                panel.localScale = Vector3.one;
            }
        }
    }
}
