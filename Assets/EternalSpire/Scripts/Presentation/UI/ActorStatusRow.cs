using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Combat;
using UnityEngine;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class ActorStatusRow
    {
        private readonly RectTransform root;
        private readonly Func<string, string> localize;
        private RectTransform badges;
        private (string id, int stacks, int duration)[] shown = Array.Empty<(string, int, int)>();

        public ActorStatusRow(Transform parent, float y, Func<string, string> localize)
        {
            root = PanelAt(parent, "StatusRow", Color.clear, 0, y, 174, 21).rectTransform;
            this.localize = localize;
        }

        public void Show(Combatant actor)
        {
            var next = actor != null && !actor.IsDead
                ? actor.Statuses.Where(status => status.IsActive)
                    .OrderByDescending(status => status.Id == StatusIds.Stun || status.Id == StatusIds.Bleed)
                    .Select(status => (status.Id, status.Stacks, status.Duration)).ToArray()
                : Array.Empty<(string id, int stacks, int duration)>();
            if (shown.SequenceEqual(next))
                return;
            shown = next;
            if (badges)
            {
                badges.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(badges.gameObject);
            }
            badges = Panel(root, "Badges", Color.clear).rectTransform;
            float step = Mathf.Min(27f, 173f / Mathf.Max(1, next.Length));
            for (int i = 0; i < next.Length; i++)
            {
                var (id, stacks, duration) = next[i];
                (string icon, Color color, string description) = Details(id);
                float x = (i - (next.Length - 1) / 2f) * step;
                var badge = PanelAt(badges, $"Status_{id}", new Color32(16, 25, 37, 255), x, 0, step - 2, 20);
                badge.raycastTarget = true;
                Label(badge.transform, "Icon", icon, 11, color, -4, 0, 13, 16, FontStyle.Bold);
                Label(badge.transform, "Stacks", stacks.ToString(), 10, Foreground, 5, 0, 15, 16, FontStyle.Bold);
                float center = root.parent.name == "Player" ? -x : -45 - x;
                var tooltip = PanelAt(badge.transform, "StatusTooltip", new Color32(15, 24, 38, 255),
                    center, 33, 208, 42);
                string turns = duration > 0 ? $" · {duration}턴" : "";
                Label(tooltip.transform, "StatusTitle", $"{localize(id)} {stacks}{turns}", 12, color,
                    0, 9, 198, 18, FontStyle.Bold);
                Label(tooltip.transform, "StatusDescription", description, 11, Foreground, 0, -8, 198, 22);
                badge.gameObject.AddComponent<HoverTooltip>().Initialize(tooltip.gameObject);
            }
        }

        private static (string, Color, string) Details(string id) => id switch
        {
            StatusIds.Vulnerable => ("◇", new Color32(250, 160, 112, 255), "받는 공격 피해가 증가합니다."),
            StatusIds.Weak => ("↓", new Color32(161, 201, 255, 255), "주는 공격 피해가 감소합니다."),
            StatusIds.Bleed => ("●", new Color32(255, 127, 146, 255), "턴 시작 시 수치만큼 HP를 잃고 1 감소합니다."),
            StatusIds.Stun => ("!", new Color32(255, 218, 128, 255), "카드를 사용할 수 없습니다."),
            StatusIds.Strength or StatusIds.StrengthThisTurn =>
                ("↑", new Color32(250, 161, 120, 255), "공격 피해가 수치만큼 증가합니다."),
            StatusIds.Dexterity => ("◆", new Color32(132, 225, 189, 255), "얻는 방어도가 수치만큼 증가합니다."),
            _ => ("·", new Color32(199, 213, 232, 255), "")
        };
    }
}
