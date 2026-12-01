using UnityEngine;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    internal enum CardSilhouette { Chamfer, Blade, Shield, Crown }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TacticalCardFrame : MaskableGraphic
    {
        private bool cardBevel;
        public CardSilhouette Shape { get; private set; }

        private static readonly Vector2[] Blade =
        {
            new Vector2(.075f, 0), new Vector2(.925f, 0), new Vector2(1, .065f), new Vector2(1, .89f),
            new Vector2(.91f, .943f), new Vector2(.50f, 1), new Vector2(.075f, .934f), new Vector2(0, .882f),
            new Vector2(0, .065f)
        };
        private static readonly Vector2[] Shield =
        {
            new Vector2(.50f, 0), new Vector2(.79f, .072f), new Vector2(.94f, .19f), new Vector2(1, .42f),
            new Vector2(1, .959f), new Vector2(.945f, .995f), new Vector2(.055f, .995f),
            new Vector2(0, .959f), new Vector2(0, .42f), new Vector2(.06f, .19f), new Vector2(.21f, .072f)
        };
        private static readonly Vector2[] Crown =
        {
            new Vector2(.065f, 0), new Vector2(.935f, 0), new Vector2(1, .047f), new Vector2(1, .89f),
            new Vector2(.90f, .951f), new Vector2(.70f, .951f), new Vector2(.645f, .987f), new Vector2(.58f, .969f),
            new Vector2(.50f, 1), new Vector2(.42f, .969f), new Vector2(.355f, .987f), new Vector2(.30f, .951f),
            new Vector2(.10f, .951f), new Vector2(0, .89f), new Vector2(0, .047f)
        };
        public Color Body { get; private set; }
        public Color Trim { get; private set; }

        public void SetPalette(Color body, Color trim)
        {
            if (Body == body && Trim == trim)
                return;
            Body = body;
            Trim = trim;
            SetVerticesDirty();
        }

        public void SetCardBevel(CardSilhouette shape = CardSilhouette.Chamfer)
        {
            cardBevel = true;
            Shape = shape;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (Shape != CardSilhouette.Chamfer)
            {
                DrawSilhouette(mesh, rect);
                return;
            }

            float cut = Mathf.Clamp(rect.width * 0.11f, 6f, 14f);
            AddShape(mesh, rect, cut, new Color32(9, 15, 24, 255));
            rect = Rect.MinMaxRect(rect.xMin + 1, rect.yMin + 1, rect.xMax - 1, rect.yMax - 1);
            if (cardBevel)
            {
                AddShape(mesh, rect, cut, Color.Lerp(Trim, new Color32(25, 28, 38, 255), .37f),
                    Color.Lerp(Trim, new Color32(216, 222, 229, 255), .26f));
                rect = Inset(rect, 1.15f);
                AddShape(mesh, rect, cut - 0.8f, Color.Lerp(Trim, Body, .65f));
                rect = Inset(rect, 0.8f);
            }
            else
            {
                AddShape(mesh, rect, cut, Trim);
                rect = Inset(rect, 2);
            }
            AddShape(mesh, rect, cut - 1, Body);
        }

        private void DrawSilhouette(VertexHelper mesh, Rect rect)
        {
            Vector2[] outline = Shape switch
            {
                CardSilhouette.Blade => Blade,
                CardSilhouette.Shield => Shield,
                _ => Crown
            };
            var shadow = new Color32(9, 15, 24, 255);
            Color dark = Color.Lerp(Trim, shadow, .31f);
            Color light = Color.Lerp(Trim, new Color32(233, 225, 204, 255), .27f);
            AddProfile(mesh, rect, outline, shadow, shadow);
            AddProfile(mesh, Inset(rect, 1.15f), outline, dark, light);
            AddProfile(mesh, Inset(rect, 2.35f), outline, shadow, shadow);
            if (Shape == CardSilhouette.Crown)
            {
                AddProfile(mesh, Inset(rect, 3.15f), outline, dark, light);
                AddProfile(mesh, Inset(rect, 4.1f), outline, shadow, shadow);
            }
            AddProfile(mesh, Inset(rect, Shape == CardSilhouette.Crown ? 4.8f : 3.1f), outline, Body, Body);
        }

        private static void AddProfile(VertexHelper mesh, Rect rect, Vector2[] profile, Color bottom, Color top)
        {
            // All profiles are visible from their center, including the shallow crown notches.
            int center = mesh.currentVertCount;
            mesh.AddVert(rect.center, Color.Lerp(bottom, top, .5f), Vector2.zero);
            foreach (var point in profile)
            {
                var position = rect.min + Vector2.Scale(point, rect.size);
                mesh.AddVert(position, Color.Lerp(bottom, top, point.y), Vector2.zero);
            }
            for (int i = 0; i < profile.Length; i++)
                mesh.AddTriangle(center, center + 1 + (i + 1) % profile.Length, center + 1 + i);
        }

        private static Rect Inset(Rect rect, float amount) =>
            Rect.MinMaxRect(rect.xMin + amount, rect.yMin + amount, rect.xMax - amount, rect.yMax - amount);

        private static void AddShape(VertexHelper mesh, Rect rect, float cut, Color color, Color? highlight = null)
        {
            Color top = highlight ?? color;
            Color upper = Color.Lerp(color, top, .82f);
            Color lower = Color.Lerp(color, top, .16f);
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(rect.xMin, rect.yMin + cut), lower, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin + cut, rect.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax - cut, rect.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMin + cut), lower, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMax - cut), upper, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax - cut, rect.yMax), top, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin + cut, rect.yMax), top, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin, rect.yMax - cut), upper, Vector2.zero);
            for (int i = 1; i < 7; i++)
                mesh.AddTriangle(start, start + i + 1, start + i);
        }
    }
}
