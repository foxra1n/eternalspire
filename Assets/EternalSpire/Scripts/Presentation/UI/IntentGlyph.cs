using EternalSpire.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class IntentGlyph : MaskableGraphic
    {
        private IntentKind kind;

        public void Show(IntentKind intent, Color ink)
        {
            if (kind == intent && color == ink)
                return;
            kind = intent;
            color = ink;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (kind)
            {
                case IntentKind.Attack:
                    Blade(mesh, Vector2.zero);
                    break;
                case IntentKind.AttackDefend:
                    Blade(mesh, new Vector2(-3, 2));
                    Shield(mesh, new Vector2(3, -2), 0.65f);
                    break;
                case IntentKind.Defend:
                    Shield(mesh, Vector2.zero, 1);
                    break;
                case IntentKind.Buff:
                case IntentKind.PackBuff:
                    Arrow(mesh, 1);
                    break;
                case IntentKind.Debuff:
                    Arrow(mesh, -1);
                    break;
                case IntentKind.Charge:
                    Line(mesh, new Vector2(-7, -5), new Vector2(0, 7));
                    Line(mesh, new Vector2(0, 7), new Vector2(7, -5));
                    Line(mesh, new Vector2(7, -5), new Vector2(-7, -5));
                    Line(mesh, new Vector2(0, 3), new Vector2(0, 0), 2);
                    Line(mesh, new Vector2(0, -2), new Vector2(0, -3), 2);
                    break;
                case IntentKind.HeavyStunAttack:
                    Line(mesh, new Vector2(0, 5), new Vector2(0, -1), 2.5f);
                    Line(mesh, new Vector2(0, -3.6f), new Vector2(0, -5.1f), 2.5f);
                    break;
                default:
                    Line(mesh, new Vector2(-3, 0), new Vector2(3, 0), 1.5f);
                    break;
            }
        }

        private void Blade(VertexHelper mesh, Vector2 offset)
        {
            Line(mesh, offset + new Vector2(-5, -5), offset + new Vector2(4, 4), 1.8f);
            Shape(mesh, offset + new Vector2(-1.5f, 0),
                offset + new Vector2(2, 5), offset + new Vector2(6, 6), offset + new Vector2(5, 2));
            Line(mesh, offset + new Vector2(-5, 0), offset + new Vector2(0, -5), 1.5f);
        }

        private void Shield(VertexHelper mesh, Vector2 offset, float scale)
        {
            Shape(mesh, offset + scale * new Vector2(-4.8f, 4), offset + scale * new Vector2(0, 5.5f),
                offset + scale * new Vector2(4.8f, 4), offset + scale * new Vector2(4, -1.5f),
                offset + scale * new Vector2(0, -6), offset + scale * new Vector2(-4, -1.5f));
        }

        private void Arrow(VertexHelper mesh, int direction)
        {
            Line(mesh, new Vector2(0, -5 * direction), new Vector2(0, 4 * direction));
            Line(mesh, new Vector2(-4, 0), new Vector2(0, 4 * direction));
            Line(mesh, new Vector2(4, 0), new Vector2(0, 4 * direction));
        }

        private void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width = 1.7f)
        {
            Vector2 edge = Vector2.Perpendicular((to - from).normalized) * (width / 2);
            Shape(mesh, from - edge, to - edge, to + edge, from + edge);
        }

        private void Shape(VertexHelper mesh, params Vector2[] points)
        {
            int start = mesh.currentVertCount;
            foreach (var point in points)
                mesh.AddVert(point, color, Vector2.zero);
            for (int i = 1; i < points.Length - 1; i++)
                mesh.AddTriangle(start, start + i, start + i + 1);
        }
    }
}
