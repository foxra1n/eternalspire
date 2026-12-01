using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CombatPortrait : MaskableGraphic
    {
        private Sprite artwork;
        private bool fixedSdSheet;

        public override Texture mainTexture => artwork ? artwork.texture : base.mainTexture;

        internal static void Draw(Transform parent, Sprite sprite, float y, float width, float height)
        {
            var node = new GameObject("Sprite", typeof(RectTransform), typeof(CombatPortrait));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            var portrait = node.GetComponent<CombatPortrait>();
            portrait.artwork = sprite;
            portrait.fixedSdSheet = sprite.texture.name is "010_Li Dailin" or "017_Shoichi" or "036_Eva";
            portrait.raycastTarget = false;
            UiKit.Center(portrait.rectTransform, y, width, height);
            portrait.SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!artwork)
                return;

            Rect target = GetPixelAdjustedRect();
            Vector2 size = artwork.rect.size;
            float fit = Mathf.Min(target.width / size.x, target.height / size.y);
            Vector2 fitted = size * fit;
            var rect = new Rect(target.center - fitted / 2, fitted);
            Vector4 uv = DataUtility.GetOuterUV(artwork);
            if (!fixedSdSheet)
            {
                Quad(0, 0, 1, 1);
                return;
            }

            // The current SD sheets share detached corner print. Keep the full actor, including Shoichi's hair tip.
            Quad(0, 0.04f, 1, 0.89f);
            Quad(0.28f, 0.89f, 1, 1);
            Quad(0, 0, 0.76f, 0.04f);

            void Quad(float left, float bottom, float right, float top)
            {
                int start = mesh.currentVertCount;
                Corner(left, bottom);
                Corner(left, top);
                Corner(right, top);
                Corner(right, bottom);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 2, start + 3, start);
            }

            void Corner(float x, float y) =>
                mesh.AddVert(
                    new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, x), Mathf.Lerp(rect.yMin, rect.yMax, y)),
                    color, new Vector2(Mathf.Lerp(uv.x, uv.z, x), Mathf.Lerp(uv.y, uv.w, y)));
        }
    }
}
