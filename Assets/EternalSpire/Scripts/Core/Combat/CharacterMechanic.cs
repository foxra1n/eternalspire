using System;
using EternalSpire.Cards;

namespace EternalSpire.Combat
{
    public enum PlayFail
    {
        None,
        WrongPhase,
        NotInHand,
        NotEnoughEnergy,
        Unplayable,
        /// <summary>Li overdrunk: only Token cards can be played this turn.</summary>
        Sealed,
        OnCooldown,
        Expired,
        InvalidTarget,
        BlockedByMechanic,
        /// <summary>Phase 14: the player is stunned (기절) this turn; only End Turn clears it.</summary>
        Stunned,
        /// <summary>A draw+discard card is waiting for the player to discard (TryDiscardFromHand) first.</summary>
        AwaitingDiscard
    }

    /// <summary>Read-only gauge view for UI (BAC pips, VF bar).</summary>
    public readonly struct MechanicView
    {
        public readonly int Gauge;
        public readonly int GaugeMax;
        public readonly bool Overloaded;

        public MechanicView(int gauge, int gaugeMax, bool overloaded)
        {
            Gauge = gauge;
            GaugeMax = gaugeMax;
            Overloaded = overloaded;
        }
    }

    /// <summary>Per-hero rules hooks. Pure C#; one instance per combat.</summary>
    public abstract class CharacterMechanic
    {
        public virtual void OnCombatStart(CombatContext combat) { }
        public virtual void OnTurnStart(CombatContext combat) { }
        public virtual void OnTurnEnd(CombatContext combat) { }
        public virtual PlayFail CanPlay(CardInstance card, CombatContext combat) => PlayFail.None;
        public virtual void BeforePlay(CardInstance card, CombatContext combat) { }
        public virtual void AfterPlay(CardInstance card, CombatContext combat) { }
        /// <summary>Real-time hook, called only while the combat clock runs.</summary>
        public virtual void Tick(double dt, CombatContext combat) { }
        /// <summary>Step 2 of the damage pipeline (after Strength, before Weak/Vulnerable), player hits only.</summary>
        public virtual int ModifyOutgoing(int damage, CardInstance card, CombatContext combat) => damage;
        public virtual int ModifyHits(int hits, EffectContext context) => hits;
        public virtual void GainGauge(CombatContext combat, int amount) { }
        public virtual MechanicView Snapshot() => new MechanicView(0, 0, false);
    }

    public sealed class NoMechanic : CharacterMechanic
    {
        public static readonly NoMechanic Instance = new NoMechanic();
    }
}
