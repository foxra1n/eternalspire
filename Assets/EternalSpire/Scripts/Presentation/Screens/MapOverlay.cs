using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Map;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;
using Object = UnityEngine.Object;

namespace EternalSpire.Presentation
{
    public sealed class MapOverlay
    {
        private readonly RectTransform shade;
        private readonly CanvasGroup interaction;
        private RectTransform content;

        public bool IsOpen { get; private set; }

        public MapOverlay(RectTransform parent)
        {
            var blocker = Panel(parent, "MapOverlay", new Color32(9, 14, 23, 248));
            blocker.raycastTarget = true;
            shade = blocker.rectTransform;
            interaction = shade.gameObject.AddComponent<CanvasGroup>();
            shade.gameObject.SetActive(false);
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            interaction.blocksRaycasts = false;
            interaction.interactable = false;
            UiMotion.Fade(shade, content, false, () => shade.gameObject.SetActive(false));
        }

        internal void SetInteractive(bool enabled)
        {
            interaction.interactable = IsOpen && enabled;
            interaction.blocksRaycasts = IsOpen && enabled;
        }

        private RectTransform ShowPanel(string name)
        {
            if (content)
            {
                content.gameObject.SetActive(false);
                Object.Destroy(content.gameObject);
            }
            IsOpen = true;
            interaction.blocksRaycasts = interaction.interactable = true;
            content = HudArt.FramePanel(shade, name, 0, -28, 904, 444);
            UiMotion.Fade(shade, content, true);
            return content;
        }

        internal static bool CanUpgrade(CardInstance card) =>
            !card.Upgraded && card.Def is CardDef definition && definition.upgraded != null;

        internal void ShowRestUpgrades(GameDatabase database, RunState run, Action<CardInstance> upgrade,
            Action back, int page = 0)
        {
            var panel = ShowPanel("RestUpgrade");
            const int pageSize = 4;
            var candidates = run.Deck.Where(CanUpgrade).GroupBy(card => card.Def)
                .Select(group => (Card: group.First(), Count: group.Count())).ToArray();
            int pages = Mathf.Max(1, (candidates.Length + pageSize - 1) / pageSize);
            Label(panel, "Title", "휴식 · 강화할 카드 선택", 25, Foreground, -203, 176,
                436, 42, FontStyle.Bold, TextAnchor.MiddleLeft);
            ButtonAt(panel, "BackToRest", "뒤로", Surface, Foreground, 363, 176, 110, 38, back).Select();
            for (int i = 0; i < pageSize && page * pageSize + i < candidates.Length; i++)
            {
                var (card, count) = candidates[page * pageSize + i];
                var improved = ((CardDef)card.Def).upgraded;
                var button = ButtonAt(panel, $"UpgradeCard_{card.Uid}", "", Surface, Foreground,
                    0, 101 - i * 60, 836, 52, () => upgrade(card));
                string copies = count > 1 ? $" ×{count}" : "";
                var title = Label(button.transform, "UpgradeName",
                    $"{database.T(card.Def.NameKey)}{copies} → {database.T(improved.NameKey)}", 17, Accent,
                    -245, 0, 302, 45, FontStyle.Bold, TextAnchor.MiddleLeft);
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 13;
                title.resizeTextMaxSize = 17;
                Label(button.transform, "UpgradeDescription", $"비용 {improved.Cost} · {database.T(improved.DescriptionKey)}",
                    16, Foreground, 143, 0, 468, 45, alignment: TextAnchor.MiddleLeft);
            }
            if (pages > 1)
            {
                Label(panel, "Page", $"{page + 1} / {pages}", 16, Muted, 0, -164, 90, 35);
                ButtonAt(panel, "PreviousUpgradePage", "이전", Surface, Foreground, -111, -164, 100, 35,
                    () => ShowRestUpgrades(database, run, upgrade, back, page - 1)).interactable = page > 0;
                ButtonAt(panel, "NextUpgradePage", "다음", Surface, Foreground, 111, -164, 100, 35,
                    () => ShowRestUpgrades(database, run, upgrade, back, page + 1)).interactable = page + 1 < pages;
            }
        }

        public void Show(ChapterProgress progress, bool canTravel, string message, Action<int> enter,
            Action close, Action<RectTransform> buildRoomActions, string regionName = null)
        {
            ShowPanel("Route");
            PanelAt(content, "Divider", Surface, 157, -10, 2, 395);
            int chapter = progress.Route.Chapter;
            string region = regionName ?? ChapterRegions.ForChapter(chapter).DefaultName;
            Label(content, "Title", $"지도   /   {chapter}챕터 {region}", 25, Foreground, -254, 191,
                344, 42, FontStyle.Bold, TextAnchor.MiddleLeft);
            var closeButton = ButtonAt(content, "CloseMap", "닫기", Surface, Foreground, 382, 191, 100, 36, close);

            var route = progress.Route;
            var positions = new Dictionary<int, Vector2>();
            foreach (var row in route.Nodes.GroupBy(node => node.Stop))
            {
                int lanes = row.Count();
                foreach (var node in row)
                    positions[node.Id] = new Vector2(-118 + (node.Lane - (lanes - 1) / 2f) * 144,
                        Mathf.Lerp(-178, 141, (node.Stop - 1f) / (route.Stops - 1f)));

                Label(content, $"Stop_{row.Key}", row.Key.ToString("00"), 14, Muted, -389,
                    positions[row.First().Id].y, 36, 24);
            }

            var exits = progress.AvailableExits;
            foreach (var node in route.Nodes)
            {
                foreach (int id in node.Exits)
                {
                    Vector2 from = positions[node.Id];
                    Vector2 to = positions[id];
                    Vector2 center = (from + to) / 2;
                    Vector2 delta = to - from;
                    bool reachable = canTravel && node.Id == progress.Current.Id && exits.Contains(id);
                    var line = PanelAt(content, $"Link_{node.Id}_{id}", reachable ? Accent : Color.Lerp(Surface, Muted, 0.22f),
                        center.x, center.y, delta.magnitude, 2);
                    line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                }
            }

            foreach (var node in route.Nodes)
            {
                Vector2 p = positions[node.Id];
                bool current = node.Id == progress.Current.Id;
                bool available = canTravel && exits.Contains(node.Id);
                string name = RoomName(node.Kind);
                if (current)
                {
                    var marker = PanelAt(content, "CurrentNode", Accent, p.x, p.y, 122, 32);
                    Label(marker.transform, $"Node_{node.Id}", $"현재 · {name}", 14, Background,
                        0, 0, 112, 30, FontStyle.Bold);
                }
                else if (available)
                {
                    var button = ButtonAt(content, $"Node_{node.Id}", name, Surface, Accent, p.x, p.y, 120, 30,
                        () => enter(node.Id));
                    button.GetComponentInChildren<Text>().fontSize = 15;
                }
                else
                {
                    var marker = PanelAt(content, $"Node_{node.Id}", Surface, p.x, p.y, 120, 30);
                    Label(marker.transform, "Room", progress.HasVisited(node.Id) ? $"완료 · {name}" : name,
                        14, Muted, 0, 0, 116, 30);
                }
            }

            var side = PanelAt(content, "RoomDetails", Color.clear, 299, -21, 236, 360).rectTransform;
            Label(side, "CurrentRoom", RoomName(progress.CurrentKind), 28, Foreground, 0, 153, 228, 40,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            Label(side, "RouteStatus", message, 16, Muted, 0, 100, 228, 58,
                alignment: TextAnchor.MiddleLeft);
            buildRoomActions?.Invoke(side);
            closeButton.Select();
        }

        internal static string RoomName(RoomKind kind) => kind switch
        {
            RoomKind.Start => "출발",
            RoomKind.Combat => "전투",
            RoomKind.Elite => "정예",
            RoomKind.Rest => "휴식",
            RoomKind.Shop => "상점",
            RoomKind.Event => "?",
            RoomKind.Boss => "보스",
            _ => kind.ToString()
        };
    }
}
