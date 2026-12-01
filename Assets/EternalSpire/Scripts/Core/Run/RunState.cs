using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Map;
using EternalSpire.Rng;

namespace EternalSpire.Run
{
    public enum RunPhase
    {
        /// <summary>Between rooms, choosing an exit.</summary>
        Map,
        /// <summary>Before leaving a room: gear, evolution and eating allowed.</summary>
        Prep,
        InCombat,
        Reward,
        Shop,
        Rest,
        Event,
        Ended
    }

    // ───────────────────────────── Wallet ─────────────────────────────

    public sealed class Wallet
    {
        public int Credits { get; private set; }

        public Wallet(int credits = 0) { Credits = Math.Max(0, credits); }

        public void Add(int amount) => Credits += Math.Max(0, amount);

        public bool CanAfford(int price) => price >= 0 && Credits >= price;

        public bool TrySpend(int price)
        {
            if (!CanAfford(price))
                return false;
            Credits -= price;
            return true;
        }
    }

    // ───────────────────────────── Equipment ─────────────────────────────

    public enum EquipSlot
    {
        Weapon,
        Body,
        Head,
        Arm,
        Leg
    }

    /// <summary>
    /// ER-style tiers. The live ladder is Rare (starting gear) → Epic (보라) → Legend (노랑, Ch.1-2 target)
    /// → Blood (혈템/빨강, Ch.3+). Common/Uncommon/Mythic are legacy values kept so serialized assets stay valid.
    /// </summary>
    public enum EquipmentGrade
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legend,
        Mythic,
        Blood
    }

    public static class EquipmentRules
    {
        public const int BloodMinChapter = 3;
        public const int MythicMinChapter = 2;

        /// <summary>Earliest chapter an item of this grade may be equipped or rolled.</summary>
        public static int MinChapterFor(EquipmentGrade grade)
        {
            switch (grade)
            {
                case EquipmentGrade.Blood: return BloodMinChapter;
                case EquipmentGrade.Mythic: return MythicMinChapter;
                default: return 1;
            }
        }

        /// <summary>Chapter 0 (before BeginChapter) counts as chapter 1.</summary>
        public static bool IsGradeAllowed(EquipmentGrade grade, int chapter) => Math.Max(1, chapter) >= MinChapterFor(grade);
    }

    public interface IEquipmentData
    {
        string Id { get; }
        string NameKey { get; }
        EquipSlot Slot { get; }
        EquipmentGrade Grade { get; }
        /// <summary>Weapon only: the card the D (weapon skill) slot resolves to. Null otherwise.</summary>
        ICardData WeaponSkillCard { get; }
        /// <summary>Heroes allowed to equip it; empty = everyone.</summary>
        IReadOnlyList<CharacterTag> AllowedFor { get; }
        /// <summary>Added to the run's max HP while equipped.</summary>
        int MaxHpBonus { get; }
        /// <summary>Flat bonus added to every player attack hit.</summary>
        int DamageBonus { get; }
        /// <summary>Extra energy at the start of every player turn.</summary>
        int EnergyBonus { get; }
    }

    public enum EquipFail
    {
        None,
        InCombat,
        NotAllowedForCharacter,
        Null,
        /// <summary>The item's grade is not unlocked in this chapter (e.g. Blood before chapter 3).</summary>
        GradeLocked,
        /// <summary>The run is over (RunPhase.Ended).</summary>
        RunEnded
    }

    public enum EvolveFail
    {
        None,
        Null,
        InCombat,
        NotEquipped,
        NoMaterial,
        ChapterLocked,
        NoValidResult,
        /// <summary>The run is over (RunPhase.Ended).</summary>
        RunEnded
    }

    public sealed class Loadout
    {
        private readonly IEquipmentData[] slots = new IEquipmentData[Enum.GetValues(typeof(EquipSlot)).Length];

        /// <summary>Raised after any slot changes, so RunState can re-derive max HP.</summary>
        public event Action Changed;

        public IEquipmentData Get(EquipSlot slot) => slots[(int)slot];
        public IEquipmentData Weapon => Get(EquipSlot.Weapon);
        public IEnumerable<IEquipmentData> Equipped => slots.Where(s => s != null);

        public int TotalMaxHpBonus => Equipped.Sum(e => e.MaxHpBonus);
        public int TotalDamageBonus => Equipped.Sum(e => e.DamageBonus);
        public int TotalEnergyBonus => Equipped.Sum(e => e.EnergyBonus);

        public static bool IsAllowedFor(IEquipmentData item, CharacterTag hero) =>
            item != null && (item.AllowedFor == null || item.AllowedFor.Count == 0 || item.AllowedFor.Contains(hero));

        /// <summary>Gear changes are locked while in combat. The replaced item is returned in previous.</summary>
        public EquipFail TryEquip(IEquipmentData item, RunPhase phase, CharacterTag hero, out IEquipmentData previous)
        {
            previous = null;
            if (item == null)
                return EquipFail.Null;
            if (phase == RunPhase.InCombat)
                return EquipFail.InCombat;
            if (!IsAllowedFor(item, hero))
                return EquipFail.NotAllowedForCharacter;

            previous = slots[(int)item.Slot];
            slots[(int)item.Slot] = item;
            Changed?.Invoke();
            return EquipFail.None;
        }

        public bool TryUnequip(EquipSlot slot, RunPhase phase, out IEquipmentData removed)
        {
            removed = null;
            if (phase == RunPhase.InCombat || slots[(int)slot] == null)
                return false;
            removed = slots[(int)slot];
            slots[(int)slot] = null;
            Changed?.Invoke();
            return true;
        }
    }

    public sealed class MaterialBag
    {
        private readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        public IReadOnlyDictionary<string, int> Counts => counts;

        public int Count(string materialId) =>
            materialId != null && counts.TryGetValue(materialId, out int n) ? n : 0;

        public void Add(string materialId, int amount = 1)
        {
            if (string.IsNullOrEmpty(materialId) || amount <= 0)
                return;
            counts[materialId] = Count(materialId) + amount;
        }

        public bool TryConsume(string materialId, int amount = 1)
        {
            if (amount <= 0 || Count(materialId) < amount)
                return false;
            int left = counts[materialId] - amount;
            if (left == 0)
                counts.Remove(materialId);
            else
                counts[materialId] = left;
            return true;
        }
    }

    // ───────────────────────────── Consumables ─────────────────────────────

    public enum ConsumableKind
    {
        Potion,
        Food
    }

    public enum UseWindow
    {
        InCombatPlayerTurn,
        OutOfCombat,
        Both
    }

    public interface IConsumableData
    {
        string Id { get; }
        string NameKey { get; }
        ConsumableKind Kind { get; }
        /// <summary>Ignored for Food: food is always out-of-combat only.</summary>
        UseWindow Window { get; }
        /// <summary>HP restored when used out of combat (food).</summary>
        int Heal { get; }
        /// <summary>Effects run through the combat queue when used in combat (potions).</summary>
        IReadOnlyList<IEffect> Effects { get; }
    }

    public enum ConsumableFail
    {
        None,
        Null,
        /// <summary>The slots for this kind are full. UI must offer replace/discard; never drop silently.</summary>
        Full,
        BadSlot,
        /// <summary>Food in combat, or a potion outside its window.</summary>
        WrongPhase,
        FullHp,
        NoCombat
    }

    /// <summary>
    /// Carried potions and food. Every grant path (shop, event, rest, reward) must go through TryAdd,
    /// which enforces the hard food cap of 2. Food can only be eaten while RunPhase != InCombat.
    /// </summary>
    public sealed class ConsumableSlots
    {
        public const int FoodCap = 2;
        public const int DefaultPotionCap = 3;

        private readonly List<IConsumableData> potions = new List<IConsumableData>();
        private readonly List<IConsumableData> food = new List<IConsumableData>();

        public int PotionCap { get; }
        public IReadOnlyList<IConsumableData> Potions => potions;
        public IReadOnlyList<IConsumableData> Food => food;

        public ConsumableSlots(int potionCap = DefaultPotionCap)
        {
            PotionCap = Math.Max(0, potionCap);
        }

        public int CapFor(ConsumableKind kind) => kind == ConsumableKind.Food ? FoodCap : PotionCap;
        public IReadOnlyList<IConsumableData> SlotsFor(ConsumableKind kind) => kind == ConsumableKind.Food ? food : potions;
        public bool IsFull(ConsumableKind kind) => SlotsFor(kind).Count >= CapFor(kind);

        /// <summary>Check before charging credits in a shop.</summary>
        public bool CanAdd(IConsumableData item) => item != null && !IsFull(item.Kind);

        public bool TryAdd(IConsumableData item, out ConsumableFail fail)
        {
            if (item == null)
            {
                fail = ConsumableFail.Null;
                return false;
            }
            if (IsFull(item.Kind))
            {
                fail = ConsumableFail.Full;
                return false;
            }
            (item.Kind == ConsumableKind.Food ? food : potions).Add(item);
            fail = ConsumableFail.None;
            return true;
        }

        public bool TryAdd(IConsumableData item) => TryAdd(item, out _);

        /// <summary>Removes an item (discard/replace prompt).</summary>
        public bool TryDiscard(ConsumableKind kind, int index)
        {
            List<IConsumableData> list = kind == ConsumableKind.Food ? food : potions;
            if (index < 0 || index >= list.Count)
                return false;
            list.RemoveAt(index);
            return true;
        }

        public static bool CanUseIn(IConsumableData item, RunPhase phase)
        {
            if (item == null)
                return false;
            bool inCombat = phase == RunPhase.InCombat;
            if (item.Kind == ConsumableKind.Food)
                return !inCombat;
            switch (item.Window)
            {
                case UseWindow.InCombatPlayerTurn: return inCombat;
                case UseWindow.OutOfCombat: return !inCombat;
                default: return true;
            }
        }

        /// <summary>Eat food: only out of combat and below max HP. Heals and frees the slot.</summary>
        public bool TryEat(int index, RunState run, out ConsumableFail fail)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            if (index < 0 || index >= food.Count)
            {
                fail = ConsumableFail.BadSlot;
                return false;
            }
            if (run.Phase == RunPhase.InCombat)
            {
                fail = ConsumableFail.WrongPhase;
                return false;
            }
            if (run.Hp >= run.MaxHp)
            {
                fail = ConsumableFail.FullHp;
                return false;
            }

            IConsumableData item = food[index];
            food.RemoveAt(index);
            run.Heal(item.Heal);
            fail = ConsumableFail.None;
            return true;
        }

        /// <summary>Drink a potion during the player's input phase. Its effects go through the combat queue.</summary>
        public bool TryUsePotion(int index, RunState run, CombatContext combat, Combatant target, out ConsumableFail fail)
        {
            if (index < 0 || index >= potions.Count)
            {
                fail = ConsumableFail.BadSlot;
                return false;
            }
            IConsumableData item = potions[index];
            RunPhase phase = run?.Phase ?? (combat != null ? RunPhase.InCombat : RunPhase.Map);
            if (!CanUseIn(item, phase))
            {
                fail = ConsumableFail.WrongPhase;
                return false;
            }

            if (phase == RunPhase.InCombat)
            {
                if (combat == null)
                {
                    fail = ConsumableFail.NoCombat;
                    return false;
                }
                if (combat.Phase != CombatPhase.PlayerInput)
                {
                    fail = ConsumableFail.WrongPhase;
                    return false;
                }
                potions.RemoveAt(index);
                combat.TryApplyExternalEffects(item.Effects ?? Array.Empty<IEffect>(), target);
            }
            else
            {
                potions.RemoveAt(index);
                run?.Heal(item.Heal);
            }

            fail = ConsumableFail.None;
            return true;
        }
    }

    // ───────────────────────────── Run root ─────────────────────────────

    /// <summary>
    /// One run's state, passed explicitly (never static). Holds no engine objects.
    /// Saves should store def ids and re-hydrate through the Data layer's database.
    /// </summary>
    public sealed partial class RunState
    {
        private int nextCardUid = 1;

        public int Seed { get; }
        public RngStreams Rng { get; }
        public string CharacterId { get; set; }
        public CharacterTag Hero { get; set; }
        public int Chapter { get; private set; }
        /// <summary>Hero max HP before gear.</summary>
        public int BaseMaxHp { get; private set; }
        /// <summary>BaseMaxHp + Loadout.TotalMaxHpBonus (min 1).</summary>
        public int MaxHp => Math.Max(1, BaseMaxHp + Loadout.TotalMaxHpBonus);
        public int Hp { get; private set; }
        public RunPhase Phase { get; set; } = RunPhase.Prep;

        public Wallet Wallet { get; } = new Wallet();
        public Loadout Loadout { get; } = new Loadout();
        public MaterialBag Materials { get; } = new MaterialBag();
        public ConsumableSlots Consumables { get; } = new ConsumableSlots();
        public List<CardInstance> Deck { get; } = new List<CardInstance>();
        public ChapterProgress MapProgress { get; private set; }

        public RunState(int seed, CharacterTag hero, int maxHp)
        {
            if (maxHp <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxHp));
            Seed = seed;
            Rng = new RngStreams(seed);
            Hero = hero;
            BaseMaxHp = maxHp;
            Hp = maxHp;
            lastMaxHp = MaxHp;
            Loadout.Changed += OnLoadoutChanged;
        }

        private int lastMaxHp;

        /// <summary>Gear that raises max HP heals by the same amount; gear that lowers it only clamps.</summary>
        private void OnLoadoutChanged() => ApplyMaxHpChange();

        private void ApplyMaxHpChange()
        {
            int max = MaxHp;
            int delta = max - lastMaxHp;
            if (delta > 0)
                Hp += delta;
            Hp = Math.Max(0, Math.Min(max, Hp));
            lastMaxHp = max;
        }

        public bool InCombat => Phase == RunPhase.InCombat;

        public CardInstance AddCard(ICardData def)
        {
            var card = new CardInstance(nextCardUid++, def);
            Deck.Add(card);
            return card;
        }

        public bool RemoveCard(int uid) => Deck.RemoveAll(c => c.Uid == uid) > 0;

        /// <summary>Chapter routes come from a forked Map stream, so other RNG use never changes the map.</summary>
        public ChapterProgress BeginChapter(int chapter)
        {
            Chapter = chapter;
            ChapterRoute route = ChapterRouteGenerator.Generate(chapter, Rng.Fork(RngStream.Map, chapter), Seed);
            MapProgress = new ChapterProgress(route);
            Phase = RunPhase.Prep;
            return MapProgress;
        }

        public int Heal(int amount)
        {
            if (amount <= 0)
                return 0;
            int before = Hp;
            Hp = Math.Min(MaxHp, Hp + amount);
            return Hp - before;
        }

        public void SetHp(int hp) => Hp = Math.Max(0, Math.Min(MaxHp, hp));

        /// <summary>Sets the total max HP (gear included) by adjusting the base. Hp is clamped, never raised.</summary>
        public void SetMaxHp(int maxHp)
        {
            BaseMaxHp = Math.Max(1, maxHp) - Loadout.TotalMaxHpBonus;
            Hp = Math.Min(Hp, MaxHp);
            lastMaxHp = MaxHp;
        }

        // ───────────── Gear ─────────────

        /// <summary>Equip with the chapter grade gate (Blood needs chapter 3). Max HP / Hp follow automatically.</summary>
        public EquipFail TryEquip(IEquipmentData item, out IEquipmentData previous)
        {
            previous = null;
            if (item == null)
                return EquipFail.Null;
            if (Phase == RunPhase.Ended)
                return EquipFail.RunEnded;
            if (!EquipmentRules.IsGradeAllowed(item.Grade, Chapter))
                return EquipFail.GradeLocked;
            return Loadout.TryEquip(item, Phase, Hero, out previous);
        }

        public bool TryUnequip(EquipSlot slot, out IEquipmentData removed)
        {
            removed = null;
            return Phase != RunPhase.Ended && Loadout.TryUnequip(slot, Phase, out removed);
        }

        /// <summary>Candidates this hero may roll from an evolution right now (slot, hero and grade gates).</summary>
        public List<IEquipmentData> ValidEvolutionResults(IEquipmentData from, IEnumerable<IEquipmentData> candidates)
        {
            var valid = new List<IEquipmentData>();
            if (from == null || candidates == null)
                return valid;
            foreach (IEquipmentData item in candidates)
            {
                if (item != null && item.Slot == from.Slot && Loadout.IsAllowedFor(item, Hero) &&
                    EquipmentRules.IsGradeAllowed(item.Grade, Chapter))
                    valid.Add(item);
            }
            return valid;
        }

        /// <summary>Gear equip/evolution window: any phase except InCombat and Ended (after combat/Prep, Rest, Shop...).</summary>
        public bool CanChangeGear => Phase != RunPhase.InCombat && Phase != RunPhase.Ended;

        /// <summary>
        /// Evolves the equipped from-item with one material: out of combat only, from must be equipped, the material
        /// must be owned and unlocked (minChapter), and at least one candidate must pass the gates. Multiple valid
        /// results are rolled on the Loot stream. Consumes the material and equips the result atomically.
        /// </summary>
        public EvolveFail TryEvolve(IEquipmentData from, string materialId, int materialMinChapter,
            IEnumerable<IEquipmentData> candidates, out IEquipmentData result)
        {
            result = null;
            if (from == null || string.IsNullOrEmpty(materialId))
                return EvolveFail.Null;
            if (Phase == RunPhase.InCombat)
                return EvolveFail.InCombat;
            if (Phase == RunPhase.Ended)
                return EvolveFail.RunEnded;
            if (Loadout.Get(from.Slot)?.Id != from.Id)
                return EvolveFail.NotEquipped;
            if (Math.Max(1, Chapter) < materialMinChapter)
                return EvolveFail.ChapterLocked;
            if (Materials.Count(materialId) <= 0)
                return EvolveFail.NoMaterial;

            List<IEquipmentData> valid = ValidEvolutionResults(from, candidates);
            if (valid.Count == 0)
                return EvolveFail.NoValidResult;

            IEquipmentData pick = valid.Count == 1 ? valid[0] : valid[Rng.Loot.Next(valid.Count)];
            if (TryEquip(pick, out _) != EquipFail.None)
                return EvolveFail.NoValidResult;
            Materials.TryConsume(materialId);
            result = pick;
            return EvolveFail.None;
        }

        /// <summary>Builds a combat from the run deck (cloned) and enters InCombat.</summary>
        public CombatContext BeginCombat(IEnumerable<EnemyCombatant> enemies, CharacterMechanic mechanic = null,
            CombatConfig config = null)
        {
            if (Phase == RunPhase.InCombat)
                throw new InvalidOperationException("Already in combat.");
            var player = new Combatant(CharacterId ?? Hero.ToString(), MaxHp, Hp);
            var combat = new CombatContext(player, enemies, Deck, Rng, mechanic, config, Loadout);
            Phase = RunPhase.InCombat;
            return combat;
        }

        /// <summary>Copies HP back and leaves combat (Reward on victory, Ended on defeat).</summary>
        public void EndCombat(CombatContext combat)
        {
            if (combat == null)
                throw new ArgumentNullException(nameof(combat));
            SetHp(combat.Player.Hp);
            Phase = combat.Phase == CombatPhase.Defeat || Hp <= 0 ? RunPhase.Ended : RunPhase.Reward;
        }
    }
}
