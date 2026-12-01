using System;
using System.Collections.Generic;
using EternalSpire.Map;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;
using Object = UnityEngine.Object;

namespace EternalSpire.Presentation
{
    internal sealed class MysteryEventScreen
    {
        private const float ChoiceWidth = 408;
        private readonly RectTransform root;
        private RectTransform layout;
        private RectTransform story;
        private RectTransform actions;
        private Color accent;

        public bool IsOpen { get; private set; }

        public MysteryEventScreen(RectTransform parent)
        {
            var backdrop = Panel(parent, "MysteryEvent", Background);
            backdrop.raycastTarget = true;
            root = backdrop.rectTransform;
            root.offsetMax = new Vector2(0, -40);
            root.gameObject.SetActive(false);
        }

        public void Show(MysteryEvent ev, RunState run, Action<MysteryChoice> choose, Sprite heroSprite = null, Color? heroAccent = null)
        {
            Open(ev, heroSprite, heroAccent);
            SetStory("EventDescription", ev.Description);

            Button first = null;
            for (int i = 0; i < ev.Choices.Count; i++)
            {
                var choice = ev.Choices[i];
                var button = ChoiceButton(choice.Id, choice.Label, 6 - i * 70, 60, () => choose(choice));
                bool available = choice.CanChoose(run);
                button.interactable = available;
                var label = button.transform.Find("Label").GetComponent<Text>();
                Center(label.rectTransform, -2, 10, ChoiceWidth - 40, 25);
                string hint = ev.Id == StartBlessingCatalog.EventId && choice.Id == StartBlessingCatalog.Training
                    ? "덱에서 무작위 카드 1장 강화 (+)" : choice.EffectHint;
                Label(button.transform, "EffectHint", hint, 14,
                    available ? Color.Lerp(Foreground, accent, 0.45f) : Muted,
                    -2, -13, ChoiceWidth - 40, 23, alignment: TextAnchor.MiddleLeft);
                if (available && !first)
                    first = button;
            }
            if (first)
                first.Select();
        }

        public void Open(MysteryEvent ev, Sprite heroSprite = null, Color? heroAccent = null)
        {
            if (layout)
            {
                layout.gameObject.SetActive(false);
                Object.Destroy(layout.gameObject);
            }
            accent = ColorUtility.TryParseHtmlString(ev?.AccentColor, out var color) ? color : Accent;
            IsOpen = true;
            layout = PanelAt(root, "EventColumns", Color.clear, 0, 0, 876, 410).rectTransform;
            var visual = PanelAt(layout, "EventVisual", accent, -235, 0, 406, 410).rectTransform;
            BuildIllustration(visual, ev?.Id, heroAccent ?? accent, heroSprite);
            story = PanelAt(layout, "EventStory", Color.clear, 224, 0, 428, 410).rectTransform;
            Label(story, "EventTitle", ev?.Title ?? "미스터리", 34, Foreground, 0, 168, 428, 56,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            PanelAt(story, "TitleRule", accent, -186, 133, 56, 2);
            UiMotion.Fade(root, layout, true);
            var input = root.GetComponent<CanvasGroup>();
            input.blocksRaycasts = input.interactable = true;
        }

        public void ShowOutcome(string message, bool startsCombat, Action advance)
        {
            SetStory("EventOutcome", message);
            ChoiceButton(startsCombat ? "StartAmbush" : "LeaveMystery",
                startsCombat ? "전투 시작" : "계속 (지도 열기)", -146, 52, advance).Select();
        }

        public void ShowReplacement(string message, IReadOnlyList<string> names, Action<int> replace, Action discard)
        {
            SetStory("EventOutcome", message);
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                ChoiceButton($"ReplaceSlot_{i}", $"{i + 1}번 슬롯 교체 · {names[i]}", 11 - i * 48, 41,
                    () => replace(index));
            }
            ChoiceButton("CancelReplacement", "두고 가기", 11 - names.Count * 48, 41, discard).Select();
        }

        private void SetStory(string name, string message)
        {
            if (actions)
            {
                actions.gameObject.SetActive(false);
                Object.Destroy(actions.gameObject);
            }
            actions = Panel(story, "EventActions", Color.clear).rectTransform;
            var copy = Label(actions, name, message, 19, Foreground, 0, 86, 428, 72,
                alignment: TextAnchor.UpperLeft);
            copy.lineSpacing = 1.15f;
            copy.resizeTextForBestFit = true;
            copy.resizeTextMinSize = 14;
            copy.resizeTextMaxSize = 19;
        }

        private Button ChoiceButton(string id, string name, float y, float height, Action click)
        {
            var button = ButtonAt(actions, id, name, Surface, Foreground, -10, y, ChoiceWidth, height, click);
            var label = button.transform.Find("Label").GetComponent<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.fontSize = 18;
            Center(label.rectTransform, -2, 0, ChoiceWidth - 40, height);
            PanelAt(button.transform, "ChoiceAccent", accent, -ChoiceWidth / 2 + 2, 0, 3, height - 16);
            Label(button.transform, "Chevron", "›", 22, accent, ChoiceWidth / 2 - 16, 0, 20, 26);
            return button;
        }

        private static void BuildIllustration(RectTransform frame, string eventId, Color color, Sprite heroSprite)
        {
            var ink = new Color32(12, 18, 26, 255);
            var dusk = Color.Lerp(ink, color, 0.3f);
            var glow = Color.Lerp(ink, color, 0.74f);
            var art = PanelAt(frame, "Illustration", dusk, 0, 0, 402, 406).rectTransform;
            art.gameObject.AddComponent<RectMask2D>();
            Disc(art, "Halo", Color.Lerp(dusk, color, 0.24f), 8, 23, 292);
            Disc(art, "Light", glow, 8, 23, 200);
            Shape("DistantRidge", dusk, 125, -110, 280, 144, -29);
            Shape("NearRidge", ink, -125, -132, 345, 122, 22);
            Shape("Ground", ink, 0, -161, 402, 84);

            string location;
            switch (eventId)
            {
                case StartBlessingCatalog.EventId:
                    location = "루미아 섬 · 출발 지점";
                    Disc(art, "HeroShadow", ink, 0, -117, 170).rectTransform.localScale = new Vector3(1, 0.15f, 1);
                    if (heroSprite)
                        ArtworkAt(art, "HeroSprite", heroSprite, 0, 5, 248, 248);
                    else
                        Silhouette(art, 0, -6, 185, 218);
                    break;
                case MysteryEventCatalog.Hospital:
                    location = "루미아 섬 · 응급실";
                    Shape("HospitalWing", ink, -56, -45, 186, 155);
                    Shape("HospitalTower", ink, 67, -27, 91, 191);
                    Shape("CrossHorizontal", color, 67, 28, 41, 11);
                    Shape("CrossVertical", color, 67, 28, 11, 41);
                    for (int i = 0; i < 4; i++)
                        Shape($"Window_{i}", dusk, -117 + i * 34, -20, 17, 43);
                    break;
                case MysteryEventCatalog.ResearchLab:
                    location = "루미아 섬 · 지하 연구 시설";
                    Shape("Terminal", ink, 37, 1, 152, 126);
                    Shape("Screen", dusk, 37, 8, 124, 77);
                    Shape("Signal", color, 34, 9, 63, 3, -14);
                    Shape("ConsoleBase", ink, 37, -80, 50, 75);
                    Shape("Conduit", ink, -94, -45, 23, 147);
                    break;
                case MysteryEventCatalog.WildAnimals:
                    location = "루미아 섬 · 숲길";
                    Silhouette(art, 46, -32, 166, 159, beast: true);
                    Silhouette(art, -69, -51, 120, 123, beast: true);
                    Shape("TreeLeft", ink, -163, 23, 21, 292, 13);
                    Shape("TreeRight", ink, 165, 24, 30, 340, -6);
                    break;
                case MysteryEventCatalog.SupplyCrate:
                    location = "루미아 섬 · 보급품 낙하 지점";
                    Shape("Crate", ink, 8, -52, 193, 116);
                    Shape("Lid", dusk, 8, -1, 193, 18);
                    Shape("LeftStrap", dusk, -61, -52, 14, 116);
                    Shape("RightStrap", dusk, 77, -52, 14, 116);
                    Shape("Latch", color, 8, -20, 28, 17);
                    break;
                case MysteryEventCatalog.Merchant:
                    location = "루미아 섬 · 하이퍼루프 정거장";
                    Silhouette(art, 8, -17, 171, 187);
                    Shape("Hat", ink, 8, 54, 66, 21);
                    Shape("Brim", ink, 8, 43, 99, 7);
                    Shape("Counter", ink, 8, -89, 210, 46);
                    Shape("CounterEdge", dusk, 8, -67, 220, 8);
                    break;
                default:
                    location = "루미아 섬 · 야영지";
                    Shape("LeftLog", ink, -8, -85, 154, 19, 13);
                    Shape("RightLog", ink, 22, -82, 151, 19, -13);
                    Shape("OuterFlame", color, 4, -42, 63, 69, 45);
                    Shape("InnerFlame", Color.Lerp(color, Foreground, 0.64f), 4, -53, 37, 41, 45);
                    Shape("SparkLeft", color, -27, 22, 7, 7, 45);
                    Shape("SparkRight", color, 30, 44, 8, 8, 45);
                    break;
            }

            Label(art, "Location", location, 15, Foreground, -1, -170, 350, 28,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            Shape("LocationRule", color, -149, -144, 54, 1);

            void Shape(string name, Color fill, float x, float y, float width, float height, float rotation = 0)
            {
                PanelAt(art, name, fill, x, y, width, height).rectTransform.localRotation =
                    Quaternion.Euler(0, 0, rotation);
            }
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            var input = root.GetComponent<CanvasGroup>();
            input.blocksRaycasts = input.interactable = false;
            UiMotion.Fade(root, layout, false, () => root.gameObject.SetActive(false));
        }
    }
}
