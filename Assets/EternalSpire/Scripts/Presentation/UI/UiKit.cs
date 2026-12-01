using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Effects;
using UnityEngine;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    public static class UiKit
    {
        private static Font uiFont, titleFont;
        private static Sprite discSprite, countdownFill;
        private static readonly Dictionary<(Color32, bool), Sprite> costOrbs =
            new Dictionary<(Color32, bool), Sprite>();
        private static Sprite squareArtBezel;
        private static readonly Color CardWhite = new Color32(245, 248, 252, 255);
        private static readonly Color WellInk = new Color32(13, 18, 27, 255);
        private const string GoldTag = "#FFD86B";
        private const string CyanTag = "#7CE6FF";
        private static readonly Dictionary<string, string> KeywordHelp = new Dictionary<string, string>
        {
            ["방어도"] = "다음 내 턴 시작 전까지 받는 피해를 흡수합니다.",
            ["취약"] = $"받는 공격 피해가 {(StatusRules.VulnerableMultiplier - 1) * 100:0}% 증가합니다.",
            ["약화"] = $"주는 공격 피해가 {(1 - StatusRules.WeakMultiplier) * 100:0}% 감소합니다.",
            ["힘"] = "공격 카드의 피해가 수치만큼 증가합니다.",
            ["버리기"] = "선택한 손패 카드를 버린 덱으로 보냅니다.",
            ["소멸"] = "사용하거나 시간이 만료되면 이번 전투에서 제거됩니다.",
            ["비약"] = "0코스트 소멸 광역 공격 카드. 3초 동안 피해가 감소하며 0초가 되면 사라집니다.",
            ["단검 분사"] = "0코스트 소멸 공격 카드. 피해를 주고 비약 1장을 생성합니다.",
            ["부당이득"] = "쇼이치 고유 패시브. 5칸을 채우면 초기화되며 무료 비약 1장을 생성합니다.",
            ["취기"] = "리다이린 고유 자원. 일부 카드의 효과를 강화합니다.",
            ["출혈"] = "턴 시작 시 스택만큼 피해를 입고 수치가 감소합니다.",
            ["화상"] = "화상에 걸린 대상은 지속 피해를 받습니다.",
            ["속박"] = "대상에게 약화를 부여해 공격 피해를 줄입니다.",
            ["모든 적"] = "살아 있는 모든 적에게 효과를 적용합니다.",
            ["재사용 대기"] = "이 기술을 다시 사용하려면 표시된 턴 수를 기다려야 합니다.",
            ["피해 감소"] = "표시된 피해가 남은 시간에 따라 줄어듭니다.",
            ["토큰"] = "전투 중에 생성되는 임시 카드입니다.",
            ["단일 대상"] = "선택한 적 한 명에게 효과를 적용합니다."
        };
        private static readonly Regex CardTerms = new Regex(
            @"(?<cyan>방어도(?:를)?\s*\d+|방어도|피해 감소|단일 대상|재사용 대기|약화)|취약|힘|버립니다|버리기|소멸|토큰|모든 적|비약(?:\s*\d+장|\s*생성)?|단검 분사\+?|부당이득|취기|출혈|화상|속박",
            RegexOptions.CultureInvariant);

        private static Texture2D cardSurface;
        private static Sprite rarityBand;

        public static Image Panel(Transform parent, string name, Color color)
        {
            var panel = Create<Image>(parent, name);
            panel.color = color;
            panel.raycastTarget = false;
            Stretch(panel.rectTransform);
            return panel;
        }

        public static Text Text(Transform parent, string name, string value, int size, Color color,
            FontStyle style = FontStyle.Normal, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Create<Text>(parent, name);
            label.font = GetFont();
            label.text = value;
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = alignment;
            label.color = color;
            label.supportRichText = false;
            label.raycastTarget = false;
            Stretch(label.rectTransform);
            return label;
        }

        public static Button Button(Transform parent, string name, string label, Color background,
            Color foreground, Action onClick)
        {
            var image = Panel(parent, name, Color.white);
            image.raycastTarget = true;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = background;
            colors.highlightedColor = Color.Lerp(background, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(background, Color.black, 0.22f);
            colors.selectedColor = Color.Lerp(background, Color.white, 0.26f);
            colors.disabledColor = Color.Lerp(background, new Color32(20, 25, 34, 255), 0.65f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            image.CrossFadeColor(background, 0, true, true);
            button.onClick.AddListener(() => onClick?.Invoke());

            Text(image.transform, "Label", label, 19, foreground, FontStyle.Bold);
            if (parent.GetComponentInParent<TacticalCardFrame>())
                HudArt.FrameButton(button, background,
                    Color.Lerp(HudArt.Bronze, background, 0.20f));
            return button;
        }

        internal static Image PanelAt(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            var image = Panel(parent, name, color);
            Center(image.rectTransform, x, y, width, height);
            return image;
        }

        internal static Image ArtworkAt(Transform parent, string name, Sprite sprite, float x, float y,
            float width, float height)
        {
            var image = PanelAt(parent, name, Color.white, x, y, width, height);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
            return image;
        }

        internal static void AddButtonIcon(Button button, Sprite sprite)
        {
            if (!sprite)
                return;

            var rect = (RectTransform)button.transform;
            ArtworkAt(rect, "Icon", sprite, 22 - rect.rect.width / 2, 0, 30, 30);
            var label = button.GetComponentInChildren<Text>().rectTransform;
            label.offsetMin = new Vector2(44, 0);
            label.offsetMax = new Vector2(-8, 0);
        }

        internal static Text Label(Transform parent, string name, string value, int size, Color color,
            float x, float y, float width, float height, FontStyle style = FontStyle.Normal,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Text(parent, name, value, size, color, style, alignment);
            Center(label.rectTransform, x, y, width, height);
            return label;
        }

        internal static Button ButtonAt(Transform parent, string name, string label, Color background,
            Color foreground, float x, float y, float width, float height, Action action)
        {
            var button = Button(parent, name, label, background, foreground, action);
            Center((RectTransform)button.transform, x, y, width, height);
            return button;
        }

        internal static Button TacticalCardButton(Transform parent, string name, ICardData data, Sprite artwork,
            string title, string description, float x, float y, float width, float height, Action onClick)
        {
            var hit = PanelAt(parent, name, Color.clear, x, y, width, height);
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;
            var button = hit.gameObject.AddComponent<Button>();
            var frame = CardWidget(hit.transform, "Face", data, artwork, title, description, data.Cost, width, height);
            button.targetGraphic = frame.GetComponent<TacticalCardFrame>();
            var tints = button.colors;
            tints.normalColor = Color.white;
            tints.selectedColor = new Color32(255, 239, 204, 255);
            tints.highlightedColor = Color.white;
            tints.disabledColor = new Color32(160, 160, 160, 255);
            button.colors = tints;
            button.onClick.AddListener(() => onClick?.Invoke());
            return button;
        }

        internal static RectTransform ScrollList(Transform parent, string name, float x, float y,
            float width, float height, float contentHeight)
        {
            var area = PanelAt(parent, name, Color.clear, x, y, width, height).rectTransform;
            var viewport = Panel(area, "Viewport", Color.clear);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            if (contentHeight > height)
                viewport.rectTransform.offsetMax = new Vector2(-14, 0);
            var list = Panel(viewport.transform, "Content", Color.clear).rectTransform;
            list.anchorMin = Vector2.up;
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1);
            list.anchoredPosition = Vector2.zero;
            list.sizeDelta = new Vector2(0, Mathf.Max(height, contentHeight));

            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24;

            if (contentHeight > height)
            {
                var track = PanelAt(area, "ScrollTrack", new Color32(31, 41, 59, 255), width / 2 - 5, 0, 10, height);
                track.raycastTarget = true;
                var handle = Panel(track.transform, "ScrollHandle", new Color32(119, 130, 149, 255));
                handle.raycastTarget = true;
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.handleRect = handle.rectTransform;
                bar.targetGraphic = handle;
                bar.direction = Scrollbar.Direction.BottomToTop;
                scroll.verticalScrollbar = bar;
            }
            return list;
        }

        internal static void PlaceListRow(RectTransform row, int index, float height)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
            row.anchoredPosition = new Vector2(0, -(index + 0.5f) * height);
        }

        internal static Image Disc(Transform parent, string name, Color color, float x, float y, float diameter)
        {
            if (!discSprite)
            {
                const int size = 48;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                var center = new Vector2((size - 1) / 2f, (size - 1) / 2f);
                for (int row = 0; row < size; row++)
                {
                    for (int col = 0; col < size; col++)
                    {
                        float distance = Vector2.Distance(new Vector2(col, row), center);
                        byte alpha = (byte)(255 * Mathf.Clamp01(size / 2f - distance));
                        pixels[row * size + col] = new Color32(255, 255, 255, alpha);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                discSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }
            var image = PanelAt(parent, name, color, x, y, diameter, diameter);
            image.sprite = discSprite;
            return image;
        }

        internal static RectTransform Silhouette(Transform parent, float x, float y, float width, float height,
            bool beast = false)
        {
            var ink = new Color32(13, 20, 33, 255);
            var root = PanelAt(parent, "Silhouette", Color.clear, x, y, width, height).rectTransform;
            var halo = new Color32(255, 255, 255, 25);
            PanelAt(root, "Halo", halo, 0, height * 0.1f, width * 0.63f, width * 0.63f)
                .rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            if (beast)
            {
                PanelAt(root, "Body", ink, 0, -height * 0.13f, width * 0.64f, height * 0.27f);
                PanelAt(root, "Legs", ink, 0, -height * 0.27f, width * 0.5f, height * 0.12f);
                PanelAt(root, "Head", ink, -width * 0.37f, height * 0.02f, width * 0.3f, height * 0.27f);
                PanelAt(root, "Ear", ink, -width * 0.32f, height * 0.17f, width * 0.12f, height * 0.14f)
                    .rectTransform.localRotation = Quaternion.Euler(0, 0, -20);
            }
            else
            {
                Disc(root, "Head", ink, 0, height * 0.24f, width * 0.29f);
                PanelAt(root, "Coat", ink, 0, -height * 0.12f, width * 0.42f, height * 0.5f);
                PanelAt(root, "LeftShoulder", ink, -width * 0.23f, -height * 0.06f, width * 0.23f, height * 0.34f)
                    .rectTransform.localRotation = Quaternion.Euler(0, 0, -18);
                PanelAt(root, "RightShoulder", ink, width * 0.23f, -height * 0.06f, width * 0.23f, height * 0.34f)
                    .rectTransform.localRotation = Quaternion.Euler(0, 0, 18);
            }
            return root;
        }

        internal static RectTransform CardWidget(Transform parent, string name, ICardData data, Sprite artwork,
            string title, string description, int cost, float width, float height, string keywords = "",
            bool timed = false, bool upgraded = false)
        {
            var frame = Create<TacticalCardFrame>(parent, name);
            frame.raycastTarget = false;
            Center(frame.rectTransform, 0, width, height);
            bool ultimate = data.Rarity == CardRarity.Ultimate;
            bool attackToken = data.Type == CardType.Attack && ((data.Keywords & CardKeywords.Token) != 0 ||
                data.Rarity == CardRarity.Special);
            bool defensive = data.Type == CardType.Skill &&
                (data.Effects?.Any(effect => effect is GainBlockEffect) == true ||
                 description?.Contains("방어도") == true);
            var shape = ultimate ? CardSilhouette.Crown : data.Type == CardType.Attack ? CardSilhouette.Blade
                : defensive ? CardSilhouette.Shield : CardSilhouette.Chamfer;
            var violet = (body: (Color)new Color32(43, 31, 67, 255), trim: (Color)new Color32(168, 133, 216, 255));
            (Color body, Color trim) palette = shape switch
            {
                CardSilhouette.Crown => (violet.body, HudArt.Gold),
                CardSilhouette.Blade when attackToken => violet,
                CardSilhouette.Blade => (new Color32(74, 34, 40, 255), new Color32(196, 108, 110, 255)),
                CardSilhouette.Shield => (new Color32(26, 46, 71, 255), new Color32(114, 166, 216, 255)),
                _ => (new Color32(26, 53, 59, 255), new Color32(104, 178, 184, 255))
            };
            Color accent = upgraded ? Color.Lerp(palette.trim, HudArt.Gold, .34f) : palette.trim;
            frame.SetPalette(palette.body, accent);
            frame.SetCardBevel(shape);
            var card = frame.rectTransform;
            float top = height / 2;
            float fontScale = Mathf.Clamp(height / 146, 1, 1.4f);
            float costSize = Mathf.Clamp(width * .20f, 17, 27);
            string type = shape switch
            {
                CardSilhouette.Crown => "궁극기",
                CardSilhouette.Shield => "방어",
                CardSilhouette.Blade => attackToken ? "특수" : "공격",
                _ => data.Type == CardType.Power ? "능력" : "스킬"
            };

            var surface = Create<RawImage>(card, "CardGrain");
            surface.texture = CardSurface();
            surface.color = new Color(1, 1, 1, 0.72f);
            surface.raycastTarget = false;
            float grainHeight = shape == CardSilhouette.Shield ? height * .75f
                : shape == CardSilhouette.Chamfer ? height - 15 : height * .83f;
            Center(surface.rectTransform, shape == CardSilhouette.Shield ? height * .065f : 0,
                width - 15, grainHeight);

            float costX = -width / 2 + costSize * 0.33f;
            float orbSize = costSize / 0.79f;
            float orbY = top - costSize * 0.34f;
            var cradle = Create<TacticalCardFrame>(card, "CostCradle");
            cradle.raycastTarget = false;
            Center(cradle.rectTransform, costX + 4, orbY - 4, costSize, costSize + 2);
            cradle.SetPalette(Color.Lerp(palette.body, Color.black, 0.24f), accent);
            var badge = PanelAt(card, "CostBadge", Color.white, costX, orbY, orbSize, orbSize);
            badge.sprite = CostOrb(ultimate ? violet.trim : palette.trim, ultimate || upgraded);
            var costLabel = Label(badge.transform, "Cost", cost.ToString(), 15, Color.white,
                0, 0, costSize - 2, costSize, FontStyle.Bold);
            FitCardText(costLabel, 9, 15);
            var shadow = costLabel.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(3, 7, 13, 220);
            shadow.effectDistance = new Vector2(1, -1.5f);
            var outline = costLabel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(9, 16, 24, 245);
            outline.effectDistance = new Vector2(1, -1);

            Color titleInk = upgraded ? new Color32(249, 232, 174, 255) : CardWhite;
            int headingSize = Mathf.RoundToInt(15 * fontScale);
            var heading = Label(card, "CardName", title, headingSize, titleInk,
                costSize / 2, top - 16, width - costSize - 13, 26);
            AddCardShadow(heading);
            FitCardText(heading, 8, headingSize);
            CardArtWindow(card, artwork, type, palette.body, accent, width, height);

            keywords = CardKeywordLine(data, keywords);
            bool hasKeywords = keywords.Length > 0;
            float wellTop = height * (timed ? -0.128f : -0.003f);
            float rulesBottom = -top + (shape == CardSilhouette.Shield ? height * .154f : 18);
            float rulesTop = hasKeywords ? wellTop - 15 * fontScale : wellTop - 2;
            float wellHeight = wellTop - rulesBottom;
            float wellWidth = shape == CardSilhouette.Shield ? width * .77f : width - 12;
            var well = PanelAt(card, "TextWell", WellInk, 0, (wellTop + rulesBottom) / 2,
                wellWidth, wellHeight);
            well.sprite = RarityBand();
            well.type = Image.Type.Sliced;
            if (hasKeywords)
            {
                CardCopy(card, "Keywords", keywords, Mathf.RoundToInt(9 * fontScale), 7,
                    wellTop - 7 * fontScale, wellWidth - 4, 14 * fontScale);
                PanelAt(card, "RulesDivider", Color.Lerp(WellInk, accent, 0.36f), 0, rulesTop,
                    wellWidth - 10, 0.65f);
            }
            CardCopy(card, "Description", description, Mathf.RoundToInt(12 * fontScale), 8,
                (rulesBottom + rulesTop) / 2, wellWidth - 5, rulesTop - rulesBottom - 1);

            bool shield = shape == CardSilhouette.Shield;
            float plateWidth = shield ? width * .47f : width - 21;
            var band = PanelAt(card, "RarityStrip", Color.Lerp(palette.body, accent, 0.36f),
                0, -top + (shield ? height * .106f : 11), plateWidth, 13);
            band.sprite = RarityBand();
            band.type = Image.Type.Sliced;
            FitCardText(Label(band.transform, "RarityType", type, 10, CardWhite,
                0, 0, plateWidth - 10, 13, FontStyle.Bold), 8, 10);
            Color rarityPip = data.Rarity switch
            {
                CardRarity.Uncommon => new Color32(102, 210, 252, 255),
                CardRarity.Rare or CardRarity.Special => new Color32(195, 136, 247, 255),
                CardRarity.Ultimate => HudArt.Gold,
                _ => new Color32(131, 187, 163, 255)
            };
            foreach (int side in new[] { -1, 1 })
            {
                var pip = PanelAt(band.transform, "RarityPip", rarityPip,
                    side * (plateWidth / 2 - 5), 0, 3.4f, 3.4f);
                pip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            return card;
        }

        private static void CardCopy(RectTransform face, string name, string content, int size, int minimum,
            float y, float width, float height)
        {
            var label = Label(face, name, CardTerms.Replace(content ?? "", match =>
                $"<color={(match.Groups["cyan"].Success ? CyanTag : GoldTag)}>{match.Value}</color>"),
                size, CardWhite, 0, y, width, height);
            label.supportRichText = true;
            AddCardShadow(label);
            FitCardText(label, minimum, size);
        }

        internal static void FitCardText(Text label, int minimum, int maximum)
        {
            // Rasterize the bundled faces larger, then draw them at the card's layout size.
            label.rectTransform.sizeDelta *= 2;
            label.rectTransform.localScale = new Vector3(.5f, .5f, 1f);
            label.fontSize *= 2;
            Fit(label, minimum * 2, maximum * 2);
        }

        private static void AddCardShadow(Text label)
        {
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(5, 9, 15, 239);
            shadow.effectDistance = new Vector2(0.5f, -1);
        }

        internal static string CardKeywordLine(ICardData data, string keywords) =>
            string.IsNullOrEmpty(keywords) && data.Target == TargetMode.Enemy ? "단일 대상" : keywords ?? "";

        internal static IEnumerable<(string Term, string Explanation, Color Ink)> CardKeywordHints(
            string keywords, string description)
        {
            var shown = new HashSet<string>();
            foreach (Match match in CardTerms.Matches($"{keywords}\n{description}"))
            {
                string term = match.Value;
                if (term.StartsWith("방어도", StringComparison.Ordinal))
                    term = "방어도";
                else if (term.StartsWith("비약", StringComparison.Ordinal))
                    term = "비약";
                else if (term == "단검 분사+")
                    term = "단검 분사";
                else if (term == "버립니다")
                    term = "버리기";

                if (shown.Add(term) && KeywordHelp.TryGetValue(term, out var explanation))
                    yield return (term, explanation, match.Groups["cyan"].Success
                        ? new Color32(124, 230, 255, 255) : new Color32(255, 216, 107, 255));
            }
        }

        private static void CardArtWindow(RectTransform card, Sprite sprite, string type,
            Color body, Color trim, float width, float height)
        {
            float y = height * .172f;
            float artSize = Mathf.Min(width - 22, height * .32f);
            float bezelSize = artSize + 5;
            var shadow = PanelAt(card, "ArtworkBezelShadow", new Color32(8, 12, 20, 255),
                0, y - .7f, bezelSize + 1.1f, bezelSize + 1.1f);
            shadow.sprite = SquareArtBezel();
            var bezel = PanelAt(card, "ArtworkBezel", Color.Lerp(trim, CardWhite, .15f),
                0, y, bezelSize, bezelSize);
            bezel.sprite = shadow.sprite;

            var well = PanelAt(card, "ArtworkFrame", Color.Lerp(body, Color.black, 0.59f),
                0, y, artSize, artSize);
            ArtworkAt(well.transform, "Artwork", sprite, 0, 0, artSize, artSize);
            if (!sprite)
                Fit(Label(well.transform, "TypePlaceholder", type, 12, trim, 0, 0, artSize - 4, 22), 8, 12);

            Color pin = Color.Lerp(trim, CardWhite, .35f);
            foreach (int side in new[] { -1, 1 })
            foreach (int vertical in new[] { -1, 1 })
            {
                float x = side * (artSize / 2 + 1);
                float corner = y + vertical * (artSize / 2 + 1);
                Disc(card, "ArtworkRivet", new Color32(15, 20, 28, 255), x, corner, 1.9f);
                Disc(card, "RivetGlint", pin, x - .2f, corner + .22f, .85f);
            }
        }

        private static Sprite SquareArtBezel()
        {
            if (squareArtBezel)
                return squareArtBezel;
            const int size = 96;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int left = Mathf.Min(x, size - 1 - x);
                int lower = Mathf.Min(y, size - 1 - y);
                int edge = Mathf.Min(left, lower);
                int chamfer = left + lower - 6;
                if (chamfer < 0)
                    continue;
                int band = Mathf.Min(edge, chamfer);
                float light = Mathf.Clamp01(.78f + (y - x) / (float)size * .25f);
                byte ink = (byte)(band < 1 ? 47 : band < 4 ? 245 * light : band < 8 ? 139 * light : 60);
                pixels[y * size + x] = new Color32(ink, ink, ink, 255);
            }
            return squareArtBezel = CardSprite(MakeCardTexture("Square Card Artwork Bezel", size, size, pixels));
        }

        private static Sprite CardSprite(Texture2D texture) =>
            Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
                100, 0, SpriteMeshType.FullRect);

        internal static (RectTransform Fill, Text Caption) CardCountdown(RectTransform face, float width, float height,
            double duration)
        {
            float barWidth = width - 12;
            float barHeight = 16;
            var track = PanelAt(face, "TimerTrack", new Color32(198, 129, 88, 255),
                0, height * -0.062f, barWidth, barHeight);
            track.sprite = RarityBand();
            track.type = Image.Type.Sliced;
            var channel = PanelAt(track.transform, "TimerChannel", new Color32(37, 21, 29, 255),
                0, 0, barWidth - 3, barHeight - 3).rectTransform;
            var fill = Panel(channel, "Fill", Color.white);
            fill.sprite = CountdownFill();
            var clock = Disc(track.transform, "TimerIcon", new Color32(43, 23, 28, 255), -barWidth / 2 + 7, 0, 8);
            Disc(clock.transform, "ClockRim", new Color32(255, 229, 172, 255), 0, 0, 6.7f);
            Disc(clock.transform, "ClockFace", new Color32(98, 44, 31, 255), 0, 0, 5);
            PanelAt(clock.transform, "ClockHour", CardWhite, 0, 0.65f, 0.65f, 1.8f);
            var minute = PanelAt(clock.transform, "ClockMinute", CardWhite, 0.53f, 0, 1.6f, 0.62f);
            minute.rectTransform.localRotation = Quaternion.Euler(0, 0, -20);

            float capWidth = 21;
            var caption = Label(track.transform, "Countdown", "", 10, CardWhite, -4, 0, barWidth - 35,
                barHeight, FontStyle.Bold);
            FitCardText(caption, 7, 10);
            AddCardShadow(caption);
            var total = Label(track.transform, "TimerTotal", $"/ {duration:0.0}초", 7,
                new Color32(255, 229, 181, 255), (barWidth - capWidth) / 2 - 1, 0, capWidth, barHeight);
            FitCardText(total, 6, 7);
            AddCardShadow(total);
            return (fill.rectTransform, caption);
        }

        private static Sprite CountdownFill()
        {
            if (countdownFill)
                return countdownFill;
            const int width = 96, height = 12;
            var amber = new Color32(245, 175, 64, 255);
            var crimson = new Color32(202, 61, 84, 255);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color color = Color.Lerp(amber, crimson, (float)x / (width - 1));
                    pixels[y * width + x] = y >= height - 2 ? Color.Lerp(color, CardWhite, 0.24f)
                        : Color.Lerp(color, Color.black, .18f * (1 - (float)y / height));
                }
            }
            return countdownFill = CardSprite(MakeCardTexture("Dagger Countdown", width, height, pixels));
        }

        private static Sprite CostOrb(Color32 accent, bool upgraded)
        {
            if (costOrbs.TryGetValue((accent, upgraded), out var cached) && cached)
                return cached;

            const int size = 96;
            var pixels = new Color32[size * size];
            Color ink = accent;
            Color metal = Color.Lerp(new Color32(121, 144, 158, 255), ink, 0.12f);
            if (upgraded)
                metal = Color.Lerp(metal, HudArt.Gold, 0.64f);
            Color deep = Color.Lerp(new Color32(9, 19, 33, 255), ink, 0.15f);
            Color core = Color.Lerp(new Color32(15, 23, 38, 255), ink, 0.91f);
            Color glass = Color.Lerp(ink, Color.white, 0.65f);
            for (int row = 0; row < size; row++)
            for (int col = 0; col < size; col++)
            {
                float x = (col + 0.5f) * 2 / size - 1;
                float y = (row + 0.5f) * 2 / size - 1;
                float radius = Mathf.Sqrt(x * x + y * y);
                float drop = Mathf.Sqrt((x - 0.08f) * (x - 0.08f) + (y + 0.11f) * (y + 0.11f));
                float upper = Mathf.Clamp01((-0.57f * x + 0.82f * y) / Mathf.Max(0.01f, radius));
                float bounce = Mathf.Clamp01((0.75f * x - 0.64f * y) / Mathf.Max(0.01f, radius));

                var shade = new Color(0.02f, 0.04f, 0.07f,
                    0.72f * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.66f, 0.94f, drop))));
                Color surface = new Color32(14, 20, 28, 255);
                if (radius < 0.772f)
                {
                    float bevel = radius > 0.742f ? 0.45f : radius > 0.70f ? 1f
                        : radius > 0.663f ? 0.69f : 0.45f;
                    surface = metal * (bevel * (0.51f + 0.69f * upper + 0.19f * bounce));
                    surface += Color.white * (Glint((radius - 0.728f) / 0.018f) * Mathf.Pow(upper, 11) * 0.58f);
                }
                if (radius < 0.621f)
                    surface = glass * (0.46f + 0.52f * upper + 0.27f * bounce);
                if (radius < 0.572f)
                {
                    float z = Mathf.Sqrt(1f - radius * radius / (0.572f * 0.572f));
                    float light = Mathf.Clamp01((-0.43f * x + 0.49f * y) / 0.572f + 0.76f * z);
                    surface = Color.Lerp(deep, core, z * 0.50f + light * 0.44f);
                    surface += glass * (Glint((x + 0.14f) / 0.27f) * Glint((y - 0.15f) / 0.22f) * 0.40f
                        + Glint((x - 0.13f) / 0.40f) * Glint((y + 0.24f) / 0.16f) * 0.27f);
                    surface += Color.white * (Glint((radius - 0.495f) / 0.024f) * Mathf.Pow(upper, 11) * 0.79f
                        + Glint((x + 0.255f) / 0.078f) * Glint((y - 0.33f) / 0.058f) * 0.79f);
                }

                surface.a = 1f;
                pixels[row * size + col] = Color.Lerp(shade, surface, Mathf.Clamp01((0.799f - radius) * size / 2));
            }

            var texture = MakeCardTexture("Card Cost Orb", size, size, pixels);
            var orb = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
            costOrbs[(accent, upgraded)] = orb;
            return orb;
        }

        private static float Glint(float position) => Mathf.Exp(-position * position);

        private static Texture2D CardSurface()
        {
            if (cardSurface)
                return cardSurface;

            const int width = 128, height = 192;
            var pixels = new Color32[width * height];
            var random = new System.Random(7127);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float v = (y + 0.5f) / height;
                float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                float feather = Mathf.SmoothStep(0, 1, edge * 18);
                float grain = ((float)random.NextDouble() - 0.5f) * 0.031f;
                float cloud = (Mathf.PerlinNoise(u * 22 + 3, v * 31 + 7) - 0.5f) * 0.043f;
                float vignette = (Mathf.Pow(Mathf.Abs(u - 0.5f) * 2, 2f) +
                    Mathf.Pow(Mathf.Abs(v - 0.5f) * 2, 2f)) * 0.048f;
                float value = (grain + cloud + v * 0.027f - vignette) * feather;
                byte tone = value > 0f ? (byte)172 : (byte)6;
                pixels[y * width + x] = new Color32(tone, tone, tone,
                    (byte)(Mathf.Clamp01(Mathf.Abs(value)) * 255));
            }
            cardSurface = MakeCardTexture("Card Grain", width, height, pixels);
            return cardSurface;
        }

        private static Sprite RarityBand()
        {
            if (rarityBand)
                return rarityBand;

            const int width = 28, height = 16, cut = 4;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int edge = Mathf.Min(x, width - 1 - x);
                if (edge + Mathf.Min(y, height - 1 - y) < cut)
                    continue;
                byte tone = (byte)(y == height - 1 ? 248 : y < 2 || edge < 2 ? 127
                    : Mathf.Lerp(185, 242, (float)y / height));
                pixels[y * width + x] = new Color32(tone, tone, tone, 255);
            }
            var texture = MakeCardTexture("Card Rarity Strip", width, height, pixels);
            rarityBand = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(5, 3, 5, 3));
            return rarityBand;
        }

        private static Texture2D MakeCardTexture(string name, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }



        private static void Fit(Text label, int minSize, int maxSize)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize;
            label.resizeTextMaxSize = maxSize;
        }

        internal static void DimCard(RectTransform face)
        {
            foreach (var graphic in face.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TacticalCardFrame frame)
                    frame.SetPalette(Dim(frame.Body), Dim(frame.Trim));
                else
                {
                    graphic.color = Dim(graphic.color);
                    if (graphic is Text { supportRichText: true } label)
                        label.text = label.text.Replace(GoldTag, "#7D6A3A").Replace(CyanTag, "#3D708A");
                }
            }

            static Color Dim(Color ink) => new Color(ink.r * 0.49f, ink.g * 0.49f, ink.b * 0.54f, ink.a);
        }

        public static HealthBar HpBar(Transform parent, string name, int currentHp, int maxHp)
        {
            var frame = Panel(parent, name, HealthBar.HealthFrame);
            var track = frame.rectTransform;
            Center(track, 0, 220, 28);
            var well = Panel(track, "Well", new Color32(38, 22, 29, 255)).rectTransform;
            well.offsetMin = new Vector2(2, 2);
            well.offsetMax = new Vector2(-2, -2);
            var fill = Panel(well, "Fill", new Color32(170, 39, 61, 255));
            var shine = Panel(fill.transform, "CrimsonHighlight", new Color32(241, 99, 117, 180)).rectTransform;
            shine.anchorMin = Vector2.up;
            shine.offsetMin = new Vector2(0, -2);
            var value = Text(track, "Value", string.Empty, 16, Color.white, FontStyle.Bold);
            value.gameObject.AddComponent<Shadow>().effectColor = new Color32(0, 0, 0, 240);

            var shield = Panel(track, "BlockBadge", new Color32(91, 182, 225, 255)).rectTransform;
            Center(shield, -16, 0, 33, 19);
            shield.anchorMin = shield.anchorMax = new Vector2(0, 0.5f);
            var shieldWell = Panel(shield, "ShieldWell", new Color32(21, 55, 76, 255)).rectTransform;
            shieldWell.offsetMin = new Vector2(1, 1);
            shieldWell.offsetMax = new Vector2(-1, -1);
            HudArt.Glyph(shieldWell, "Shield", HudSymbol.Shield, HudArt.Cyan, -8, 0, 13);
            var block = Label(shieldWell, "Block", "", 11, Color.white, 6, 0, 20, 17, FontStyle.Bold);
            var bar = new HealthBar(frame, fill.rectTransform, value, shield, block);
            bar.SetBlock(0);
            bar.SetHp(currentHp, maxHp);
            return bar;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void Center(RectTransform rect, float y, float width, float height) =>
            Center(rect, 0, y, width, height);

        public static void Center(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static T Create<T>(Transform parent, string name) where T : Component
        {
            var element = new GameObject(name, typeof(RectTransform), typeof(T));
            element.layer = parent.gameObject.layer;
            element.transform.SetParent(parent, false);
            return element.GetComponent<T>();
        }

        private static Font GetFont()
        {
            if (!uiFont)
                uiFont = Resources.Load<Font>("Fonts/NanumBarunGothic");
            if (!uiFont)
                uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return uiFont;
        }

        private static Font GetTitleFont()
        {
            if (!titleFont)
                titleFont = Resources.Load<Font>("Fonts/GyeonggiTitleM");
            return titleFont ? titleFont : GetFont();
        }

        public sealed class HealthBar
        {
            internal static readonly Color HealthFrame = new Color32(75, 45, 48, 255);
            private static readonly Color ShieldFrame = new Color32(91, 182, 225, 255);
            private readonly Image frame;
            private readonly RectTransform fill;
            private readonly Text value;
            private readonly Text block;

            public RectTransform Root => frame.rectTransform;
            public RectTransform BlockBadge { get; }

            internal HealthBar(Image frame, RectTransform fill, Text value, RectTransform blockBadge, Text block)
            {
                this.frame = frame;
                this.fill = fill;
                this.value = value;
                this.block = block;
                BlockBadge = blockBadge;
            }

            public void SetBlock(int amount)
            {
                bool shielded = amount > 0;
                frame.color = shielded ? ShieldFrame : HealthFrame;
                BlockBadge.gameObject.SetActive(shielded);
                block.text = amount.ToString();
            }

            public void SetHp(int currentHp, int maxHp)
            {
                maxHp = Mathf.Max(0, maxHp);
                currentHp = Mathf.Clamp(currentHp, 0, maxHp);
                float fraction = maxHp > 0 ? (float)currentHp / maxHp : 0f;
                fill.anchorMax = new Vector2(fraction, 1f);
                value.text = $"HP {currentHp} / {maxHp}";
            }
        }
    }
}
