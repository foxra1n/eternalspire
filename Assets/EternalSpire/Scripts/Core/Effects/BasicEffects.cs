using System;
using EternalSpire.Cards;
using EternalSpire.Combat;

namespace EternalSpire.Effects
{
    /// <summary>Deals Amount damage Hits times. Each hit is its own queued action and goes through the pipeline.</summary>
    [Serializable]
    public sealed class DealDamageEffect : IEffect
    {
        public int Amount;
        public int Hits = 1;
        public TargetMode Target = TargetMode.Enemy;

        public DealDamageEffect() { }

        public DealDamageEffect(int amount, int hits = 1, TargetMode target = TargetMode.Enemy)
        {
            Amount = amount;
            Hits = hits;
            Target = target;
        }

        public void Apply(EffectContext context)
        {
            int bonus = context.Card?.TempDamageBonus ?? 0;
            int hits = context.Combat.Mechanic.ModifyHits(Math.Max(1, Hits), context);
            for (int i = 0; i < hits; i++)
            {
                foreach (Combatant target in context.ResolveTargets(Target))
                    context.Combat.Queue.Enqueue(new DamageAction(context.Source, target, Amount + bonus, context.Card));
            }
        }
    }

    [Serializable]
    public sealed class GainBlockEffect : IEffect
    {
        public int Amount;

        public GainBlockEffect() { }
        public GainBlockEffect(int amount) { Amount = amount; }

        public void Apply(EffectContext context)
        {
            context.Combat.Queue.Enqueue(new GainBlockAction(context.Source, Amount));
        }
    }

    /// <summary>Applies a status (see StatusIds). Duration -1 = permanent; otherwise ticks at end of the owner's turn.</summary>
    [Serializable]
    public sealed class ApplyStatusEffect : IEffect
    {
        public string StatusId;
        public int Stacks = 1;
        public int Duration = -1;
        public TargetMode Target = TargetMode.Enemy;

        public ApplyStatusEffect() { }

        public ApplyStatusEffect(string statusId, int stacks, int duration, TargetMode target)
        {
            StatusId = statusId;
            Stacks = stacks;
            Duration = duration;
            Target = target;
        }

        public void Apply(EffectContext context)
        {
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new ApplyStatusAction(target, StatusId, Stacks, Duration));
        }
    }

    [Serializable]
    public sealed class DrawCardsEffect : IEffect
    {
        public int Count = 1;

        public DrawCardsEffect() { }
        public DrawCardsEffect(int count) { Count = count; }

        public void Apply(EffectContext context)
        {
            context.Combat.Queue.Enqueue(new DrawAction(Count));
        }
    }

    /// <summary>Draw+discard (Slay the Spire style): the player must discard Count cards from hand before
    /// playing another card or ending the turn. Capped by the hand size, so it never softlocks.</summary>
    [Serializable]
    public sealed class DiscardFromHandEffect : IEffect
    {
        public int Count = 1;

        public DiscardFromHandEffect() { }
        public DiscardFromHandEffect(int count = 1) { Count = count; }

        public void Apply(EffectContext context)
        {
            int count = Count;
            context.Combat.Queue.Enqueue(new LambdaAction(c => c.RequestDiscard(count)));
        }
    }

    /// <summary>Adds to the hero's gauge (Li BAC, Eva VF). No-op for mechanics without a gauge.</summary>
    [Serializable]
    public sealed class GainGaugeEffect : IEffect
    {
        public int Amount = 1;

        public GainGaugeEffect() { }
        public GainGaugeEffect(int amount) { Amount = amount; }

        public void Apply(EffectContext context)
        {
            int amount = Amount;
            context.Combat.Queue.Enqueue(new LambdaAction(c => c.Mechanic.GainGauge(c, amount)));
        }
    }

    /// <summary>Adds Amount energy this turn, immediately.</summary>
    [Serializable]
    public sealed class GainEnergyEffect : IEffect
    {
        public int Amount = 1;

        public GainEnergyEffect() { }
        public GainEnergyEffect(int amount) { Amount = amount; }

        public void Apply(EffectContext context)
        {
            int amount = Amount;
            context.Combat.Queue.Enqueue(new LambdaAction(c => c.GainEnergy(amount)));
        }
    }

    /// <summary>Grants +Amount energy at the start of the player's next turn.</summary>
    [Serializable]
    public sealed class GainNextTurnEnergyEffect : IEffect
    {
        public int Amount = 1;

        public GainNextTurnEnergyEffect() { }
        public GainNextTurnEnergyEffect(int amount) { Amount = amount; }

        public void Apply(EffectContext context)
        {
            int amount = Amount;
            context.Combat.Queue.Enqueue(new LambdaAction(c => c.AddNextTurnEnergy(amount)));
        }
    }

    /// <summary>+Amount Strength for the rest of the current turn (StatusIds.StrengthThisTurn).</summary>
    [Serializable]
    public sealed class GainStrengthThisTurnEffect : IEffect
    {
        public int Amount = 1;
        public TargetMode Target = TargetMode.Self;

        public GainStrengthThisTurnEffect() { }
        public GainStrengthThisTurnEffect(int amount, TargetMode target = TargetMode.Self)
        {
            Amount = amount;
            Target = target;
        }

        public void Apply(EffectContext context)
        {
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new ApplyStatusAction(target, StatusIds.StrengthThisTurn, Amount, 1));
        }
    }
}
