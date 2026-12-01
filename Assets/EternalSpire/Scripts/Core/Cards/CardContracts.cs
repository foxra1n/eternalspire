using System;
using System.Collections.Generic;
using EternalSpire.Combat;

namespace EternalSpire.Cards
{
    public enum CardType
    {
        Attack,
        Skill,
        Power,
        Status,
        Curse
    }

    public enum CardRarity
    {
        Starter,
        Common,
        Uncommon,
        Rare,
        Ultimate,
        Special
    }

    public enum CharacterTag
    {
        Common,
        Li,
        Shoichi,
        Eva,
        Ally
    }

    public enum TargetMode
    {
        None,
        Self,
        Enemy,
        AllEnemies
    }

    [Flags]
    public enum CardKeywords
    {
        None = 0,
        /// <summary>Goes to the exhaust pile after play (used by ultimates).</summary>
        Exhaust = 1 << 0,
        /// <summary>Exhausted if still in hand at end of turn.</summary>
        Ethereal = 1 << 1,
        /// <summary>Stays in hand at end of turn.</summary>
        Retain = 1 << 2,
        /// <summary>Starts in the opening hand.</summary>
        Innate = 1 << 3,
        Unplayable = 1 << 4,
        /// <summary>Expires after ICardData.TimedSeconds of player-input time (Shoichi daggers).</summary>
        Timed = 1 << 5,
        /// <summary>Temporary generated card. Never sealed; exhausted if unplayed at end of turn.</summary>
        Token = 1 << 6,
        /// <summary>Li's drunken attacks (consume BAC for bonus hits).</summary>
        Drunken = 1 << 7
    }

    /// <summary>
    /// Read-only card definition. Data-layer ScriptableObjects implement this; tests use plain fakes.
    /// Never mutate a definition at runtime: per-copy changes live on CardInstance.
    /// </summary>
    public interface ICardData
    {
        string Id { get; }
        string NameKey { get; }
        CardType Type { get; }
        CardRarity Rarity { get; }
        CharacterTag Owner { get; }
        int Cost { get; }
        TargetMode Target { get; }
        CardKeywords Keywords { get; }
        /// <summary>Player turns the card stays unplayable after being played (0 = none). For ultimates.</summary>
        int CooldownTurns { get; }
        /// <summary>Lifetime in seconds for Timed cards; ignored otherwise.</summary>
        double TimedSeconds { get; }
        IReadOnlyList<IEffect> Effects { get; }
    }

    /// <summary>
    /// One step of a card/potion. Effects enqueue GameActions on the CombatContext queue; they never
    /// resolve damage inline. Implementations are [Serializable] with public fields so the Data layer
    /// can hold them via [SerializeReference]. Keep class names stable once assets exist.
    /// </summary>
    public interface IEffect
    {
        void Apply(EffectContext context);
    }

    public sealed class EffectContext
    {
        public CombatContext Combat { get; }
        public Combatant Source { get; }
        /// <summary>Chosen target (Enemy mode) or null.</summary>
        public Combatant Target { get; }
        /// <summary>The card being played, or null for potions/passives.</summary>
        public CardInstance Card { get; }

        public EffectContext(CombatContext combat, Combatant source, Combatant target, CardInstance card)
        {
            Combat = combat ?? throw new ArgumentNullException(nameof(combat));
            Source = source;
            Target = target;
            Card = card;
        }

        /// <summary>Targets for an effect: explicit target, all living enemies, or the source.</summary>
        public IEnumerable<Combatant> ResolveTargets(TargetMode mode)
        {
            switch (mode)
            {
                case TargetMode.Self:
                    if (Source != null)
                        yield return Source;
                    break;
                case TargetMode.Enemy:
                    if (Target != null)
                        yield return Target;
                    break;
                case TargetMode.AllEnemies:
                    foreach (Combatant enemy in Combat.OpponentsOf(Source))
                        yield return enemy;
                    break;
            }
        }
    }

    /// <summary>Real-time lifetime of a Timed card, against the combat-owned clock.</summary>
    public sealed class TimedState
    {
        public double StartedAt { get; }
        public double ExpiresAt { get; }
        public double Duration => ExpiresAt - StartedAt;

        public TimedState(double now, double duration)
        {
            if (duration <= 0)
                throw new ArgumentOutOfRangeException(nameof(duration));
            StartedAt = now;
            ExpiresAt = now + duration;
        }

        /// <summary>Expiry wins exactly at the boundary.</summary>
        public bool IsExpired(double now) => now >= ExpiresAt;
        public double Remaining(double now) => Math.Max(0, ExpiresAt - now);
        /// <summary>1 at spawn, 0 at expiry. For UI countdowns and damage-decay curves.</summary>
        public double Fraction(double now) => Duration <= 0 ? 0 : Remaining(now) / Duration;
    }

    /// <summary>A concrete copy of a card. The deck holds run copies; combat clones them.</summary>
    public sealed class CardInstance
    {
        public int Uid { get; }
        public ICardData Def { get; set; }
        public bool Upgraded { get; set; }
        /// <summary>-1 = use Def.Cost.</summary>
        public int CostOverride { get; set; } = -1;
        public int TempDamageBonus { get; set; }
        /// <summary>Li overdrunk lock. Cleared at end of turn.</summary>
        public bool Sealed { get; set; }
        /// <summary>Set only for Timed cards while in hand.</summary>
        public TimedState Timer { get; set; }
        /// <summary>Player turns left before this copy can be played again.</summary>
        public int CooldownRemaining { get; set; }
        /// <summary>
        /// Li chain follow-up (호연각 2타/3타): resolves as an empowered Drunken attack (bonus damage + 2 hits)
        /// without spending BAC, because the chain opener already paid for it. Combat-only.
        /// </summary>
        public bool InheritedDrunken { get; set; }

        public CardInstance(int uid, ICardData def)
        {
            Uid = uid;
            Def = def ?? throw new ArgumentNullException(nameof(def));
        }

        public int CooldownTurns => Def.CooldownTurns;
        public int Cost => CostOverride >= 0 ? CostOverride : Def.Cost;
        public bool Has(CardKeywords keyword) => (Def.Keywords & keyword) != 0;
        public bool IsToken => Has(CardKeywords.Token);

        /// <summary>Copy for one combat; combat-only state starts clean, permanent state is kept.</summary>
        public CardInstance CloneForCombat()
        {
            return new CardInstance(Uid, Def) { Upgraded = Upgraded };
        }

        public override string ToString() => $"{Def.Id}#{Uid}";
    }
}
