using System;
using System.Collections.Generic;
using EternalSpire.Cards;

namespace EternalSpire.Combat
{
    public abstract class GameAction
    {
        public abstract void Execute(CombatContext combat);
    }

    /// <summary>
    /// Single FIFO queue for every rule change. Non-reentrant: Drain() called while draining returns
    /// immediately, and actions enqueued by running actions are processed by the outer loop in order.
    /// Triggers that must resolve before the next hit use EnqueueFront.
    /// </summary>
    public sealed class ActionQueue
    {
        public const int DefaultMaxActionsPerDrain = 10000;

        private readonly LinkedList<GameAction> pending = new LinkedList<GameAction>();

        public int MaxActionsPerDrain { get; set; } = DefaultMaxActionsPerDrain;
        public bool IsDraining { get; private set; }
        public int Count => pending.Count;

        public void Enqueue(GameAction action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            pending.AddLast(action);
        }

        public void EnqueueFront(GameAction action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            pending.AddFirst(action);
        }

        public void Clear() => pending.Clear();

        /// <summary>Runs queued actions until empty or the combat ends (remaining actions are dropped).</summary>
        public void Drain(CombatContext combat)
        {
            if (IsDraining)
                return;

            IsDraining = true;
            try
            {
                int executed = 0;
                while (pending.Count > 0)
                {
                    if (++executed > MaxActionsPerDrain)
                    {
                        pending.Clear();
                        throw new InvalidOperationException(
                            $"ActionQueue exceeded {MaxActionsPerDrain} actions in one drain (likely a trigger loop).");
                    }

                    GameAction action = pending.First.Value;
                    pending.RemoveFirst();
                    action.Execute(combat);

                    if (combat.CheckCombatEnd())
                    {
                        pending.Clear();
                        break;
                    }
                }
            }
            finally
            {
                IsDraining = false;
            }
        }
    }

    public sealed class LambdaAction : GameAction
    {
        private readonly Action<CombatContext> body;
        public LambdaAction(Action<CombatContext> body) { this.body = body ?? throw new ArgumentNullException(nameof(body)); }
        public override void Execute(CombatContext combat) => body(combat);
    }

    /// <summary>One hit. Damage is computed when the hit resolves; a dead target or dead attacker is skipped.</summary>
    public sealed class DamageAction : GameAction
    {
        public Combatant Source { get; }
        public Combatant Target { get; }
        public int BaseAmount { get; }
        public CardInstance Card { get; }

        public DamageAction(Combatant source, Combatant target, int baseAmount, CardInstance card = null)
        {
            Source = source;
            Target = target;
            BaseAmount = baseAmount;
            Card = card;
        }

        public override void Execute(CombatContext combat)
        {
            if (Target == null || Target.IsDead || (Source != null && Source.IsDead))
                return;
            int amount = combat.CalculateAttackDamage(Source, Target, BaseAmount, Card);
            combat.ApplyDamage(Source, Target, amount);
        }
    }

    public sealed class GainBlockAction : GameAction
    {
        public Combatant Target { get; }
        public int Amount { get; }

        public GainBlockAction(Combatant target, int amount)
        {
            Target = target;
            Amount = amount;
        }

        public override void Execute(CombatContext combat)
        {
            if (Target == null || Target.IsDead)
                return;
            combat.GainBlock(Target, Amount);
        }
    }

    public sealed class ApplyStatusAction : GameAction
    {
        public Combatant Target { get; }
        public string StatusId { get; }
        public int Stacks { get; }
        public int Duration { get; }

        public ApplyStatusAction(Combatant target, string statusId, int stacks, int duration)
        {
            Target = target;
            StatusId = statusId;
            Stacks = stacks;
            Duration = duration;
        }

        public override void Execute(CombatContext combat)
        {
            if (Target == null || Target.IsDead)
                return;
            combat.ApplyStatus(Target, StatusId, Stacks, Duration);
        }
    }

    public sealed class DrawAction : GameAction
    {
        public int Count { get; }
        public DrawAction(int count) { Count = count; }
        public override void Execute(CombatContext combat) => combat.Draw(Count);
    }

    /// <summary>Final zone move for a played card: exhaust or discard, and start its cooldown.</summary>
    public sealed class FinishPlayAction : GameAction
    {
        public CardInstance Card { get; }
        public FinishPlayAction(CardInstance card) { Card = card; }
        public override void Execute(CombatContext combat) => combat.FinishResolving(Card);
    }
}
