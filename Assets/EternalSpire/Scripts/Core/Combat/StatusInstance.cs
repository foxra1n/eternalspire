using System;

namespace EternalSpire.Combat
{
    /// <summary>Built-in status ids the damage pipeline understands. Data-defined statuses use their own ids.</summary>
    public static class StatusIds
    {
        /// <summary>+Stacks damage per hit dealt.</summary>
        public const string Strength = "strength";
        /// <summary>+Stacks damage per hit dealt, removed at the end of the owner's turn regardless of duration.
        /// Kept separate from Strength so a this-turn buff never merges into permanent Strength.</summary>
        public const string StrengthThisTurn = "strength_this_turn";
        /// <summary>+Stacks block per block gain.</summary>
        public const string Dexterity = "dexterity";
        /// <summary>Outgoing attack damage x WeakMultiplier (Eva W: attack-down instead of stun).</summary>
        public const string Weak = "weak";
        /// <summary>Incoming attack damage x VulnerableMultiplier.</summary>
        public const string Vulnerable = "vulnerable";
        /// <summary>출혈: at the start of the owner's turn, lose Stacks HP (ignores Block), then Stacks -1.</summary>
        public const string Bleed = "bleed";
        /// <summary>기절: player — next turn has 0 energy and cannot play cards; End Turn clears it.
        /// Enemy — never stored; applying it interrupts (cancels) the current intent, including Charge / Heavy Slam.</summary>
        public const string Stun = "stun";
    }

    public static class StatusRules
    {
        /// <summary>Weak = 25% attack-down. Also lowers the displayed intent.</summary>
        public const double WeakMultiplier = 0.75;
        public const double VulnerableMultiplier = 1.5;
    }

    /// <summary>
    /// Stacks = intensity (Strength 2). Duration = owner turns left, ticked at the end of the owner's turn;
    /// -1 means permanent. A "this turn only" buff from a potion is Duration 1.
    /// </summary>
    public sealed class StatusInstance
    {
        public const int Permanent = -1;

        public string Id { get; }
        public int Stacks { get; set; }
        public int Duration { get; set; }

        public StatusInstance(string id, int stacks, int duration)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Stacks = stacks;
            Duration = duration;
        }

        public bool IsPermanent => Duration < 0;
        public bool IsActive => Stacks != 0 && Duration != 0;

        /// <summary>Stacks add; durations add unless either side is permanent.</summary>
        public void Merge(int stacks, int duration)
        {
            Stacks += stacks;
            Duration = IsPermanent || duration < 0 ? Permanent : Duration + duration;
        }

        /// <summary>Returns true when the status should be removed.</summary>
        public bool TickDuration()
        {
            if (IsPermanent)
                return Stacks == 0;
            Duration--;
            return Duration <= 0 || Stacks == 0;
        }

        public override string ToString() => $"{Id}({Stacks}, {(IsPermanent ? "perm" : Duration.ToString())})";
    }
}
