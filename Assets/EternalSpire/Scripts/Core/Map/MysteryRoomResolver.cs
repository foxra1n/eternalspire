using System;
using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Rng;
using EternalSpire.Run;

namespace EternalSpire.Map
{
    /// <summary>What a "?" room turned out to be.</summary>
    public enum MysteryOutcome
    {
        GoodCredits,
        GoodHeal,
        GoodConsumable,
        GoodCard,
        /// <summary>꽝: nothing happens.</summary>
        Nothing,
        /// <summary>작은 피해: a trap that never kills (HP floors at 1).</summary>
        TrapDamage,
        /// <summary>기습 전투: the caller must start a combat. The resolver does not touch the phase.</summary>
        AmbushCombat
    }

    /// <summary>Weights and amounts. Defaults are the sample tuning; amounts scale with the chapter.</summary>
    public sealed class MysteryRoomConfig
    {
        public int CreditsWeight = 18;
        public int HealWeight = 14;
        public int ConsumableWeight = 14;
        public int CardWeight = 14;
        public int NothingWeight = 14;
        public int TrapWeight = 14;
        public int AmbushWeight = 12;

        /// <summary>Credits = rng[CreditsMin, CreditsMax] + CreditsPerChapter * (chapter - 1).</summary>
        public int CreditsMin = 20;
        public int CreditsMax = 40;
        public int CreditsPerChapter = 15;
        /// <summary>Heal = ceil(MaxHp * HealPercent / 100).</summary>
        public int HealPercent = 25;
        /// <summary>Trap = rng[TrapMin, TrapMax] + TrapPerChapter * (chapter - 1).</summary>
        public int TrapMin = 3;
        public int TrapMax = 6;
        public int TrapPerChapter = 2;

        public int WeightOf(MysteryOutcome outcome)
        {
            switch (outcome)
            {
                case MysteryOutcome.GoodCredits: return CreditsWeight;
                case MysteryOutcome.GoodHeal: return HealWeight;
                case MysteryOutcome.GoodConsumable: return ConsumableWeight;
                case MysteryOutcome.GoodCard: return CardWeight;
                case MysteryOutcome.Nothing: return NothingWeight;
                case MysteryOutcome.TrapDamage: return TrapWeight;
                case MysteryOutcome.AmbushCombat: return AmbushWeight;
                default: return 0;
            }
        }
    }

    /// <summary>Content the room may grant. Empty pools turn that outcome into GoodCredits.</summary>
    public sealed class MysteryRoomPool
    {
        public IReadOnlyList<IConsumableData> Consumables { get; }
        public IReadOnlyList<ICardData> Cards { get; }

        public MysteryRoomPool(IReadOnlyList<IConsumableData> consumables = null, IReadOnlyList<ICardData> cards = null)
        {
            Consumables = consumables ?? Array.Empty<IConsumableData>();
            Cards = cards ?? Array.Empty<ICardData>();
        }
    }

    public sealed class MysteryResult
    {
        public MysteryOutcome Outcome { get; internal set; }
        public int CreditsGained { get; internal set; }
        public int HpHealed { get; internal set; }
        public int HpLost { get; internal set; }
        /// <summary>The rolled consumable (also set when the slots were full and it was not granted).</summary>
        public IConsumableData Consumable { get; internal set; }
        /// <summary>False when the slots were full: UI must offer replace/discard (never drop silently).</summary>
        public bool ConsumableGranted { get; internal set; }
        public CardInstance CardAdded { get; internal set; }
        public bool StartsCombat => Outcome == MysteryOutcome.AmbushCombat;
    }

    /// <summary>
    /// Deterministic "?" room. Every roll comes from RunState.Rng.Reward in a fixed order (outcome, then amount/pick),
    /// so the same seed and call order always give the same result. All state changes go through RunState APIs.
    /// </summary>
    public static class MysteryRoomResolver
    {
        private static readonly MysteryOutcome[] Order =
        {
            MysteryOutcome.GoodCredits, MysteryOutcome.GoodHeal, MysteryOutcome.GoodConsumable, MysteryOutcome.GoodCard,
            MysteryOutcome.Nothing, MysteryOutcome.TrapDamage, MysteryOutcome.AmbushCombat
        };

        /// <summary>Pure weighted roll (one Next call).</summary>
        public static MysteryOutcome Roll(SeededRandom rng, MysteryRoomConfig config = null)
        {
            if (rng == null)
                throw new ArgumentNullException(nameof(rng));
            config = config ?? new MysteryRoomConfig();
            int total = 0;
            foreach (MysteryOutcome o in Order)
                total += Math.Max(0, config.WeightOf(o));
            if (total <= 0)
                return MysteryOutcome.Nothing;

            int roll = rng.Next(total);
            foreach (MysteryOutcome o in Order)
            {
                int w = Math.Max(0, config.WeightOf(o));
                if (roll < w)
                    return o;
                roll -= w;
            }
            return MysteryOutcome.Nothing;
        }

        /// <summary>Rolls and applies the room. Not allowed in combat.</summary>
        public static MysteryResult Resolve(RunState run, MysteryRoomPool pool = null, MysteryRoomConfig config = null)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            if (run.InCombat)
                throw new InvalidOperationException("Mystery rooms resolve out of combat.");
            config = config ?? new MysteryRoomConfig();
            pool = pool ?? new MysteryRoomPool();
            SeededRandom rng = run.Rng.Reward;
            int chapterStep = Math.Max(0, run.Chapter - 1);

            MysteryOutcome outcome = Roll(rng, config);
            if (outcome == MysteryOutcome.GoodConsumable && pool.Consumables.Count == 0 ||
                outcome == MysteryOutcome.GoodCard && pool.Cards.Count == 0)
                outcome = MysteryOutcome.GoodCredits;

            var result = new MysteryResult { Outcome = outcome };
            switch (outcome)
            {
                case MysteryOutcome.GoodCredits:
                {
                    int lo = Math.Max(0, Math.Min(config.CreditsMin, config.CreditsMax));
                    int hi = Math.Max(lo, config.CreditsMax);
                    int credits = rng.Next(lo, hi + 1) + config.CreditsPerChapter * chapterStep;
                    run.Wallet.Add(credits);
                    result.CreditsGained = credits;
                    break;
                }
                case MysteryOutcome.GoodHeal:
                {
                    int amount = (int)Math.Ceiling(run.MaxHp * Math.Max(0, config.HealPercent) / 100.0);
                    result.HpHealed = run.Heal(amount);
                    break;
                }
                case MysteryOutcome.GoodConsumable:
                {
                    IConsumableData item = pool.Consumables[rng.Next(pool.Consumables.Count)];
                    result.Consumable = item;
                    result.ConsumableGranted = run.Consumables.TryAdd(item);
                    break;
                }
                case MysteryOutcome.GoodCard:
                {
                    ICardData card = pool.Cards[rng.Next(pool.Cards.Count)];
                    result.CardAdded = run.AddCard(card);
                    break;
                }
                case MysteryOutcome.TrapDamage:
                {
                    int lo = Math.Max(0, Math.Min(config.TrapMin, config.TrapMax));
                    int hi = Math.Max(lo, config.TrapMax);
                    int damage = rng.Next(lo, hi + 1) + config.TrapPerChapter * chapterStep;
                    int before = run.Hp;
                    run.SetHp(Math.Max(Math.Min(1, before), before - damage));
                    result.HpLost = before - run.Hp;
                    break;
                }
            }
            return result;
        }
    }
}
