using System;
using System.Collections.Generic;

namespace EternalSpire.Combat
{
    public class Combatant
    {
        private readonly List<StatusInstance> statuses = new List<StatusInstance>();

        public string Id { get; }
        public int MaxHp { get; set; }
        public int Hp { get; set; }
        public int Block { get; set; }
        public virtual bool IsPlayer => true;
        public bool IsDead => Hp <= 0;
        public IReadOnlyList<StatusInstance> Statuses => statuses;

        public Combatant(string id, int maxHp, int hp = -1)
        {
            if (maxHp <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxHp));
            Id = id;
            MaxHp = maxHp;
            Hp = hp < 0 ? maxHp : Math.Min(hp, maxHp);
        }

        public StatusInstance GetStatus(string id)
        {
            foreach (StatusInstance status in statuses)
            {
                if (status.Id == id)
                    return status;
            }
            return null;
        }

        public int StacksOf(string id)
        {
            StatusInstance status = GetStatus(id);
            return status != null && status.IsActive ? status.Stacks : 0;
        }

        public bool HasStatus(string id) => StacksOf(id) != 0;

        public void AddStatus(string id, int stacks, int duration)
        {
            if (string.IsNullOrEmpty(id) || duration == 0)
                return;
            StatusInstance existing = GetStatus(id);
            if (existing != null)
                existing.Merge(stacks, duration);
            else
                statuses.Add(new StatusInstance(id, stacks, duration));
            statuses.RemoveAll(s => s.Stacks == 0);
        }

        public void RemoveStatus(string id) => statuses.RemoveAll(s => s.Id == id);

        /// <summary>Called at the end of this combatant's own turn.</summary>
        public void TickStatuses()
        {
            statuses.RemoveAll(s => s.TickDuration());
        }

        public override string ToString() => $"{Id} {Hp}/{MaxHp} [{Block}]";
    }

    public sealed class EnemyCombatant : Combatant
    {
        private Intent currentIntent;

        public IIntentSource IntentSource { get; }

        /// <summary>This round's intent. Assigning a new intent resets <see cref="ChargeDamageTaken"/>.</summary>
        public Intent CurrentIntent
        {
            get => currentIntent;
            set
            {
                currentIntent = value;
                ChargeDamageTaken = 0;
            }
        }

        /// <summary>Phase 15: HP damage taken while charging that breaks the Charge (0 = only Stun / cancel break it).</summary>
        public int ChargeBreakDamage { get; set; }
        /// <summary>Cumulative HP damage taken since the current Charge intent was revealed.</summary>
        public int ChargeDamageTaken { get; private set; }
        /// <summary>True while an uncancelled Charge (강타 준비 중) is revealed.</summary>
        public bool IsCharging => currentIntent != null && currentIntent.Kind == IntentKind.Charge && !currentIntent.Cancelled;
        /// <summary>HP damage still needed to break the current Charge ("기절 또는 피해 N으로 차단"); 0 when not charging
        /// or when this enemy has no damage threshold.</summary>
        public int ChargeBreakRemaining =>
            IsCharging && ChargeBreakDamage > 0 ? Math.Max(0, ChargeBreakDamage - ChargeDamageTaken) : 0;
        /// <summary>Bosses: hard cancel (Li R) is ignored. Weak still applies. Charge / Heavy Slam intents
        /// (<see cref="Intent.IsInterruptible"/>) are still interrupted by Stun / cancel.</summary>
        public bool CancelImmune { get; set; }
        public override bool IsPlayer => false;

        public EnemyCombatant(string id, int maxHp, IIntentSource intentSource, int hp = -1) : base(id, maxHp, hp)
        {
            IntentSource = intentSource ?? throw new ArgumentNullException(nameof(intentSource));
        }

        /// <summary>Counts HP damage against the current Charge; cancels it once the total reaches
        /// <see cref="ChargeBreakDamage"/>. Returns true if this damage broke the Charge.</summary>
        public bool RegisterChargeDamage(int hpLost)
        {
            if (hpLost <= 0 || !IsCharging)
                return false;
            ChargeDamageTaken += hpLost;
            return ChargeBreakDamage > 0 && ChargeDamageTaken >= ChargeBreakDamage && TryCancelIntent();
        }

        /// <summary>Cancels this round's intent unless immune (Charge / Heavy Slam are always interruptible).
        /// Returns true if cancelled.</summary>
        public bool TryCancelIntent()
        {
            if (CurrentIntent == null || CurrentIntent.Cancelled || (CancelImmune && !CurrentIntent.IsInterruptible))
                return false;
            CurrentIntent.Cancelled = true;
            return true;
        }
    }
}
