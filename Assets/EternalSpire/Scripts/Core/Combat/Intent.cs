using System;
using System.Collections.Generic;

namespace EternalSpire.Combat
{
    public enum IntentKind
    {
        Attack,
        Defend,
        AttackDefend,
        Buff,
        Debuff,
        Unknown,
        /// <summary>Phase 14: telegraphs next turn's HeavyStunAttack (강타 준비 중). Gains Block only, no attack.
        /// Interrupted by Stun / cancel, or (Phase 15) by HP damage >= EnemyCombatant.ChargeBreakDamage taken while
        /// charging; never by Weak or chip damage. The follow-up slam is then skipped.</summary>
        Charge,
        /// <summary>Phase 14: the charged slam. Hits, then applies StatusId (Stun) to the player.</summary>
        HeavyStunAttack,
        /// <summary>Phase 14 pack (무리): every living enemy gains StatusId x StatusStacks (e.g. Strength).</summary>
        PackBuff
    }

    /// <summary>
    /// What an enemy will do this round. Revealed at player turn start and executed as-is on the enemy turn.
    /// Cancelled is set by Li's R / Stun and only lasts this round (a new intent is rolled next turn).
    /// Attack kinds with a StatusId apply that status to the player after the hits (e.g. Bleed, Stun).
    /// PackBonus adds damage per hit for every other living enemy (무리).
    /// </summary>
    public sealed class Intent
    {
        public IntentKind Kind { get; }
        public int Damage { get; }
        public int Hits { get; }
        public int Block { get; }
        public string StatusId { get; }
        public int StatusStacks { get; }
        public int StatusDuration { get; }
        /// <summary>Extra damage per hit for each other living enemy on the field.</summary>
        public int PackBonus { get; }
        public bool Cancelled { get; set; }

        public Intent(IntentKind kind, int damage = 0, int hits = 1, int block = 0,
            string statusId = null, int statusStacks = 0, int statusDuration = -1, int packBonus = 0)
        {
            PackBonus = Math.Max(0, packBonus);
            Kind = kind;
            Damage = damage;
            Hits = Math.Max(1, hits);
            Block = block;
            StatusId = statusId;
            StatusStacks = statusStacks;
            StatusDuration = statusDuration;
        }

        public bool IsAttack =>
            Kind == IntentKind.Attack || Kind == IntentKind.AttackDefend || Kind == IntentKind.HeavyStunAttack;

        /// <summary>Charge / slam can always be interrupted by Stun or cancel, even on CancelImmune enemies.</summary>
        public bool IsInterruptible => Kind == IntentKind.Charge || Kind == IntentKind.HeavyStunAttack;

        /// <summary>Attack kinds that apply StatusId to the player after hitting.</summary>
        public bool InflictsStatus => IsAttack && !string.IsNullOrEmpty(StatusId) && StatusStacks != 0;

        public static Intent Attack(int damage, int hits = 1) => new Intent(IntentKind.Attack, damage, hits);
        public static Intent Defend(int block) => new Intent(IntentKind.Defend, block: block);
        public static Intent AttackDefend(int damage, int block) => new Intent(IntentKind.AttackDefend, damage, 1, block);
        public static Intent Buff(string statusId, int stacks, int duration = -1) =>
            new Intent(IntentKind.Buff, statusId: statusId, statusStacks: stacks, statusDuration: duration);
        public static Intent Debuff(string statusId, int stacks, int duration) =>
            new Intent(IntentKind.Debuff, statusId: statusId, statusStacks: stacks, statusDuration: duration);
        public static Intent Charge(int block = 0) => new Intent(IntentKind.Charge, block: block);
        public static Intent HeavyStunAttack(int damage, int stunStacks = 1) =>
            new Intent(IntentKind.HeavyStunAttack, damage, 1, statusId: StatusIds.Stun, statusStacks: stunStacks);
        public static Intent PackBuff(string statusId, int stacks) =>
            new Intent(IntentKind.PackBuff, statusId: statusId, statusStacks: stacks);
        /// <summary>Attack that scales with living pack members and optionally inflicts a status on the player.</summary>
        public static Intent PackAttack(int damage, int hits, int packBonus, string statusId = null, int stacks = 0) =>
            new Intent(IntentKind.Attack, damage, hits, statusId: statusId, statusStacks: stacks, packBonus: packBonus);

        /// <summary>A fresh, uncancelled copy so shared pattern entries are never mutated.</summary>
        public Intent Clone() => new Intent(Kind, Damage, Hits, Block, StatusId, StatusStacks, StatusDuration, PackBonus);
    }

    /// <summary>Chooses an enemy's next intent. Use the provided AI stream for any randomness.</summary>
    public interface IIntentSource
    {
        Intent Next(EnemyCombatant self, CombatContext combat, Random ai);
    }

    /// <summary>Plays a fixed list of intents in order, looping. If the previous intent was an interrupted Charge,
    /// the follow-up HeavyStunAttack entries are skipped so the pattern resumes cleanly after the slam.</summary>
    public sealed class CyclingIntentSource : IIntentSource
    {
        private readonly List<Intent> pattern;
        private int index;

        public CyclingIntentSource(params Intent[] pattern)
        {
            if (pattern == null || pattern.Length == 0)
                throw new ArgumentException("Pattern needs at least one intent.", nameof(pattern));
            this.pattern = new List<Intent>(pattern);
        }

        public Intent Next(EnemyCombatant self, CombatContext combat, Random ai)
        {
            Intent previous = self?.CurrentIntent;
            if (previous != null && previous.Kind == IntentKind.Charge && previous.Cancelled)
            {
                for (int guard = 0; guard < pattern.Count && pattern[index].Kind == IntentKind.HeavyStunAttack; guard++)
                    index = (index + 1) % pattern.Count;
            }
            Intent next = pattern[index].Clone();
            index = (index + 1) % pattern.Count;
            return next;
        }
    }

    /// <summary>Picks a random intent from a weighted list using the AI stream.</summary>
    public sealed class WeightedIntentSource : IIntentSource
    {
        private readonly List<KeyValuePair<Intent, int>> options = new List<KeyValuePair<Intent, int>>();
        private int totalWeight;

        public WeightedIntentSource Add(Intent intent, int weight)
        {
            if (weight <= 0)
                throw new ArgumentOutOfRangeException(nameof(weight));
            options.Add(new KeyValuePair<Intent, int>(intent, weight));
            totalWeight += weight;
            return this;
        }

        public Intent Next(EnemyCombatant self, CombatContext combat, Random ai)
        {
            if (options.Count == 0)
                return new Intent(IntentKind.Unknown);
            int roll = ai.Next(totalWeight);
            foreach (KeyValuePair<Intent, int> option in options)
            {
                if (roll < option.Value)
                    return option.Key.Clone();
                roll -= option.Value;
            }
            return options[options.Count - 1].Key.Clone();
        }
    }
}
