using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal static class HudArt
    {
        public static readonly Color Bronze = new Color32(169, 124, 75, 255);
        public static readonly Color Gold = new Color32(255, 219, 141, 255);
        public static readonly Color Cyan = new Color32(124, 230, 255, 255);

        public static RectTransform FramePanel(Transform parent, string name, float x, float y, float width, float height)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(TacticalCardFrame));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            var frame = node.GetComponent<TacticalCardFrame>();
            frame.raycastTarget = false;
            frame.SetPalette(new Color32(36, 41, 53, 255), Bronze);
            Center(frame.rectTransform, x, y, width, height);
            var rail = PanelAt(node.transform, "HeaderRule", Bronze, 0, height / 2 - 64, width - 48, 2);
            PanelAt(rail.transform, "Glint", Gold, 0, 0, width * 0.34f, 1);
            Glyph(rail.transform, "LeftFinial", HudSymbol.Gem, Gold, -(width - 48) / 2, 0, 11);
            Glyph(rail.transform, "RightFinial", HudSymbol.Gem, Gold, (width - 48) / 2, 0, 11);
            return frame.rectTransform;
        }

        public static void FrameButton(Button button, Color face, Color trim)
        {
            var rect = (RectTransform)button.transform;
            var label = rect.Find("Label");
            button.image.CrossFadeColor(Color.white, 0, true, true);
            button.image.color = Color.clear;
            button.image.canvasRenderer.cullTransparentMesh = false;
            var bevel = new GameObject("Bevel", typeof(RectTransform), typeof(TacticalCardFrame));
            bevel.layer = rect.gameObject.layer;
            bevel.transform.SetParent(rect, false);
            bevel.transform.SetAsFirstSibling();
            var frame = bevel.GetComponent<TacticalCardFrame>();
            Stretch(frame.rectTransform);
            frame.raycastTarget = false;
            frame.SetPalette(face, trim);
            button.targetGraphic = frame;
            var tints = button.colors;
            tints.normalColor = Color.white;
            tints.highlightedColor = new Color32(255, 245, 224, 255);
            tints.selectedColor = new Color32(255, 232, 182, 255);
            tints.pressedColor = new Color32(188, 168, 140, 255);
            tints.disabledColor = new Color32(155, 145, 143, 255);
            button.colors = tints;
            if (label)
                label.SetAsLastSibling();
        }

        public static void IconButton(Button button, HudSymbol symbol, float labelX = 7, float iconX = -15)
        {
            FrameButton(button, new Color32(35, 37, 43, 255), new Color32(124, 91, 59, 255));
            var label = button.transform.Find("Label").GetComponent<Text>();
            label.fontSize = 12;
            Center(label.rectTransform, labelX, 0, 34, 24);
            Glyph(button.transform, "Icon", symbol, Gold, iconX, 0, 17);
        }

        public static void TopTrim(RectTransform top)
        {
            var topEdge = Panel(top, "WoodTop", new Color32(109, 83, 56, 160)).rectTransform;
            topEdge.anchorMin = Vector2.up;
            topEdge.offsetMin = new Vector2(0, -1);
            for (int i = 0; i < 5; i++)
            {
                var grain = Panel(top, $"WoodGrain_{i}", new Color32(158, 112, 72, (byte)(18 + i % 3 * 6)))
                    .rectTransform;
                float y = 0.18f + i * 0.16f;
                grain.anchorMin = new Vector2(i % 2 == 0 ? 0 : 0.11f, y);
                grain.anchorMax = new Vector2(i % 2 == 0 ? 0.89f : 1, y);
                grain.sizeDelta = new Vector2(0, 1);
            }

            var border = Panel(top, "GoldBottomTrim", Bronze).rectTransform;
            border.anchorMax = Vector2.right;
            border.offsetMax = new Vector2(0, 3);
            var shine = Panel(border, "TrimHighlight", Gold).rectTransform;
            shine.anchorMin = Vector2.up;
            shine.offsetMin = new Vector2(0, -1);
        }

        public static Text Energy(Transform parent)
        {
            var halo = Disc(parent, "EnergyOrb", new Color32(18, 66, 59, 255), 70, 94, 71);
            halo.rectTransform.anchorMin = halo.rectTransform.anchorMax = Vector2.zero;
            Disc(halo.transform, "OrbGoldRim", Bronze, 0, 0, 64);
            Disc(halo.transform, "OrbLuminousRim", new Color32(102, 255, 211, 255), 0, 0, 59);
            Disc(halo.transform, "OrbCore", new Color32(16, 100, 78, 255), 0, 0, 54);
            Glyph(halo.transform, "OrbFacets", HudSymbol.Gem, new Color32(169, 255, 219, 95), 0, 0, 52);
            var count = Label(halo.transform, "Energy", "", 23, Color.white, 0, 0, 60, 39, FontStyle.Bold);
            var shadow = count.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(9, 42, 31, 230);
            shadow.effectDistance = new Vector2(1, -2);
            return count;
        }

        public static Text Count(Transform parent, string name, float x, float y, float size)
        {
            var rim = Disc(parent, name, Bronze, x, y, size);
            Disc(rim.transform, "BadgeWell", new Color32(45, 28, 24, 255), 0, 0, size - 3);
            return Label(rim.transform, "Count", "", size >= 20 ? 13 : 10, Gold,
                0, 0, size, size, FontStyle.Bold);
        }

        public static HudGlyph Glyph(Transform parent, string name, HudSymbol symbol, Color ink,
            float x, float y, float size)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(HudGlyph));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            var glyph = node.GetComponent<HudGlyph>();
            glyph.raycastTarget = false;
            glyph.Set(symbol, ink);
            Center(glyph.rectTransform, x, y, size, size);
            return glyph;
        }
    }

    internal enum HudSymbol { Heart, Coin, Shield, ShieldOutline, Drop, Scroll, Deck, Gear, Vial, Gem }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HudGlyph : MaskableGraphic
    {
        private static readonly Vector2[] ShieldRim =
        {
            P(0, .45f), P(.38f, .29f), P(.34f, -.21f),
            P(0, -.46f), P(-.34f, -.21f), P(-.38f, .29f)
        };

        private HudSymbol symbol;

        public void Set(HudSymbol next, Color ink)
        {
            symbol = next;
            color = ink;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (symbol)
            {
                case HudSymbol.Heart:
                    Polygon(mesh, new Vector2(0, 0), P(0, -0.45f), P(-0.44f, -0.06f),
                        P(-0.44f, 0.22f), P(-0.22f, 0.37f), P(0, 0.18f), P(0.22f, 0.37f),
                        P(0.44f, 0.22f), P(0.44f, -0.06f));
                    break;
                case HudSymbol.Coin:
                    Ring(mesh, 0.37f, 0.26f);
                    Line(mesh, P(0, -0.20f), P(0, 0.20f), .10f);
                    break;
                case HudSymbol.Shield:
                    Polygon(mesh, Vector2.zero, ShieldRim);
                    break;
                case HudSymbol.ShieldOutline:
                    for (int i = 0; i < ShieldRim.Length; i++)
                    {
                        Vector2 a = ShieldRim[i];
                        Vector2 b = ShieldRim[(i + 1) % ShieldRim.Length];
                        Quad(mesh, a, b, b * .95f, a * .95f);
                    }
                    break;
                case HudSymbol.Drop:
                    Polygon(mesh, Vector2.zero, P(0, .45f), P(.28f, -.01f), P(.30f, -.22f),
                        P(.16f, -.40f), P(-.16f, -.40f), P(-.30f, -.22f), P(-.28f, -.01f));
                    break;
                case HudSymbol.Scroll:
                    Line(mesh, P(-.34f, .37f), P(.31f, .37f), .13f);
                    Line(mesh, P(-.29f, .37f), P(-.29f, -.27f), .10f);
                    Line(mesh, P(.26f, .30f), P(.26f, -.34f), .10f);
                    Line(mesh, P(-.31f, -.34f), P(.33f, -.34f), .13f);
                    Line(mesh, P(-.14f, .12f), P(.10f, .12f), .07f);
                    Line(mesh, P(-.14f, -.09f), P(.12f, -.09f), .07f);
                    break;
                case HudSymbol.Deck:
                    Line(mesh, P(-.40f, -.21f), P(-.39f, .34f), .11f);
                    Line(mesh, P(-.38f, .34f), P(.10f, .43f), .11f);
                    Polygon(mesh, Vector2.zero, P(-.23f, -.37f), P(.32f, -.37f), P(.32f, .28f), P(-.23f, .28f));
                    break;
                case HudSymbol.Gear:
                    Ring(mesh, .31f, .17f);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 ray = Ray(i * Mathf.PI / 4);
                        Line(mesh, ray * .28f, ray * .44f, .14f);
                    }
                    break;
                case HudSymbol.Vial:
                    Line(mesh, P(-.19f, .38f), P(.19f, .38f), .13f);
                    Polygon(mesh, Vector2.zero, P(-.10f, .36f), P(.10f, .36f), P(.14f, .13f),
                        P(.31f, -.19f), P(.23f, -.36f), P(-.23f, -.36f), P(-.31f, -.19f), P(-.14f, .13f));
                    break;
                case HudSymbol.Gem:
                    Ring(mesh, .43f, .41f);
                    Line(mesh, P(-.27f, .29f), P(.15f, .37f), .05f);
                    Line(mesh, P(.15f, .37f), P(.40f, .08f), .05f);
                    Line(mesh, P(-.36f, -.19f), P(-.15f, -.36f), .045f);
                    break;
            }
        }

        private static Vector2 P(float x, float y) => new Vector2(x, y);
        private static Vector2 Ray(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        private void Ring(VertexHelper mesh, float outer, float inner)
        {
            const int sides = 20;
            for (int i = 0; i < sides; i++)
            {
                var a = Ray(i * 2 * Mathf.PI / sides);
                var b = Ray((i + 1) * 2 * Mathf.PI / sides);
                Quad(mesh, a * outer, b * outer, b * inner, a * inner);
            }
        }

        private void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width)
        {
            var n = Vector2.Perpendicular((b - a).normalized) * width / 2;
            Quad(mesh, a + n, b + n, b - n, a - n);
        }

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int start = mesh.currentVertCount;
            Vertex(mesh, a);
            Vertex(mesh, b);
            Vertex(mesh, c);
            Vertex(mesh, d);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private void Polygon(VertexHelper mesh, Vector2 center, params Vector2[] rim)
        {
            int start = mesh.currentVertCount;
            Vertex(mesh, center);
            foreach (var point in rim)
                Vertex(mesh, point);
            for (int i = 0; i < rim.Length; i++)
                mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % rim.Length);
        }

        private void Vertex(VertexHelper mesh, Vector2 point) =>
            mesh.AddVert(Vector2.Scale(point, rectTransform.rect.size), color, Vector2.zero);
    }
}
