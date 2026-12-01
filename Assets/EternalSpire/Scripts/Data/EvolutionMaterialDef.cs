using UnityEngine;
using UnityEngine.Serialization;

namespace EternalSpire.Data
{
    /// <summary>ER special material (생명의 나무, 운석, 미스릴, 포스 코어, 혈액팩) used to evolve gear.</summary>
    [CreateAssetMenu(menuName = "EternalSpire/Evolution Material")]
    public sealed class EvolutionMaterialDef : ScriptableObject
    {
        public string id;
        public string nameKey;
        public Sprite icon;
        [Tooltip("Credits in the shop.")]
        [FormerlySerializedAs("price")]
        public int shopPrice;
        public Color color = Color.white;
        [Tooltip("Earliest chapter this material can be bought, dropped or used.")]
        public int minChapter = 1;

        public bool IsUnlocked(int chapter) => Mathf.Max(1, chapter) >= minChapter;
    }
}
