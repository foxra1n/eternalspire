using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal enum CardZone { Deck, Draw, Discard, Exhaust }

    internal sealed class CardViewer
    {
        private readonly RoundModal modal;
        private readonly GameDatabase database;
        private readonly Action onClose;
        private CardInstance[] cards;
        private CardZone zone;
        private int sort;

        public bool IsOpen => modal.IsOpen;

        public CardViewer(RectTransform parent, GameDatabase database, Action onClose)
        {
            modal = new RoundModal(parent, "CardViewer", 838, 440);
            this.database = database;
            this.onClose = onClose;
        }

        public void Show(CardZone zone, IReadOnlyList<CardInstance> source)
        {
            this.zone = zone;
            cards = source.ToArray();
            Build();
        }

        public void Close(Action closed) => modal.Close(closed);

        private void Build()
        {
            string title = zone switch
            {
                CardZone.Draw => "뽑을 덱",
                CardZone.Discard => "버린 덱",
                CardZone.Exhaust => "소멸",
                _ => "현재 덱"
            };
            var panel = modal.Show($"{title}  ·  {cards.Length}장", TextAnchor.MiddleLeft);
            var close = ButtonAt(panel, "CloseCardViewer", "닫기", Accent, Background, 342, 187, 92, 34, onClose);
            close.Select();
            if (zone == CardZone.Deck)
            {
                string[] labels = { "획득순", "이름", "비용", "희귀도" };
                for (int i = 0; i < labels.Length; i++)
                {
                    int selected = i;
                    ButtonAt(panel, $"Sort_{i}", labels[i], sort == i ? Accent : Surface,
                        sort == i ? Background : Foreground, -341 + i * 90, 128, 80, 29, () =>
                        {
                            sort = selected;
                            Build();
                        }).GetComponentInChildren<Text>().fontSize = 14;
                }
            }
            else if (zone == CardZone.Draw)
                Label(panel, "HiddenOrder", "덱 구성만 표시됩니다", 14, Muted, -250, 128, 290, 24,
                    alignment: TextAnchor.MiddleLeft);

            IEnumerable<CardInstance> ordered = zone == CardZone.Draw
                ? cards.OrderBy(card => card.Def.Id, StringComparer.Ordinal).ThenBy(card => card.Upgraded)
                    .ThenBy(card => card.Uid)
                : cards;
            if (zone == CardZone.Deck)
                ordered = sort switch
                {
                    1 => cards.OrderBy(card => GearOverlay.CardName(database, card), StringComparer.CurrentCulture),
                    2 => cards.OrderBy(card => card.Cost).ThenBy(card => card.Uid),
                    3 => cards.OrderBy(card => card.Def.Rarity).ThenBy(card => card.Uid),
                    _ => cards
                };
            BuildGrid(panel, "ViewerGrid", database, ordered.ToArray(), -40, 308);
        }

        internal static void BuildGrid(RectTransform panel, string name, GameDatabase database,
            IReadOnlyList<CardInstance> cards, float y, float height)
        {
            if (cards.Count == 0)
            {
                Label(panel, "EmptyZone", "카드가 없습니다.", 20, Muted, 0, y, 300, 38);
                return;
            }

            const int columns = 5;
            const int rowHeight = 199;
            int rows = (cards.Count + columns - 1) / columns;
            var list = ScrollList(panel, name, 0, y, 774, height, rows * rowHeight);
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var definition = card.Def as CardDef ?? database.FindCard(card.Def.Id);
                var visual = CardWidget(list, $"ViewCard_{card.Uid}", card.Def, definition ? definition.art : null,
                    GearOverlay.CardName(database, card), definition ? database.T(definition.descriptionKey) : "",
                    card.Cost, 140, 184, upgraded: card.Upgraded);
                visual.anchorMin = visual.anchorMax = new Vector2(0.5f, 1f);
                int row = i / columns;
                int rowCount = Mathf.Min(columns, cards.Count - row * columns);
                visual.anchoredPosition = new Vector2((i % columns - (rowCount - 1) * 0.5f) * 149,
                    -(row + 0.5f) * rowHeight);
            }
        }
    }
}
