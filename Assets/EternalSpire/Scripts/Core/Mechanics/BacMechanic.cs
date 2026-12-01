using System;
using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Effects;

namespace EternalSpire.Combat
{
    /// <summary>
    /// Li Dailin (리다이린). BAC 0..5.
    /// - 술 마시기 (DrinkEffect / drinkCardId): +BAC, unplayable while DrinkBlockedThisTurn.
    /// - Drunken attacks with BAC >= 1: BeforePlay spends 1 BAC, the card gets +DrunkenBonusDamage per hit and 2 hits.
    /// - Reaching 5 (overdrunk): seals every non-Token card in hand and every non-Token card drawn for the rest of
    ///   the turn, including her R; adds the 취권 연타 tokens; drinking is blocked next turn. Seals clear at turn end.
    /// - R 취호격파산 (DrunkenUltimateEffect): consumes all BAC n, deals n hits, cancels the target's intent if n >= 3.
    /// - Chains (DrunkenChainEffect, 호연각 1타 -> 2타 -> 3타): the follow-up is a Token (never sealed, never spends BAC)
    ///   that inherits the opener's empowerment via CardInstance.InheritedDrunken.
    /// </summary>
    public sealed class BacMechanic : CharacterMechanic
    {
        public const int MaxBac = 5;
        public const int DefaultDrunkenBonusDamage = 3;
        public const int DrunkenHits = 2;

        private readonly Func<ICardData> overdrunkToken;
        private readonly int tokenCount;
        private readonly string drinkCardId;
        private readonly Func<string, ICardData> cardLookup;
        private CardInstance drunkenCard;

        public int Bac { get; private set; }
        public bool OverdrunkThisTurn { get; private set; }
        public bool DrinkBlockedThisTurn { get; private set; }
        public bool DrinkBlockedNextTurn { get; private set; }
        /// <summary>Flat per-hit bonus for a Drunken attack that consumed BAC.</summary>
        public int DrunkenBonusDamage { get; set; } = DefaultDrunkenBonusDamage;

        /// <param name="overdrunkToken">Token card added on overdrink (취권 연타); null for none.</param>
        /// <param name="drinkCardId">Card id of 술 마시기, blocked the turn after overdrinking.</param>
        /// <param name="cardLookup">Resolves chain follow-up cards by id (호연각 2타/3타); null disables chains.</param>
        public BacMechanic(Func<ICardData> overdrunkToken = null, int tokenCount = 5, string drinkCardId = "li_drink",
            Func<string, ICardData> cardLookup = null)
        {
            this.overdrunkToken = overdrunkToken;
            this.tokenCount = tokenCount;
            this.drinkCardId = drinkCardId;
            this.cardLookup = cardLookup;
        }

        public override void OnTurnStart(CombatContext combat)
        {
            DrinkBlockedThisTurn = DrinkBlockedNextTurn;
            DrinkBlockedNextTurn = false;
            OverdrunkThisTurn = false;
        }

        public override void OnTurnEnd(CombatContext combat)
        {
            foreach (CardInstance card in combat.Hand)
                card.Sealed = false;
        }

        public bool IsDrinkCard(CardInstance card)
        {
            if (card == null)
                return false;
            if (card.Def.Id == drinkCardId)
                return true;
            return HasEffect<DrinkEffect>(card);
        }

        public override PlayFail CanPlay(CardInstance card, CombatContext combat)
        {
            if (DrinkBlockedThisTurn && IsDrinkCard(card))
                return PlayFail.BlockedByMechanic;
            return PlayFail.None;
        }

        public override void BeforePlay(CardInstance card, CombatContext combat)
        {
            drunkenCard = null;
            if (card.InheritedDrunken)
                drunkenCard = card; // chain follow-up: empowered for free
            else if (card.Def.Type == CardType.Attack && card.Has(CardKeywords.Drunken)
                     && !HasEffect<DrunkenUltimateEffect>(card) && SpendGauge(1) == 1)
                drunkenCard = card;
        }

        public override void AfterPlay(CardInstance card, CombatContext combat)
        {
            if (drunkenCard == card)
                drunkenCard = null;
        }

        /// <summary>True while the given card is resolving with a consumed BAC point.</summary>
        public bool IsDrunkenActive(CardInstance card) => card != null && drunkenCard == card;

        public override int ModifyHits(int hits, EffectContext context) =>
            IsDrunkenActive(context.Card) ? Math.Max(hits, DrunkenHits) : hits;

        public override int ModifyOutgoing(int damage, CardInstance card, CombatContext combat) =>
            IsDrunkenActive(card) ? damage + DrunkenBonusDamage : damage;

        /// <summary>
        /// Adds the chain follow-up card to hand. Empowered = the current link resolved with BAC, so the follow-up
        /// inherits bonus damage + 2 hits without spending BAC. Returns null when the id is unknown.
        /// </summary>
        public CardInstance SpawnChainCard(CombatContext combat, string cardId, bool empowered)
        {
            ICardData def = string.IsNullOrEmpty(cardId) ? null : cardLookup?.Invoke(cardId);
            if (def == null)
                return null;
            CardInstance card = combat.AddToHand(def);
            card.InheritedDrunken = empowered;
            return card;
        }

        /// <summary>술 마시기. Returns false (no BAC gained) while drinking is blocked this turn.</summary>
        public bool TryDrink(CombatContext combat, int amount)
        {
            if (DrinkBlockedThisTurn)
                return false;
            GainGauge(combat, amount);
            return true;
        }

        /// <summary>Overdrinks only on the transition to MaxBac, at most once per turn.</summary>
        public override void GainGauge(CombatContext combat, int amount)
        {
            if (amount <= 0)
                return;
            int before = Bac;
            Bac = Math.Min(MaxBac, Bac + amount);
            if (before < MaxBac && Bac >= MaxBac && !OverdrunkThisTurn)
                Overdrink(combat);
        }

        /// <summary>Spends up to amount BAC (int.MaxValue = all). Returns what was spent.</summary>
        public int SpendGauge(int amount)
        {
            int spent = Math.Min(Bac, Math.Max(0, amount));
            Bac -= spent;
            return spent;
        }

        private void Overdrink(CombatContext combat)
        {
            OverdrunkThisTurn = true;
            DrinkBlockedNextTurn = true;
            combat.SealNonTokenCardsThisTurn();
            if (overdrunkToken == null)
                return;
            for (int i = 0; i < tokenCount; i++)
                combat.AddToHand(overdrunkToken());
        }

        public override MechanicView Snapshot() => new MechanicView(Bac, MaxBac, OverdrunkThisTurn);

        internal static bool HasEffect<T>(CardInstance card) where T : IEffect
        {
            IReadOnlyList<IEffect> effects = card?.Def.Effects;
            if (effects == null)
                return false;
            foreach (IEffect effect in effects)
            {
                if (effect is T)
                    return true;
            }
            return false;
        }
    }
}

namespace EternalSpire.Effects
{
    using EternalSpire.Combat;

    /// <summary>술 마시기: +Amount BAC unless drinking is blocked this turn. No-op for other heroes.</summary>
    [Serializable]
    public sealed class DrinkEffect : IEffect
    {
        public int Amount = 1;

        public DrinkEffect() { }
        public DrinkEffect(int amount) { Amount = amount; }

        public void Apply(EffectContext context)
        {
            int amount = Amount;
            context.Combat.Queue.Enqueue(new LambdaAction(c => (c.Mechanic as BacMechanic)?.TryDrink(c, amount)));
        }
    }

    /// <summary>
    /// Li chain link (호연각 1타 -> 2타 -> 3타): adds NextCardId to hand after the card's damage. The follow-up inherits
    /// this card's empowerment: if this link resolved with BAC (spent or inherited), the next one is empowered too.
    /// Put it after the damage effect. No-op for other heroes.
    /// </summary>
    [Serializable]
    public sealed class DrunkenChainEffect : IEffect
    {
        public string NextCardId;

        public DrunkenChainEffect() { }
        public DrunkenChainEffect(string nextCardId) { NextCardId = nextCardId; }

        public void Apply(EffectContext context)
        {
            if (!(context.Combat.Mechanic is BacMechanic bac))
                return;
            bool empowered = bac.IsDrunkenActive(context.Card);
            string next = NextCardId;
            context.Combat.Queue.Enqueue(new LambdaAction(c => bac.SpawnChainCard(c, next, empowered)));
        }
    }

    /// <summary>
    /// Applies a status only when the card resolves drunken-empowered (BAC was spent on this play, or inherited).
    /// Li E 술 뿌리기: Weak 1 to every enemy when drunk. Put it after the damage effect. No-op for other heroes.
    /// </summary>
    [Serializable]
    public sealed class DrunkenStatusEffect : IEffect
    {
        public string StatusId;
        public int Stacks = 1;
        public int Duration = 1;
        public TargetMode Target = TargetMode.AllEnemies;

        public DrunkenStatusEffect() { }

        public DrunkenStatusEffect(string statusId, int stacks, int duration, TargetMode target = TargetMode.AllEnemies)
        {
            StatusId = statusId;
            Stacks = stacks;
            Duration = duration;
            Target = target;
        }

        public void Apply(EffectContext context)
        {
            if (!(context.Combat.Mechanic is BacMechanic bac) || !bac.IsDrunkenActive(context.Card))
                return;
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new ApplyStatusAction(target, StatusId, Stacks, Duration));
        }
    }

    /// <summary>
    /// Li R 취호격파산: consumes all BAC (n) when played and deals max(MinHits, n) hits of DamagePerHit.
    /// If n >= CancelThreshold the target's intent is cancelled for this round (bosses with CancelImmune ignore it,
    /// except Charge / Heavy Slam intents, which are always interruptible).
    /// </summary>
    [Serializable]
    public sealed class DrunkenUltimateEffect : IEffect
    {
        public int DamagePerHit = 6;
        public int MinHits = 1;
        public int CancelThreshold = 3;

        public DrunkenUltimateEffect() { }

        public DrunkenUltimateEffect(int damagePerHit, int cancelThreshold = 3, int minHits = 1)
        {
            DamagePerHit = damagePerHit;
            CancelThreshold = cancelThreshold;
            MinHits = minHits;
        }

        public void Apply(EffectContext context)
        {
            int consumed = (context.Combat.Mechanic as BacMechanic)?.SpendGauge(int.MaxValue) ?? 0;
            int hits = Math.Max(MinHits, consumed);
            int bonus = context.Card?.TempDamageBonus ?? 0;
            Combatant target = context.Target;
            if (target == null)
                return;
            for (int i = 0; i < hits; i++)
                context.Combat.Queue.Enqueue(new DamageAction(context.Source, target, DamagePerHit + bonus, context.Card));
            if (consumed >= CancelThreshold && target is EnemyCombatant enemy)
                context.Combat.Queue.Enqueue(new LambdaAction(_ =>
                {
                    if (!enemy.IsDead)
                        enemy.TryCancelIntent();
                }));
        }
    }
}
