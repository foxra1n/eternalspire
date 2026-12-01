using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Map;
using EternalSpire.Rng;

namespace EternalSpire.Run
{
    // JsonUtility-compatible save model: public fields, [Serializable], lists instead of dictionaries.
    // RNG states are ulongs written as decimal strings so no JSON reader can lose precision.

    [Serializable]
    public sealed class SavedCard
    {
        public int uid;
        /// <summary>The card's current def id (an upgraded copy stores the "+" def id).</summary>
        public string cardId;
        public bool upgraded;
    }

    [Serializable]
    public sealed class SavedCount
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class SavedRng
    {
        public string map, shuffle, reward, ai, loot;
    }

    [Serializable]
    public sealed class SavedMap
    {
        public int seed;
        public int chapter;
        public int currentNodeId;
        public List<int> visitedNodeIds = new List<int>();
        public bool roomComplete;
    }

    [Serializable]
    public sealed class RunSaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int seed;
        public string characterId;
        /// <summary>CharacterTag as int.</summary>
        public int hero;
        public int chapter;
        public int hp;
        /// <summary>Total max HP, gear included.</summary>
        public int maxHp;
        public int credits;
        /// <summary>RunPhase as int. Combat is not persisted, so InCombat is saved as Prep.</summary>
        public int phase;
        public int nextCardUid;
        public SavedRng rng = new SavedRng();
        public List<SavedCard> deck = new List<SavedCard>();
        /// <summary>One id per EquipSlot (Weapon, Body, Head, Arm, Leg); empty string = empty slot.</summary>
        public string[] equipmentIds = new string[EquipSlotCount];
        public List<SavedCount> materials = new List<SavedCount>();
        public string[] potionIds = new string[0];
        public string[] foodIds = new string[0];
        /// <summary>False before the first BeginChapter.</summary>
        public bool hasMap;
        public SavedMap map = new SavedMap();

        public const int EquipSlotCount = 5;
    }

    /// <summary>Id -> definition lookups used to re-hydrate a save. The Data layer backs these with GameDatabase.</summary>
    public interface IRunSaveResolver
    {
        ICardData FindCard(string id);
        IEquipmentData FindEquipment(string id);
        IConsumableData FindConsumable(string id);
    }

    public sealed partial class RunState
    {
        /// <summary>Snapshot for the auto-save. Stores def ids only.</summary>
        public RunSaveData ToSaveData()
        {
            ulong[] rng = Rng.CaptureState();
            var data = new RunSaveData
            {
                seed = Seed,
                characterId = CharacterId ?? "",
                hero = (int)Hero,
                chapter = Chapter,
                hp = Hp,
                maxHp = MaxHp,
                credits = Wallet.Credits,
                phase = (int)(Phase == RunPhase.InCombat ? RunPhase.Prep : Phase),
                nextCardUid = nextCardUid,
                rng = new SavedRng
                {
                    map = ToText(rng[(int)RngStream.Map]),
                    shuffle = ToText(rng[(int)RngStream.Shuffle]),
                    reward = ToText(rng[(int)RngStream.Reward]),
                    ai = ToText(rng[(int)RngStream.Ai]),
                    loot = ToText(rng[(int)RngStream.Loot])
                },
                deck = Deck.Select(c => new SavedCard { uid = c.Uid, cardId = c.Def.Id, upgraded = c.Upgraded }).ToList(),
                materials = Materials.Counts.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => new SavedCount { id = kv.Key, count = kv.Value }).ToList(),
                potionIds = Consumables.Potions.Select(p => p.Id).ToArray(),
                foodIds = Consumables.Food.Select(f => f.Id).ToArray()
            };
            for (int i = 0; i < RunSaveData.EquipSlotCount; i++)
                data.equipmentIds[i] = Loadout.Get((EquipSlot)i)?.Id ?? "";

            if (MapProgress != null)
            {
                data.hasMap = true;
                data.map = new SavedMap
                {
                    seed = MapProgress.Route.Seed,
                    chapter = MapProgress.Route.Chapter,
                    currentNodeId = MapProgress.Current.Id,
                    visitedNodeIds = MapProgress.Visited.ToList(),
                    roomComplete = MapProgress.RoomComplete
                };
            }
            return data;
        }

        /// <summary>
        /// Rebuilds a run from a save: gear, deck (uids + upgrades), materials, consumables, credits, HP, the chapter
        /// route (regenerated from its seed) with progress, and every RNG stream's exact state.
        /// Ids the resolver cannot find are skipped.
        /// </summary>
        public static RunState FromSaveData(RunSaveData data, IRunSaveResolver resolver)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));

            var run = new RunState(data.seed, (CharacterTag)data.hero, Math.Max(1, data.maxHp))
            {
                CharacterId = string.IsNullOrEmpty(data.characterId) ? null : data.characterId,
                Phase = RunPhase.Prep
            };

            if (data.hasMap && data.map != null && data.map.chapter > 0)
            {
                run.BeginChapter(data.map.chapter);
                ChapterRoute route = run.MapProgress.Route;
                run.MapProgress = ChapterProgress.Restore(route, data.map.currentNodeId, data.map.visitedNodeIds,
                    data.map.roomComplete);
            }
            run.Chapter = data.chapter;

            if (data.equipmentIds != null)
                foreach (string id in data.equipmentIds)
                {
                    IEquipmentData item = string.IsNullOrEmpty(id) ? null : resolver.FindEquipment(id);
                    if (item != null)
                        run.Loadout.TryEquip(item, RunPhase.Prep, run.Hero, out _);
                }

            int maxUid = 0;
            if (data.deck != null)
                foreach (SavedCard saved in data.deck)
                {
                    ICardData def = saved == null ? null : resolver.FindCard(saved.cardId);
                    if (def == null)
                        continue;
                    run.Deck.Add(new CardInstance(saved.uid, def) { Upgraded = saved.upgraded });
                    maxUid = Math.Max(maxUid, saved.uid);
                }
            run.nextCardUid = Math.Max(data.nextCardUid, maxUid + 1);

            if (data.materials != null)
                foreach (SavedCount m in data.materials)
                    if (m != null)
                        run.Materials.Add(m.id, m.count);

            AddConsumables(run, data.potionIds, resolver);
            AddConsumables(run, data.foodIds, resolver);

            run.Wallet.Add(data.credits);
            run.SetMaxHp(Math.Max(1, data.maxHp));
            run.SetHp(data.hp);

            if (data.rng != null)
                run.Rng.RestoreState(new[]
                {
                    Parse(data.rng.map), Parse(data.rng.shuffle), Parse(data.rng.reward), Parse(data.rng.ai),
                    Parse(data.rng.loot)
                });

            run.Phase = Enum.IsDefined(typeof(RunPhase), data.phase) && (RunPhase)data.phase != RunPhase.InCombat
                ? (RunPhase)data.phase
                : RunPhase.Prep;
            return run;
        }

        private static void AddConsumables(RunState run, string[] ids, IRunSaveResolver resolver)
        {
            if (ids == null)
                return;
            foreach (string id in ids)
            {
                IConsumableData item = string.IsNullOrEmpty(id) ? null : resolver.FindConsumable(id);
                if (item != null)
                    run.Consumables.TryAdd(item);
            }
        }

        private static string ToText(ulong v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>A missing or bad value maps to 0, which SeededRandom replaces with its non-zero default.</summary>
        private static ulong Parse(string s) =>
            ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong v) ? v : 0UL;
    }
}
