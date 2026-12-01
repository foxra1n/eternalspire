using EternalSpire.Data;
using EternalSpire.Map;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class RegionArena
    {
        private static readonly Palette Forest = new Palette(
            new Color32(30, 61, 60, 255), new Color32(22, 47, 46, 255), new Color32(15, 36, 36, 255),
            new Color32(48, 65, 49, 255), new Color32(30, 45, 40, 255), new Color32(89, 114, 82, 255));
        private static readonly Palette School = new Palette(
            new Color32(57, 57, 83, 255), new Color32(61, 60, 80, 255), new Color32(33, 38, 58, 255),
            new Color32(67, 65, 73, 255), new Color32(42, 44, 60, 255), new Color32(118, 107, 126, 255));
        private static readonly Palette Lab = new Palette(
            new Color32(32, 44, 69, 255), new Color32(29, 36, 65, 255), new Color32(20, 29, 48, 255),
            new Color32(50, 63, 78, 255), new Color32(27, 38, 57, 255), new Color32(77, 145, 161, 255));

        private readonly Image sky;
        private readonly Image floor;
        private readonly Image horizon;
        private readonly Image foreground;
        private readonly Image floorEdge;
        private readonly Image backdrop;
        private RectTransform scenery;
        private RectTransform markings;
        private int currentChapter = -1;

        public RegionArena(RectTransform parent)
        {
            sky = Panel(parent, "ArenaSky", Forest.Sky);
            sky.rectTransform.anchorMin = new Vector2(0, 0.4f);
            floor = Panel(parent, "ArenaFloor", Forest.Floor);
            floor.rectTransform.anchorMax = new Vector2(1, 0.4f);
            foreground = Panel(floor.transform, "Foreground", Forest.Foreground);
            foreground.rectTransform.anchorMax = new Vector2(1, 0.80f);
            floorEdge = Panel(foreground.transform, "FloorEdge", Forest.Edge);
            floorEdge.rectTransform.anchorMin = Vector2.up;
            floorEdge.rectTransform.offsetMin = new Vector2(0, -1);
            horizon = Panel(floor.transform, "Horizon", Forest.Edge);
            horizon.rectTransform.anchorMin = Vector2.up;
            horizon.rectTransform.offsetMin = new Vector2(0, -2);
            backdrop = Panel(parent, "RegionBackdrop", Color.white);
            backdrop.preserveAspect = true;
            backdrop.enabled = false;
        }

        public void Show(int chapter, RegionEntry region)
        {
            if (currentChapter == chapter)
                return;
            currentChapter = chapter;

            if (scenery)
            {
                scenery.gameObject.SetActive(false);
                markings.gameObject.SetActive(false);
                Object.Destroy(scenery.gameObject);
                Object.Destroy(markings.gameObject);
            }

            string id = ChapterRegions.ForChapter(chapter).Id;
            Palette palette = id == ChapterRegions.School ? School : id == ChapterRegions.Lab ? Lab : Forest;
            sky.color = palette.Sky;
            floor.color = palette.Floor;
            foreground.color = palette.Foreground;
            horizon.color = palette.Edge;
            floorEdge.color = Color.Lerp(palette.Edge, palette.Floor, 0.6f);

            backdrop.sprite = region?.backdrop;
            backdrop.enabled = backdrop.sprite != null;
            scenery = Panel(sky.transform, id + "Scenery", Color.clear).rectTransform;
            markings = Panel(floor.transform, id + "FloorMarkings", Color.clear).rectTransform;

            switch (id)
            {
                case ChapterRegions.School:
                    DrawSchool(palette);
                    break;
                case ChapterRegions.Lab:
                    DrawLab(palette);
                    break;
                default:
                    DrawForest(palette);
                    break;
            }
        }

        private void DrawForest(Palette palette)
        {
            for (int i = 0; i < 10; i++)
            {
                float x = (i + 0.35f) / 10;
                float height = 0.48f + 0.12f * (i % 4);
                Shape(scenery, $"DistantTrunk_{i}", palette.Far, x, 0, x + 0.013f, height);
                var silhouette = Disc(scenery, $"DistantCanopy_{i}", palette.Far, 0, 0, 154).rectTransform;
                silhouette.anchorMin = silhouette.anchorMax = new Vector2(x + 0.007f, height);
                silhouette.localScale = new Vector3(1, 0.65f, 1);
            }

            for (int i = 0; i < 6; i++)
            {
                float x = (i + 0.15f) / 5.4f;
                float height = 0.70f + 0.10f * (i % 3);
                float width = i % 2 == 0 ? 0.023f : 0.016f;
                Shape(scenery, $"TreeTrunk_{i}", palette.Structure, x, 0, x + width, height);
                Shape(scenery, $"TreeBark_{i}", palette.Far, x + width * 0.71f, 0, x + width, height);
                for (int branch = -1; branch <= 1; branch += 2)
                {
                    var limb = PanelAt(scenery, $"Branch_{i}_{branch}", palette.Structure, 0, 0, 73, 9)
                        .rectTransform;
                    limb.anchorMin = limb.anchorMax = new Vector2(x + width * 0.5f + branch * 0.026f, height - 0.24f);
                    limb.localRotation = Quaternion.Euler(0, 0, branch * 33);
                    var canopy = Disc(scenery, $"Canopy_{i}_{branch}", palette.Structure, 0, 0, 192).rectTransform;
                    canopy.anchorMin = canopy.anchorMax = new Vector2(x + width * 0.5f + branch * 0.035f, height + 0.03f);
                    canopy.localScale = new Vector3(1, 0.61f, 1);
                }
                var moss = Disc(markings, $"Moss_{i}", Color.Lerp(palette.Floor, palette.Edge, 0.21f), 0, 0, 146)
                    .rectTransform;
                moss.anchorMin = moss.anchorMax = new Vector2(x + 0.018f, 0.85f + 0.035f * (i % 3));
                moss.localScale = new Vector3(1, 0.12f, 1);
            }
        }

        private void DrawSchool(Palette palette)
        {
            Shape(scenery, "DuskBand", new Color32(96, 78, 99, 255), 0, 0.12f, 1, 0.55f);
            Shape(scenery, "SchoolWing", palette.Far, 0.02f, 0, 0.98f, 0.55f);
            Shape(scenery, "SchoolBuilding", palette.Structure, 0.19f, 0, 0.81f, 0.73f);
            Shape(scenery, "RoofCap", new Color32(27, 32, 50, 255), 0.17f, 0.70f, 0.83f, 0.75f);
            Shape(scenery, "Entry", palette.Far, 0.46f, 0, 0.54f, 0.29f);
            Shape(scenery, "EntryLintel", palette.Edge, 0.43f, 0.29f, 0.57f, 0.31f);
            for (int i = 0; i < 12; i++)
            {
                float x = 0.045f + i * 0.079f;
                for (int row = 0; row < 2; row++)
                {
                    if ((i == 5 || i == 6) && row == 0)
                        continue;
                    float y = 0.18f + row * 0.23f;
                    Color window = (i + row) % 5 == 0 ? (Color)new Color32(127, 107, 108, 255) :
                        Color.Lerp(palette.Far, palette.Edge, 0.2f);
                    Shape(scenery, $"Window_{i}_{row}", window, x, y, x + 0.044f, y + 0.11f);
                    Shape(scenery, $"WindowMullion_{i}_{row}", palette.Structure,
                        x + 0.021f, y, x + 0.023f, y + 0.11f);
                }
            }

            Color paving = Color.Lerp(palette.Floor, palette.Edge, 0.35f);
            for (int i = 0; i < 6; i++)
            {
                float x = i * 0.19f;
                Shape(markings, $"PavingJoint_{i}", paving, x, 0.80f, x + 0.002f, 1);
            }
            Shape(markings, "CourtyardStripe", paving, 0, 0.88f, 1, 0.885f);
        }

        private void DrawLab(Palette palette)
        {
            Shape(scenery, "LabWallInset", palette.Far, 0, 0.11f, 1, 0.77f);
            Shape(scenery, "LabUpperBeam", palette.Structure, 0, 0.78f, 1, 0.85f);
            Shape(scenery, "VioletConduit", new Color32(75, 66, 105, 255), 0, 0.75f, 1, 0.765f);
            for (int i = 0; i < 6; i++)
            {
                float x = 0.04f + i * 0.173f;
                Color glass = i % 2 == 0 ? new Color32(36, 70, 91, 255) : new Color32(52, 56, 91, 255);
                Shape(scenery, $"ContainmentPillar_{i}", palette.Structure, x, 0, x + 0.092f, 0.87f);
                Shape(scenery, $"ContainmentGlass_{i}", glass, x + 0.014f, 0.16f, x + 0.078f, 0.68f);
                Shape(scenery, $"ContainmentRim_{i}", palette.Edge, x + 0.014f, 0.16f, x + 0.019f, 0.68f);
                Shape(scenery, $"ContainmentCap_{i}", palette.Far, x + 0.006f, 0.69f, x + 0.086f, 0.75f);
            }
            Color rail = Color.Lerp(palette.Floor, palette.Edge, 0.5f);
            Shape(markings, "TechFloorConduit", rail, 0, 0.90f, 1, 0.912f);
            for (int i = 0; i < 8; i++)
            {
                float x = 0.045f + 0.13f * i;
                Shape(markings, $"FloorLight_{i}", palette.Edge, x, 0.825f, x + 0.035f, 0.85f);
            }
        }

        private static void Shape(RectTransform parent, string name, Color color, float left, float bottom,
            float right, float top)
        {
            var rect = Panel(parent, name, color).rectTransform;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
        }

        private readonly struct Palette
        {
            public readonly Color Sky, Far, Structure, Floor, Foreground, Edge;

            public Palette(Color sky, Color far, Color structure, Color floor, Color foreground, Color edge)
            {
                Sky = sky;
                Far = far;
                Structure = structure;
                Floor = floor;
                Foreground = foreground;
                Edge = edge;
            }
        }
    }
}
