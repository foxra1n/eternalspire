using System;
using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Effects;

namespace EternalSpire.Combat
{
    /// <summary>A card effect that needs VF to play. CanPlay sums every IVfCost on the card.</summary>
    public interface IVfCost
    {
        int VfCost { get; }
    }

    /// <summary>
    /// Eva (이바). VF gauge 0..MaxVf. Built by GainGaugeEffect / VfPerAttack, spent by IVfCost effects
    /// (SpendVfEffect, VfBurstEffect, BindingLightEffect). A card whose VF cost cannot be paid is blocked.
    /// W 속박의 빛 (BindingLightEffect) is the crowd-control tool: high VF cost, must be Exhaust, and applies
    /// Weak (25% attack-down) instead of a hard stun, so it can never lock an enemy out.
    /// </summary>
    public sealed class VfMechanic : CharacterMechanic
    {
        public const int DefaultMaxVf = 10;

        public int MaxVf { get; }
        public int Vf { get; private set; }
        /// <summary>VF gained after each Attack card resolves (0 = none).</summary>
        public int VfPerAttack { get; }

        public VfMechanic(int maxVf = DefaultMaxVf, int vfPerAttack = 0, int startingVf = 0)
        {
            if (maxVf <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxVf));
            MaxVf = maxVf;
            VfPerAttack = Math.Max(0, vfPerAttack);
            Vf = Clamp(startingVf);
        }

        public static int VfCostOf(CardInstance card)
        {
            IReadOnlyList<IEffect> effects = card?.Def.Effects;
            if (effects == null)
                return 0;
            int total = 0;
            foreach (IEffect effect in effects)
            {
                if (effect is IVfCost cost)
                    total += Math.Max(0, cost.VfCost);
            }
            return total;
        }

        public override PlayFail CanPlay(CardInstance card, CombatContext combat)
        {
            if (BacMechanic.HasEffect<BindingLightEffect>(card) && !card.Has(CardKeywords.Exhaust))
                return PlayFail.Unplayable; // W must exhaust: no repeatable crowd control
            if (VfCostOf(card) > Vf)
                return PlayFail.BlockedByMechanic;
            return PlayFail.None;
        }

        public override void AfterPlay(CardInstance card, CombatContext combat)
        {
            if (VfPerAttack > 0 && card.Def.Type == CardType.Attack)
                GainGauge(combat, VfPerAttack);
        }

        public override void GainGauge(CombatContext combat, int amount)
        {
            if (amount > 0)
                Vf = Clamp(Vf + amount);
        }

        /// <summary>Pays exactly amount VF, or nothing if not enough.</summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Vf)
                return false;
            Vf -= amount;
            return true;
        }

        /// <summary>Spends up to amount VF (int.MaxValue = all). Returns what was spent.</summary>
        public int SpendUpTo(int amount)
        {
            int spent = Math.Min(Vf, Math.Max(0, amount));
            Vf -= spent;
            return spent;
        }

        public override MechanicView Snapshot() => new MechanicView(Vf, MaxVf, Vf >= MaxVf);

        private int Clamp(int v) => Math.Max(0, Math.Min(MaxVf, v));
    }
}

namespace EternalSpire.Effects
{
    using EternalSpire.Combat;

    /// <summary>Pays Cost VF when the card is played. Put it before the effects it pays for.</summary>
    [Serializable]
    public sealed class SpendVfEffect : IEffect, IVfCost
    {
        public int Cost = 1;

        public SpendVfEffect() { }
        public SpendVfEffect(int cost) { Cost = cost; }

        public int VfCost => Cost;

        public void Apply(EffectContext context) => (context.Combat.Mechanic as VfMechanic)?.TrySpend(Cost);
    }

    /// <summary>Spends all VF (at least MinVf, which is its play cost) and deals DamagePerVf per VF spent.</summary>
    [Serializable]
    public sealed class VfBurstEffect : IEffect, IVfCost
    {
        public int MinVf = 1;
        public int DamagePerVf = 2;
        public TargetMode Target = TargetMode.Enemy;

        public VfBurstEffect() { }

        public VfBurstEffect(int damagePerVf, int minVf = 1, TargetMode target = TargetMode.Enemy)
        {
            DamagePerVf = damagePerVf;
            MinVf = minVf;
            Target = target;
        }

        public int VfCost => MinVf;

        public void Apply(EffectContext context)
        {
            int spent = (context.Combat.Mechanic as VfMechanic)?.SpendUpTo(int.MaxValue) ?? 0;
            if (spent <= 0)
                return;
            int amount = DamagePerVf * spent + (context.Card?.TempDamageBonus ?? 0);
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new DamageAction(context.Source, target, amount, context.Card));
        }
    }

    /// <summary>
    /// Eva R VF 방출: spends all VF (at least MinVf, its play cost) and deals one hit of DamagePerHit
    /// for every VfPerHit spent (rounded down, at least 1 hit).
    /// </summary>
    [Serializable]
    public sealed class VfBarrageEffect : IEffect, IVfCost
    {
        public int MinVf = 3;
        public int DamagePerHit = 3;
        public int VfPerHit = 1;
        public TargetMode Target = TargetMode.Enemy;

        public VfBarrageEffect() { }

        public VfBarrageEffect(int damagePerHit, int minVf = 3, int vfPerHit = 1, TargetMode target = TargetMode.Enemy)
        {
            DamagePerHit = damagePerHit;
            MinVf = minVf;
            VfPerHit = vfPerHit;
            Target = target;
        }

        public int VfCost => MinVf;

        public void Apply(EffectContext context)
        {
            int spent = (context.Combat.Mechanic as VfMechanic)?.SpendUpTo(int.MaxValue) ?? 0;
            if (spent <= 0)
                return;
            int hits = Math.Max(1, spent / Math.Max(1, VfPerHit));
            int amount = DamagePerHit + (context.Card?.TempDamageBonus ?? 0);
            for (int i = 0; i < hits; i++)
                foreach (Combatant target in context.ResolveTargets(Target))
                    context.Combat.Queue.Enqueue(new DamageAction(context.Source, target, amount, context.Card));
        }
    }

    /// <summary>
    /// Eva W 속박의 빛: costs VfCost (high), applies Weak (Stacks, Duration enemy turns) to the target(s).
    /// Never cancels intents. The card must be Exhaust (enforced by VfMechanic.CanPlay).
    /// </summary>
    [Serializable]
    public sealed class BindingLightEffect : IEffect, IVfCost
    {
        public const int DefaultVfCost = 6;

        public int Cost = DefaultVfCost;
        public int WeakStacks = 1;
        public int WeakDuration = 2;
        public TargetMode Target = TargetMode.Enemy;

        public BindingLightEffect() { }

        public BindingLightEffect(int cost, int weakDuration = 2, TargetMode target = TargetMode.Enemy)
        {
            Cost = cost;
            WeakDuration = weakDuration;
            Target = target;
        }

        public int VfCost => Cost;

        public void Apply(EffectContext context)
        {
            var vf = context.Combat.Mechanic as VfMechanic;
            if (vf != null && !vf.TrySpend(Cost))
                return;
            foreach (Combatant target in context.ResolveTargets(Target))
                context.Combat.Queue.Enqueue(new ApplyStatusAction(target, StatusIds.Weak, WeakStacks, WeakDuration));
        }
    }
}
