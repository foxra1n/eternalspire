using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Rng;
using EternalSpire.Run;

namespace EternalSpire.Combat
{
    public enum CombatPhase
    {
        Setup,
        PlayerInput,
        Resolving,
        EnemyTurn,
        Victory,
        Defeat
    }

    public sealed class CombatConfig
    {
        public int EnergyPerTurn = 3;
        public int DrawPerTurn = 5;
        public int HandLimit = 10;
    }

    /// <summary>
    /// The only place combat rules run. Presentation reads state and calls TryPlay / EndTurn / Tick.
    ///
    /// Turn loop: Start → [player turn start: block reset, energy, cooldowns, mechanic, reveal intents, draw]
    /// → PlayerInput ⇄ Resolving → EndTurn [hand cleanup, seals cleared, player statuses tick]
    /// → EnemyTurn [each living enemy in list order: block reset, execute revealed intent] → enemy statuses tick
    /// → next player turn. Defeat wins over simultaneous victory.
    ///
    /// Damage pipeline (one function): base + Strength + StrengthThisTurn (+ gear DamageBonus, player only)
    /// → Mechanic.ModifyOutgoing (player only)
    /// → Weak (x0.75) → Vulnerable (x1.5) → floor, min 0 → Block → HP.
    ///
    /// Timed cards: a combat-owned clock (Now) advances only through Tick() while Phase == PlayerInput and
    /// no pause reason is active. A card expires when Now >= ExpiresAt; expiry wins over a play at the same time.
    /// Expired, played, or end-of-turn Timed cards go to Exhaust, never to Discard/Draw.
    /// </summary>
    public sealed class CombatContext
    {
        private readonly List<EnemyCombatant> enemies;
        private readonly List<CardInstance> drawPile = new List<CardInstance>();
        private readonly List<CardInstance> hand = new List<CardInstance>();
        private readonly List<CardInstance> discardPile = new List<CardInstance>();
        private readonly List<CardInstance> exhaustPile = new List<CardInstance>();
        private readonly List<CardInstance> playedPowers = new List<CardInstance>();
        private readonly HashSet<string> pauseReasons = new HashSet<string>();
        private readonly CombatConfig config;
        private bool sealDrawsThisTurn;
        private int nextUid;

        public Combatant Player { get; }
        public IReadOnlyList<EnemyCombatant> Enemies => enemies;
        public IReadOnlyList<CardInstance> DrawPile => drawPile;
        public IReadOnlyList<CardInstance> Hand => hand;
        public IReadOnlyList<CardInstance> DiscardPile => discardPile;
        public IReadOnlyList<CardInstance> ExhaustPile => exhaustPile;
        public IReadOnlyList<CardInstance> PlayedPowers => playedPowers;
        /// <summary>The card currently between Hand and its final pile.</summary>
        public CardInstance Resolving { get; private set; }

        public RngStreams Rng { get; }
        public CharacterMechanic Mechanic { get; }
        public ActionQueue Queue { get; } = new ActionQueue();
        public CombatConfig Config => config;
        /// <summary>Gear snapshot taken at combat start (gear is locked in combat).</summary>
        public int EquipmentDamageBonus { get; }
        public int EquipmentEnergyBonus { get; }

        public CombatPhase Phase { get; private set; } = CombatPhase.Setup;
        public int Turn { get; private set; }
        public int Energy { get; set; }
        /// <summary>Bonus energy granted at the start of the next player turn, then reset. Cleared at combat end.</summary>
        public int NextTurnEnergyBonus { get; private set; }
        /// <summary>Combat clock in seconds of player-input time.</summary>
        public double Now { get; private set; }
        public bool IsOver => Phase == CombatPhase.Victory || Phase == CombatPhase.Defeat;
        public bool IsClockRunning => Phase == CombatPhase.PlayerInput && pauseReasons.Count == 0;
        public bool SealDrawsThisTurn => sealDrawsThisTurn;
        /// <summary>Cards the player still has to discard from hand (draw+discard cards). Play and End Turn wait for 0.</summary>
        public int PendingDiscardCount { get; private set; }
        public bool IsAwaitingDiscard => PendingDiscardCount > 0;

        public event Action<CardInstance> CardPlayed;
        public event Action<CardInstance> CardExpired;
        /// <summary>source, target, hp lost, amount blocked.</summary>
        public event Action<Combatant, Combatant, int, int> DamageDealt;
        public event Action<CombatPhase> CombatEnded;
        /// <summary>A card the player chose was discarded from hand (TryDiscardFromHand).</summary>
        public event Action<CardInstance> CardDiscarded;

        public CombatContext(Combatant player, IEnumerable<EnemyCombatant> enemies, IEnumerable<CardInstance> deck,
            RngStreams rng, CharacterMechanic mechanic = null, CombatConfig config = null, Loadout loadout = null)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            this.enemies = enemies?.ToList() ?? throw new ArgumentNullException(nameof(enemies));
            if (this.enemies.Count == 0)
                throw new ArgumentException("Combat needs at least one enemy.", nameof(enemies));
            Rng = rng ?? throw new ArgumentNullException(nameof(rng));
            Mechanic = mechanic ?? NoMechanic.Instance;
            this.config = config ?? new CombatConfig();
            EquipmentDamageBonus = Math.Max(0, loadout?.TotalDamageBonus ?? 0);
            EquipmentEnergyBonus = Math.Max(0, loadout?.TotalEnergyBonus ?? 0);

            foreach (CardInstance card in deck ?? Enumerable.Empty<CardInstance>())
            {
                drawPile.Add(card.CloneForCombat());
                nextUid = Math.Max(nextUid, card.Uid + 1);
            }
        }

        // ───────────────────────────── Turn loop ─────────────────────────────

        public void Start()
        {
            if (Phase != CombatPhase.Setup || Turn != 0)
                throw new InvalidOperationException("Combat already started.");

            PendingDiscardCount = 0;
            Rng.Shuffle.Shuffle(drawPile);
            // Innate cards go on top (drawn first); the top of the draw pile is the end of the list.
            List<CardInstance> innate = drawPile.Where(c => c.Has(CardKeywords.Innate)).ToList();
            foreach (CardInstance card in innate)
            {
                drawPile.Remove(card);
                drawPile.Add(card);
            }

            Mechanic.OnCombatStart(this);
            StartPlayerTurn();
        }

        private void StartPlayerTurn()
        {
            Phase = CombatPhase.Resolving;
            Turn++;
            Player.Block = 0;
            Energy = config.EnergyPerTurn + EquipmentEnergyBonus + NextTurnEnergyBonus;
            NextTurnEnergyBonus = 0;
            sealDrawsThisTurn = false;
            if (Turn > 1)
                TickCooldowns();

            if (TickBleed(Player))
                return;

            Mechanic.OnTurnStart(this);
            foreach (EnemyCombatant enemy in enemies)
            {
                if (!enemy.IsDead)
                    enemy.CurrentIntent = enemy.IntentSource.Next(enemy, this, Rng.Ai);
            }

            Draw(config.DrawPerTurn);
            Queue.Drain(this);
            if (IsPlayerStunned)
                Energy = 0;
            if (!IsOver)
                Phase = CombatPhase.PlayerInput;
        }

        /// <summary>Bleed at the start of the owner's turn: lose Stacks HP (ignores Block), then decay by 1.
        /// Returns true if the combat ended.</summary>
        private bool TickBleed(Combatant target)
        {
            int stacks = target.StacksOf(StatusIds.Bleed);
            if (stacks <= 0 || target.IsDead)
                return false;
            LoseHp(null, target, stacks);
            StatusInstance bleed = target.GetStatus(StatusIds.Bleed);
            if (bleed != null && --bleed.Stacks <= 0)
                target.RemoveStatus(StatusIds.Bleed);
            return CheckCombatEnd();
        }

        /// <summary>Ends the player turn and runs the whole enemy turn. Returns false if not allowed now.</summary>
        public bool EndTurn()
        {
            if (Phase != CombatPhase.PlayerInput)
                return false;
            ProcessExpiries();
            if (IsAwaitingDiscard)
                return false; // finish the pending discard first

            Phase = CombatPhase.Resolving;
            Mechanic.OnTurnEnd(this);
            Queue.Drain(this);
            if (IsOver)
                return true;

            foreach (CardInstance card in hand.ToList())
            {
                card.Sealed = false;
                if (card.Has(CardKeywords.Timed) || card.IsToken || card.Has(CardKeywords.Ethereal))
                    MoveToExhaust(card);
                else if (!card.Has(CardKeywords.Retain))
                    MoveTo(card, discardPile);
            }
            sealDrawsThisTurn = false;
            Player.RemoveStatus(StatusIds.StrengthThisTurn);
            Player.RemoveStatus(StatusIds.Stun);
            Player.TickStatuses();

            Phase = CombatPhase.EnemyTurn;
            foreach (EnemyCombatant enemy in enemies)
            {
                if (enemy.IsDead)
                    continue;
                enemy.Block = 0;
                if (TickBleed(enemy))
                    return true;
                if (enemy.IsDead)
                    continue;
                EnqueueIntent(enemy);
                Queue.Drain(this);
                if (IsOver)
                    return true;
            }

            foreach (EnemyCombatant enemy in enemies)
            {
                if (enemy.IsDead)
                    continue;
                enemy.RemoveStatus(StatusIds.StrengthThisTurn);
                enemy.TickStatuses();
            }

            StartPlayerTurn();
            return true;
        }

        private void EnqueueIntent(EnemyCombatant enemy)
        {
            Intent intent = enemy.CurrentIntent;
            if (intent == null || intent.Cancelled)
                return;

            int damage = IntentBaseDamage(enemy, intent);
            switch (intent.Kind)
            {
                case IntentKind.Attack:
                case IntentKind.HeavyStunAttack:
                    for (int i = 0; i < intent.Hits; i++)
                        Queue.Enqueue(new DamageAction(enemy, Player, damage));
                    break;
                case IntentKind.Defend:
                case IntentKind.Charge:
                    if (intent.Block > 0)
                        Queue.Enqueue(new GainBlockAction(enemy, intent.Block));
                    break;
                case IntentKind.AttackDefend:
                    for (int i = 0; i < intent.Hits; i++)
                        Queue.Enqueue(new DamageAction(enemy, Player, damage));
                    Queue.Enqueue(new GainBlockAction(enemy, intent.Block));
                    break;
                case IntentKind.PackBuff:
                    foreach (EnemyCombatant ally in enemies)
                    {
                        if (!ally.IsDead)
                            Queue.Enqueue(new ApplyStatusAction(ally, intent.StatusId, intent.StatusStacks, intent.StatusDuration));
                    }
                    break;
                case IntentKind.Buff:
                    Queue.Enqueue(new ApplyStatusAction(enemy, intent.StatusId, intent.StatusStacks, intent.StatusDuration));
                    break;
                case IntentKind.Debuff:
                    Queue.Enqueue(new ApplyStatusAction(Player, intent.StatusId, intent.StatusStacks, intent.StatusDuration));
                    break;
            }
            if (intent.InflictsStatus)
                Queue.Enqueue(new ApplyStatusAction(Player, intent.StatusId, intent.StatusStacks, intent.StatusDuration));
        }

        /// <summary>Living enemies other than this one (무리 / pack size).</summary>
        public int LivingAlliesOf(EnemyCombatant enemy) => enemies.Count(e => e != enemy && !e.IsDead);

        /// <summary>Per-hit base damage of an intent before Strength / Weak: Damage + PackBonus x living allies.</summary>
        public int IntentBaseDamage(EnemyCombatant enemy, Intent intent)
        {
            if (intent == null)
                return 0;
            return intent.Damage + (intent.PackBonus > 0 ? intent.PackBonus * LivingAlliesOf(enemy) : 0);
        }

        /// <summary>Stun on the player: this turn has 0 energy and cards cannot be played until End Turn.</summary>
        public bool IsPlayerStunned => Player.HasStatus(StatusIds.Stun);

        /// <summary>Applies a status. Stun on an enemy is never stored: it interrupts the current intent
        /// (Charge / Heavy Slam even on CancelImmune enemies). Returns false when nothing changed.</summary>
        public bool ApplyStatus(Combatant target, string statusId, int stacks, int duration)
        {
            if (target == null || target.IsDead || string.IsNullOrEmpty(statusId))
                return false;
            if (statusId == StatusIds.Stun && target is EnemyCombatant enemy)
                return enemy.TryCancelIntent();
            if (statusId == StatusIds.Stun || statusId == StatusIds.Bleed)
                duration = StatusInstance.Permanent; // cleared by End Turn / decayed by Bleed ticks
            target.AddStatus(statusId, stacks, duration);
            return true;
        }

        private void TickCooldowns()
        {
            foreach (CardInstance card in drawPile.Concat(hand).Concat(discardPile))
            {
                if (card.CooldownRemaining > 0)
                    card.CooldownRemaining--;
            }
        }

        // ───────────────────────────── Playing cards ─────────────────────────────

        /// <summary>Pure check (no state change). TryPlay also processes due expiries first.</summary>
        public PlayFail CanPlay(CardInstance card, Combatant target)
        {
            if (card == null)
                return PlayFail.NotInHand;
            if (Phase != CombatPhase.PlayerInput)
                return PlayFail.WrongPhase;
            if (IsAwaitingDiscard)
                return PlayFail.AwaitingDiscard;
            if (card.Timer != null && card.Timer.IsExpired(Now))
                return PlayFail.Expired;
            if (!hand.Contains(card))
                return PlayFail.NotInHand;
            if (IsPlayerStunned)
                return PlayFail.Stunned;
            if (card.Has(CardKeywords.Unplayable))
                return PlayFail.Unplayable;
            if (card.Sealed)
                return PlayFail.Sealed;
            if (card.CooldownRemaining > 0)
                return PlayFail.OnCooldown;
            if (card.Cost > Energy)
                return PlayFail.NotEnoughEnergy;
            if (card.Def.Target == TargetMode.Enemy && ResolveEnemyTarget(target) == null)
                return PlayFail.InvalidTarget;
            return Mechanic.CanPlay(card, this);
        }

        public bool TryPlay(CardInstance card, Combatant target, out PlayFail fail)
        {
            ProcessExpiries();
            fail = CanPlay(card, target);
            if (fail != PlayFail.None)
                return false;

            if (card.Def.Target == TargetMode.Enemy)
                target = ResolveEnemyTarget(target);

            // Commit atomically: pay, leave hand, enter Resolving.
            Energy -= Math.Max(0, card.Cost);
            hand.Remove(card);
            Resolving = card;
            Phase = CombatPhase.Resolving;

            Mechanic.BeforePlay(card, this);
            var effectContext = new EffectContext(this, Player, target, card);
            foreach (IEffect effect in card.Def.Effects ?? Array.Empty<IEffect>())
                effect?.Apply(effectContext);
            Queue.Enqueue(new FinishPlayAction(card));
            Queue.Drain(this);

            // Combat ended mid-card: the queue was cleared, finalize the card once.
            if (Resolving == card)
                FinishResolving(card);

            CardPlayed?.Invoke(card);
            Mechanic.AfterPlay(card, this);
            Queue.Drain(this);
            if (!IsOver)
                Phase = CombatPhase.PlayerInput;
            return true;
        }

        public bool TryPlay(CardInstance card, Combatant target = null) => TryPlay(card, target, out _);

        /// <summary>Runs non-card effects (potions) during player input.</summary>
        public bool TryApplyExternalEffects(IReadOnlyList<IEffect> effects, Combatant target)
        {
            if (Phase != CombatPhase.PlayerInput || effects == null || IsAwaitingDiscard)
                return false;
            Phase = CombatPhase.Resolving;
            var effectContext = new EffectContext(this, Player, target ?? ResolveEnemyTarget(null), null);
            foreach (IEffect effect in effects)
                effect?.Apply(effectContext);
            Queue.Drain(this);
            if (!IsOver)
                Phase = CombatPhase.PlayerInput;
            return true;
        }

        internal void FinishResolving(CardInstance card)
        {
            if (Resolving != card)
                return;
            Resolving = null;
            card.Timer = null;
            if (card.CooldownTurns > 0)
                card.CooldownRemaining = card.CooldownTurns;

            if (card.Has(CardKeywords.Exhaust) || card.Has(CardKeywords.Timed) || card.IsToken)
                exhaustPile.Add(card);
            else if (card.Def.Type == CardType.Power)
                playedPowers.Add(card);
            else
                discardPile.Add(card);
        }

        private EnemyCombatant ResolveEnemyTarget(Combatant target)
        {
            if (target is EnemyCombatant enemy)
                return enemies.Contains(enemy) && !enemy.IsDead ? enemy : null;
            if (target != null)
                return null;
            // No explicit target: auto-target when exactly one enemy is alive.
            EnemyCombatant only = null;
            foreach (EnemyCombatant e in enemies)
            {
                if (e.IsDead)
                    continue;
                if (only != null)
                    return null;
                only = e;
            }
            return only;
        }

        public IEnumerable<Combatant> OpponentsOf(Combatant source)
        {
            if (source == null || source.IsPlayer)
            {
                foreach (EnemyCombatant enemy in enemies)
                {
                    if (!enemy.IsDead)
                        yield return enemy;
                }
            }
            else if (!Player.IsDead)
            {
                yield return Player;
            }
        }

        // ───────────────────────────── Energy ─────────────────────────────

        /// <summary>Adds energy for the current turn (negative amounts are ignored).</summary>
        public void GainEnergy(int amount)
        {
            if (amount > 0 && !IsOver && !IsPlayerStunned)
                Energy += amount;
        }

        /// <summary>Banks energy for the start of the next player turn.</summary>
        public void AddNextTurnEnergy(int amount)
        {
            if (amount > 0 && !IsOver)
                NextTurnEnergyBonus += amount;
        }

        // ───────────────────────────── Piles ─────────────────────────────

        /// <summary>Draws up to count cards, reshuffling discard (Shuffle stream) when the draw pile is empty.</summary>
        public int Draw(int count)
        {
            int drawn = 0;
            for (int i = 0; i < count; i++)
            {
                if (hand.Count >= config.HandLimit)
                    break;
                if (drawPile.Count == 0)
                {
                    if (discardPile.Count == 0)
                        break;
                    drawPile.AddRange(discardPile);
                    discardPile.Clear();
                    Rng.Shuffle.Shuffle(drawPile);
                }

                CardInstance card = drawPile[drawPile.Count - 1];
                drawPile.RemoveAt(drawPile.Count - 1);
                PutInHand(card);
                drawn++;
            }
            return drawn;
        }

        /// <summary>Creates a new card in hand (tokens, Shoichi daggers). Overflow goes to exhaust/discard.</summary>
        public CardInstance AddToHand(ICardData def)
        {
            var card = new CardInstance(nextUid++, def);
            if (hand.Count >= config.HandLimit)
            {
                if (card.IsToken || card.Has(CardKeywords.Timed))
                    exhaustPile.Add(card);
                else
                    discardPile.Add(card);
                return card;
            }
            PutInHand(card);
            return card;
        }

        private void PutInHand(CardInstance card)
        {
            if (card.Has(CardKeywords.Timed))
                card.Timer = new TimedState(Now, card.Def.TimedSeconds > 0 ? card.Def.TimedSeconds : 3.0);
            if (sealDrawsThisTurn && !card.IsToken)
                card.Sealed = true;
            hand.Add(card);
        }

        /// <summary>Li overdrunk: seal every non-Token card in hand (including R) and every card drawn this turn.</summary>
        public void SealNonTokenCardsThisTurn()
        {
            sealDrawsThisTurn = true;
            foreach (CardInstance card in hand)
            {
                if (!card.IsToken)
                    card.Sealed = true;
            }
        }

        // ───────────────────────────── Discard from hand ─────────────────────────────

        /// <summary>DiscardFromHandEffect: asks the player to discard count cards. Capped by the hand size, so an
        /// empty hand never softlocks (the resolving card has already left the hand).</summary>
        public void RequestDiscard(int count)
        {
            if (count <= 0 || IsOver)
                return;
            PendingDiscardCount = Math.Min(hand.Count, PendingDiscardCount + count);
        }

        /// <summary>Discards a chosen hand card while a discard is pending. Timed / Token cards exhaust instead
        /// (they never enter Discard). Returns false when no discard is pending or the card is not in hand.</summary>
        public bool TryDiscardFromHand(CardInstance card)
        {
            if (Phase == CombatPhase.PlayerInput)
                ProcessExpiries();
            if (!IsAwaitingDiscard || card == null || !hand.Contains(card))
                return false;

            card.Sealed = false;
            if (card.Has(CardKeywords.Timed) || card.IsToken)
                MoveToExhaust(card);
            else
                MoveTo(card, discardPile);
            PendingDiscardCount--;
            ClampPendingDiscard();
            CardDiscarded?.Invoke(card);
            return true;
        }

        /// <summary>Keeps the pending count reachable when hand cards vanish (e.g. Timed expiry).</summary>
        private void ClampPendingDiscard()
        {
            if (PendingDiscardCount > hand.Count)
                PendingDiscardCount = hand.Count;
            if (PendingDiscardCount < 0)
                PendingDiscardCount = 0;
        }

        private void MoveTo(CardInstance card, List<CardInstance> pile)
        {
            hand.Remove(card);
            pile.Add(card);
        }

        private void MoveToExhaust(CardInstance card)
        {
            card.Timer = null;
            MoveTo(card, exhaustPile);
        }

        // ───────────────────────────── Timed cards ─────────────────────────────

        public void Tick(double dt)
        {
            if (dt <= 0 || !IsClockRunning)
                return;
            Now += dt;
            Mechanic.Tick(dt, this);
            ProcessExpiries();
        }

        /// <summary>Pause reasons compose: the clock runs only when none are active.</summary>
        public void PushPause(string reason) => pauseReasons.Add(reason ?? string.Empty);
        public void PopPause(string reason) => pauseReasons.Remove(reason ?? string.Empty);

        /// <summary>Moves every due Timed card (in uid order) from hand to exhaust. Idempotent.</summary>
        public void ProcessExpiries()
        {
            List<CardInstance> due = hand
                .Where(c => c.Timer != null && c.Timer.IsExpired(Now))
                .OrderBy(c => c.Uid)
                .ToList();
            foreach (CardInstance card in due)
            {
                if (!hand.Contains(card))
                    continue;
                hand.Remove(card);
                exhaustPile.Add(card); // keep Timer so a late TryPlay reports Expired
                CardExpired?.Invoke(card);
            }
            ClampPendingDiscard();
        }

        // ───────────────────────────── Damage pipeline ─────────────────────────────

        public int CalculateAttackDamage(Combatant source, Combatant target, int baseAmount, CardInstance card)
        {
            int damage = baseAmount;
            if (source != null)
                damage += source.StacksOf(StatusIds.Strength) + source.StacksOf(StatusIds.StrengthThisTurn);
            if (source == Player)
            {
                damage += EquipmentDamageBonus;
                damage = Mechanic.ModifyOutgoing(damage, card, this);
            }

            double scaled = damage;
            if (source != null && source.HasStatus(StatusIds.Weak))
                scaled *= StatusRules.WeakMultiplier;
            if (target != null && target.HasStatus(StatusIds.Vulnerable))
                scaled *= StatusRules.VulnerableMultiplier;
            return Math.Max(0, (int)Math.Floor(scaled + 1e-9));
        }

        /// <summary>Per-hit damage the enemy's revealed intent will deal now (after Weak etc.).</summary>
        public int PreviewIntentDamage(EnemyCombatant enemy)
        {
            Intent intent = enemy?.CurrentIntent;
            if (intent == null || !intent.IsAttack || intent.Cancelled)
                return 0;
            return CalculateAttackDamage(enemy, Player, IntentBaseDamage(enemy, intent), null);
        }

        /// <summary>Block absorbs first, then HP. Returns HP lost.</summary>
        public int ApplyDamage(Combatant source, Combatant target, int amount)
        {
            if (target == null || target.IsDead || amount <= 0)
                return 0;
            int blocked = Math.Min(target.Block, amount);
            target.Block -= blocked;
            int hpLoss = amount - blocked;
            target.Hp = Math.Max(0, target.Hp - hpLoss);
            DamageDealt?.Invoke(source, target, hpLoss, blocked);
            (target as EnemyCombatant)?.RegisterChargeDamage(hpLoss);
            return hpLoss;
        }

        /// <summary>HP loss that ignores Block (Bleed). Returns HP lost.</summary>
        public int LoseHp(Combatant source, Combatant target, int amount)
        {
            if (target == null || target.IsDead || amount <= 0)
                return 0;
            int hpLoss = Math.Min(target.Hp, amount);
            target.Hp -= hpLoss;
            DamageDealt?.Invoke(source, target, hpLoss, 0);
            (target as EnemyCombatant)?.RegisterChargeDamage(hpLoss);
            return hpLoss;
        }

        public int GainBlock(Combatant target, int amount)
        {
            int gained = Math.Max(0, amount + target.StacksOf(StatusIds.Dexterity));
            target.Block += gained;
            return gained;
        }

        /// <summary>Sets Victory/Defeat when decided. Defeat wins over simultaneous death. Returns IsOver.</summary>
        public bool CheckCombatEnd()
        {
            if (IsOver)
                return true;
            CombatPhase result;
            if (Player.IsDead)
                result = CombatPhase.Defeat;
            else if (enemies.All(e => e.IsDead))
                result = CombatPhase.Victory;
            else
                return false;

            Phase = result;
            NextTurnEnergyBonus = 0;
            PendingDiscardCount = 0;
            CombatEnded?.Invoke(result);
            return true;
        }
    }
}
