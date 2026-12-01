using System;
using System.Collections.Generic;
using UnityEngine;

namespace EternalSpire.Data
{
    /// <summary>Phase 14: per-chapter Eternal Return region (1 숲 / 2 학교 / 3 연구소) with its stage backdrop.</summary>
    [Serializable]
    public sealed class RegionEntry
    {
        public int chapter = 1;
        [Tooltip("forest / school / lab (Core ChapterRegions).")]
        public string id;
        [Tooltip("String-table key, region.ch{chapter}.")]
        public string nameKey;
        [Tooltip("Themed stage backdrop; null until art is added (Art/Regions/<id>.png).")]
        public Sprite backdrop;
        [Tooltip("Fallback backdrop tint when no sprite is assigned.")]
        public Color themeColor = Color.gray;
    }

    /// <summary>Root content asset. Saves store ids; re-hydrate through the Find* methods.</summary>
    [CreateAssetMenu(menuName = "EternalSpire/Game Database")]
    public sealed class GameDatabase : ScriptableObject
    {
        public List<CharacterDef> roster = new List<CharacterDef>();
        public List<CardDef> cards = new List<CardDef>();
        public List<EnemyDef> enemies = new List<EnemyDef>();
        public List<EquipmentDef> equipment = new List<EquipmentDef>();
        public List<ConsumableDef> consumables = new List<ConsumableDef>();
        public List<EvolutionMaterialDef> materials = new List<EvolutionMaterialDef>();
        [Tooltip("Shared starting Body/Head/Arm/Leg gear (Rare). Heroes fall back to this when their own list is empty.")]
        public List<EquipmentDef> startingArmor = new List<EquipmentDef>();
        public EvolutionTable evolutionTable;
        public StringTable text;
        [Tooltip("Shop NPC illustration (루미).")]
        public Sprite shopkeeperLumi;
        [Tooltip("Shop kiosk illustration (replaces the shopkeeper NPC).")]
        public Sprite kioskSprite;
        [Tooltip("Campfire (rest site) room illustration.")]
        public Sprite campfireIllustration;
        [Tooltip("Phase 14: chapter regions (1 숲, 2 학교, 3 연구소).")]
        public List<RegionEntry> regions = new List<RegionEntry>();

        public CharacterDef FindCharacter(string id) => Find(roster, id, c => c.id);
        public CardDef FindCard(string id) => Find(cards, id, c => c.id);
        public EnemyDef FindEnemy(string id) => Find(enemies, id, e => e.id);
        public EquipmentDef FindEquipment(string id) => Find(equipment, id, e => e.id);
        public ConsumableDef FindConsumable(string id) => Find(consumables, id, c => c.id);
        public EvolutionMaterialDef FindMaterial(string id) => Find(materials, id, m => m.id);

        /// <summary>Region entry for a chapter; chapters past the last clamp to the highest chapter.</summary>
        public RegionEntry FindRegion(int chapter)
        {
            if (regions == null || regions.Count == 0)
                return null;
            RegionEntry best = null;
            foreach (RegionEntry region in regions)
            {
                if (region == null)
                    continue;
                if (region.chapter == chapter)
                    return region;
                if (region.chapter <= chapter && (best == null || region.chapter > best.chapter))
                    best = region;
            }
            return best ?? regions[0];
        }

        /// <summary>Localized region name for a chapter (숲 / 학교 / 연구소).</summary>
        public string RegionName(int chapter)
        {
            RegionEntry region = FindRegion(chapter);
            return region != null ? T(region.nameKey) : EternalSpire.Map.ChapterRegions.ForChapter(chapter).DefaultName;
        }

        /// <summary>Localized text for a key; returns the key when missing.</summary>
        public string T(string key) => text != null ? text.Get(key) : key ?? "";

        private static TDef Find<TDef>(List<TDef> list, string id, Func<TDef, string> idOf) where TDef : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(id) || list == null)
                return null;
            foreach (TDef item in list)
                if (item != null && idOf(item) == id)
                    return item;
            return null;
        }
    }
}
