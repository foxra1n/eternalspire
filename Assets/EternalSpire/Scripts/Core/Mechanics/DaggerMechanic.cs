using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;

namespace EternalSpire.Combat
{
    /// <summary>
    /// Shoichi (쇼이치). DropDagger(n) adds n 비약 Timed tokens to hand, each living TimedSeconds on the
    /// combat-owned clock. A 비약's damage is base * Decay(remaining / total) (linear 1 → 0 by default),
    /// snapshotted when it is played (expiry wins at Now >= ExpiresAt and sends it to Exhaust; see CombatContext).
    /// Passive 부당이득: PassiveStacks (0..4); reaching MaxPassiveStacks (5) spends 5 and drops a free 비약.
    /// </summary>
    public sealed class DaggerMechanic : CharacterMechanic
    {
        public const float DefaultTimedSeconds = 3.0f;
        /// <summary>Default damage multiplier when the dagger is about to expire.</summary>
        public const double DefaultMinMultiplier = 0.0;
        /// <summary>부당이득: stacks needed for a free 비약.</summary>
        public const int MaxPassiveStacks = 5;

        private readonly Func<ICardData> daggerCard;
        private readonly string daggerId;
        private readonly double timedSeconds;
        private readonly Func<double, double> decay;
        private readonly Func<string, ICardData> cardLookup;
        private readonly Dictionary<CardInstance, double> playSnapshots = new Dictionary<CardInstance, double>();

        public int DaggersRecoveredThisTurn { get; private set; }
        public int DaggersExpiredThisTurn { get; private set; }
        public int DaggersRecoveredThisCombat { get; private set; }
        /// <summary>부당이득 stacks, always 0..MaxPassiveStacks-1 between actions.</summary>
        public int PassiveStacks { get; private set; }
        /// <summary>Free 비약 granted by 부당이득 this combat.</summary>
        public int FreeBiyakThisCombat { get; private set; }

        /// <param name="daggerCard">Definition of 비약 (should carry Timed, usually Token).</param>
        /// <param name="decay">Maps remaining fraction (1 = fresh, 0 = expiring) to a damage multiplier.
        /// Defaults to a linear 1.0 → DefaultMinMultiplier.</param>
        /// <param name="cardLookup">Resolves other spawned cards by id (단검 분사); null disables SpawnCard.</param>
        public DaggerMechanic(Func<ICardData> daggerCard, double timedSeconds = DefaultTimedSeconds,
            Func<double, double> decay = null, Func<string, ICardData> cardLookup = null)
        {
            if (timedSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(timedSeconds));
            this.daggerCard = daggerCard ?? throw new ArgumentNullException(nameof(daggerCard));
            daggerId = daggerCard().Id;
            this.timedSeconds = timedSeconds;
            this.decay = decay ?? LinearDecay(DefaultMinMultiplier);
            this.cardLookup = cardLookup;
        }

        public double TimedSeconds => timedSeconds;

        public static Func<double, double> LinearDecay(double minMultiplier) =>
            fraction => minMultiplier + (1.0 - minMultiplier) * Clamp01(fraction);

        public override void OnCombatStart(CombatContext combat)
        {
            combat.CardExpired += card =>
            {
                if (IsDagger(card))
                    DaggersExpiredThisTurn++;
            };
        }

        public override void OnTurnStart(CombatContext combat)
        {
            DaggersRecoveredThisTurn = 0;
            DaggersExpiredThisTurn = 0;
            playSnapshots.Clear();
        }

        public bool IsDagger(CardInstance card) =>
            card != null && card.Has(CardKeywords.Timed) && card.Def.Id == daggerId;

        /// <summary>Spawns n daggers in hand with a fresh TimedSeconds lifetime. Returns the cards that reached hand.</summary>
        public List<CardInstance> DropDagger(CombatContext combat, int n)
        {
            var spawned = new List<CardInstance>();
            for (int i = 0; i < n; i++)
            {
                CardInstance card = combat.AddToHand(daggerCard());
                if (!combat.Hand.Contains(card))
                    continue; // hand full: AddToHand already exhausted it
                card.Timer = new TimedState(combat.Now, timedSeconds);
                spawned.Add(card);
            }
            return spawned;
        }

        /// <summary>부당이득: +n stacks; every MaxPassiveStacks spent drops one free 비약. Returns free 비약 dropped.</summary>
        public int AddPassiveStacks(CombatContext combat, int n)
        {
            if (n <= 0)
                return 0;
            PassiveStacks += n;
            int free = 0;
            while (PassiveStacks >= MaxPassiveStacks)
            {
                PassiveStacks -= MaxPassiveStacks;
                free++;
                FreeBiyakThisCombat++;
                DropDagger(combat, 1);
            }
            return free;
        }

        /// <summary>Adds the card with this id to hand (단검 분사). Null if unknown or the hand was full.</summary>
        public CardInstance SpawnCard(CombatContext combat, string cardId)
        {
            ICardData def = string.IsNullOrEmpty(cardId) ? null : cardLookup?.Invoke(cardId);
            if (def == null)
                return null;
            if (def.Id == daggerId)
                return DropDagger(combat, 1).FirstOrDefault();
            CardInstance card = combat.AddToHand(def);
            return combat.Hand.Contains(card) ? card : null;
        }

        /// <summary>Current multiplier for a dagger in hand (1 for anything else). For UI previews.</summary>
        public double CurrentMultiplier(CardInstance card, CombatContext combat)
        {
            if (card?.Timer == null)
                return 1.0;
            return Math.Max(0, decay(card.Timer.Fraction(combat.Now)));
        }

        public override void BeforePlay(CardInstance card, CombatContext combat)
        {
            if (card.Timer == null)
                return;
            playSnapshots[card] = CurrentMultiplier(card, combat);
            if (IsDagger(card))
            {
                DaggersRecoveredThisTurn++;
                DaggersRecoveredThisCombat++;
            }
        }

        public override void AfterPlay(CardInstance card, CombatContext combat) => playSnapshots.Remove(card);

        /// <summary>Multiplier frozen at play time, or null if the card was not a Timed card in flight.</summary>
        public double? SnapshotFor(CardInstance card) =>
            card != null && playSnapshots.TryGetValue(card, out double m) ? m : (double?)null;

        public override int ModifyOutgoing(int damage, CardInstance card, CombatContext combat)
        {
            double? multiplier = SnapshotFor(card);
            if (multiplier == null)
                return damage;
            return Math.Max(0, (int)Math.Floor(damage * multiplier.Value + 1e-9));
        }

        public override MechanicView Snapshot() => new MechanicView(PassiveStacks, MaxPassiveStacks, false);

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}

namespace EternalSpire.Effects
{
    using EternalSpire.Combat;

    /// <summary>Shoichi: drop Count 비약 (3s timed) into hand. No-op for other heroes.</summary>
    [Serializable]
    public sealed class DropDaggerEffect : IEffect
    {
        public int Count = 1;

        public DropDaggerEffect() { }
        public DropDaggerEffect(int count) { Count = count; }

        public void Apply(EffectContext context)
        {
            int count = Count;
            context.Combat.Queue.Enqueue(new LambdaAction(c => (c.Mechanic as DaggerMechanic)?.DropDagger(c, count)));
        }
    }

    /// <summary>Shoichi 부당이득: +Count passive stacks (5 → free 비약). No-op for other heroes.</summary>
    [Serializable]
    public sealed class GainPassiveStackEffect : IEffect
    {
        public int Count = 1;

        public GainPassiveStackEffect() { }
        public GainPassiveStackEffect(int count) { Count = count; }

        public void Apply(EffectContext context)
        {
            int count = Count;
            context.Combat.Queue.Enqueue(new LambdaAction(c => (c.Mechanic as DaggerMechanic)?.AddPassiveStacks(c, count)));
        }
    }

    /// <summary>Shoichi: put the card with CardId into hand (표리 → 단검 분사). No-op for other heroes.</summary>
    [Serializable]
    public sealed class SpawnShoichiCardEffect : IEffect
    {
        public string CardId;

        public SpawnShoichiCardEffect() { }
        public SpawnShoichiCardEffect(string cardId) { CardId = cardId; }

        public void Apply(EffectContext context)
        {
            string id = CardId;
            context.Combat.Queue.Enqueue(new LambdaAction(c => (c.Mechanic as DaggerMechanic)?.SpawnCard(c, id)));
        }
    }

    /// <summary>
    /// Payoff: BaseDamage + PerDagger * DaggersRecoveredThisTurn to every enemy (or the target).
    /// The count is read when the card is played.
    /// </summary>
    [Serializable]
    public sealed class RecoveredDaggerStrikeEffect : IEffect
    {
        public int BaseDamage;
        public int PerDagger = 3;
        public TargetMode Target = TargetMode.AllEnemies;

        public RecoveredDaggerStrikeEffect() { }

        public RecoveredDaggerStrikeEffect(int baseDamage, int perDagger, TargetMode target = TargetMode.AllEnemies)
        {
            BaseDamage = baseDamage;
            PerDagger = perDagger;
            Target = target;
        }

        public void Apply(EffectContext context)
        {
            int recovered = (context.Combat.Mechanic as DaggerMechanic)?.DaggersRecoveredThisTurn ?? 0;
            int amount = BaseDamage + PerDagger * recovered + (context.Card?.TempDamageBonus ?? 0);
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new DamageAction(context.Source, target, amount, context.Card));
        }
    }
}
