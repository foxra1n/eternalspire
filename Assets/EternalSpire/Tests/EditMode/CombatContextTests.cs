using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Effects;
using NUnit.Framework;

namespace EternalSpire.Tests
{
    public sealed class CombatContextTests
    {
        private static CardInstance InHand(CombatContext c, string id) => c.Hand.First(card => card.Def.Id == id);

        // ───────── Basics: 타격 / 수비 / energy / piles ─────────

        [Test]
        public void StartRevealsIntentDrawsFiveAndFillsEnergy()
        {
            EnemyCombatant enemy = CombatFactory.Dummy();
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();

            Assert.AreEqual(CombatPhase.PlayerInput, c.Phase);
            Assert.AreEqual(1, c.Turn);
            Assert.AreEqual(3, c.Energy);
            Assert.AreEqual(5, c.Hand.Count);
            Assert.AreEqual(5, c.DrawPile.Count);
            Assert.IsNotNull(enemy.CurrentIntent);
            Assert.AreEqual(IntentKind.Attack, enemy.CurrentIntent.Kind);
            Assert.AreEqual(8, c.PreviewIntentDamage(enemy));
        }

        [Test]
        public void StrikeDealsSixCostsOneAndGoesToDiscard()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();

            CardInstance strike = c.Hand[0];
            Assert.IsTrue(c.TryPlay(strike, enemy, out PlayFail fail), fail.ToString());
            Assert.AreEqual(34, enemy.Hp);
            Assert.AreEqual(2, c.Energy);
            Assert.IsFalse(c.Hand.Contains(strike));
            Assert.Contains(strike, c.DiscardPile.ToList());
            Assert.IsNull(c.Resolving);
        }

        [Test]
        public void StrikeAutoTargetsSingleEnemy()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            Assert.IsTrue(c.TryPlay(c.Hand[0]));
            Assert.AreEqual(34, enemy.Hp);
        }

        [Test]
        public void StrikeNeedsTargetWithTwoEnemies()
        {
            EnemyCombatant a = CombatFactory.Dummy(40), b = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), a, b);
            c.Start();
            Assert.IsFalse(c.TryPlay(c.Hand[0], null, out PlayFail fail));
            Assert.AreEqual(PlayFail.InvalidTarget, fail);
            Assert.IsTrue(c.TryPlay(c.Hand[0], b, out _));
            Assert.AreEqual(40, a.Hp);
            Assert.AreEqual(34, b.Hp);
        }

        [Test]
        public void NotEnoughEnergyAfterThreePlays()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(100);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(c.TryPlay(c.Hand[0], enemy, out _));
            Assert.AreEqual(0, c.Energy);
            Assert.IsFalse(c.TryPlay(c.Hand[0], enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.NotEnoughEnergy, fail);
            Assert.AreEqual(82, enemy.Hp);
        }

        [Test]
        public void DefendBlocksEnemyIntent()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Attack(8));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(0, 10), enemy);
            c.Start();

            Assert.IsTrue(c.TryPlay(c.Hand[0], null, out _));
            Assert.AreEqual(5, c.Player.Block);
            Assert.IsTrue(c.EndTurn());

            Assert.AreEqual(80 - 3, c.Player.Hp, "8 damage - 5 block");
            Assert.AreEqual(0, c.Player.Block, "block resets at player turn start");
            Assert.AreEqual(2, c.Turn);
            Assert.AreEqual(3, c.Energy);
            Assert.AreEqual(CombatPhase.PlayerInput, c.Phase);
        }

        [Test]
        public void MultiHitIntentHitsBlockOneHitAtATime()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Attack(4, 3));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(0, 10), enemy);
            c.Start();
            c.TryPlay(c.Hand[0]);
            c.EndTurn();
            Assert.AreEqual(80 - 7, c.Player.Hp, "12 damage in three hits against 5 block");
        }

        [Test]
        public void EnemyBlockFromDefendIntentAbsorbsNextTurnDamage()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Defend(5), Intent.Attack(1));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            c.EndTurn(); // enemy defends for 5

            Assert.AreEqual(5, enemy.Block);
            c.TryPlay(c.Hand[0], enemy, out _);
            Assert.AreEqual(0, enemy.Block);
            Assert.AreEqual(39, enemy.Hp, "6 damage - 5 block");
        }

        [Test]
        public void HandIsDiscardedAndDrawReshufflesFromDiscard()
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(4, 3), CombatFactory.Dummy(100, Intent.Defend(0)));
            c.Start();
            Assert.AreEqual(5, c.Hand.Count);
            Assert.AreEqual(2, c.DrawPile.Count);

            c.EndTurn();
            Assert.AreEqual(5, c.Hand.Count, "2 from draw + 3 after reshuffling 5 discarded");
            Assert.AreEqual(7, c.Hand.Count + c.DrawPile.Count + c.DiscardPile.Count);
        }

        // ───────── Damage pipeline ─────────

        [Test]
        public void WeakReducesEnemyIntentByQuarter()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Attack(8));
            var evaW = new FakeCard("eva_w") { Cost = 1, Target = TargetMode.Enemy }
                .With(new ApplyStatusEffect(StatusIds.Weak, 1, 1, TargetMode.Enemy));
            var deck = new List<ICardData> { evaW, evaW, evaW, evaW, evaW };
            CombatContext c = CombatFactory.Build(deck, enemy);
            c.Start();

            Assert.IsTrue(c.TryPlay(c.Hand[0], enemy, out _));
            Assert.AreEqual(6, c.PreviewIntentDamage(enemy), "8 * 0.75");
            Assert.IsFalse(enemy.CurrentIntent.Cancelled, "Weak is attack-down, not a stun");

            c.EndTurn();
            Assert.AreEqual(74, c.Player.Hp);
            Assert.IsFalse(enemy.HasStatus(StatusIds.Weak), "1-turn Weak expires after the enemy's turn");
            Assert.AreEqual(8, c.PreviewIntentDamage(enemy));
        }

        [Test]
        public void VulnerableAndStrengthApply()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            enemy.AddStatus(StatusIds.Vulnerable, 1, 2);
            c.Player.AddStatus(StatusIds.Strength, 2, StatusInstance.Permanent);

            c.TryPlay(c.Hand[0], enemy, out _);
            Assert.AreEqual(40 - 12, enemy.Hp, "(6 + 2) * 1.5");
        }

        [Test]
        public void CancelledIntentDoesNothing()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Attack(20));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();
            Assert.IsTrue(enemy.TryCancelIntent());
            c.EndTurn();
            Assert.AreEqual(80, c.Player.Hp);
            Assert.IsFalse(enemy.CurrentIntent.Cancelled, "cancel lasts this round only");
        }

        [Test]
        public void CancelImmuneEnemyIgnoresCancel()
        {
            EnemyCombatant boss = CombatFactory.Dummy(40, Intent.Attack(10));
            boss.CancelImmune = true;
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), boss);
            c.Start();
            Assert.IsFalse(boss.TryCancelIntent());
            c.EndTurn();
            Assert.AreEqual(70, c.Player.Hp);
        }

        [Test]
        public void KillingLastEnemyIsVictoryAndStopsQueue()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(5);
            var bigHit = new FakeCard("double") { Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy }
                .With(new DealDamageEffect(6, 3));
            CombatContext c = CombatFactory.Build(new List<ICardData> { bigHit, bigHit, bigHit, bigHit, bigHit }, enemy);
            CombatPhase? ended = null;
            c.CombatEnded += p => ended = p;
            int hits = 0;
            c.DamageDealt += (s, t, hp, blocked) => hits++;
            c.Start();

            CardInstance card = c.Hand[0];
            Assert.IsTrue(c.TryPlay(card, enemy, out _));
            Assert.AreEqual(CombatPhase.Victory, c.Phase);
            Assert.AreEqual(CombatPhase.Victory, ended);
            Assert.AreEqual(1, hits, "remaining hits skipped once the target is dead");
            Assert.Contains(card, c.DiscardPile.ToList(), "resolving card finalized once");
            Assert.IsFalse(c.EndTurn());
        }

        [Test]
        public void PlayerDeathIsDefeat()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40, Intent.Attack(200));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();
            c.EndTurn();
            Assert.AreEqual(CombatPhase.Defeat, c.Phase);
            Assert.AreEqual(0, c.Player.Hp);
        }

        // ───────── Timed cards (Shoichi) ─────────

        [Test]
        public void TimedCardPlayableBeforeExpiry()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));
            Assert.AreEqual(3.0, dagger.Timer.ExpiresAt);

            c.Tick(1.0);
            c.Tick(1.0);
            c.Tick(0.5);
            Assert.AreEqual(0.5, dagger.Timer.Remaining(c.Now), 1e-9);
            Assert.IsTrue(c.TryPlay(dagger, enemy, out PlayFail fail), fail.ToString());
            Assert.AreEqual(36, enemy.Hp);
            Assert.Contains(dagger, c.ExhaustPile.ToList(), "Timed cards never go to discard");
        }

        [Test]
        public void TimedCardExpiresExactlyAtBoundary()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(40);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            CardInstance expired = null;
            c.CardExpired += card => expired = card;
            c.Start();
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));

            c.Tick(1.0);
            c.Tick(1.0);
            Assert.AreEqual(PlayFail.None, c.CanPlay(dagger, enemy));
            c.Tick(1.0); // now == expiresAt -> expiry wins

            Assert.AreEqual(3.0, c.Now);
            Assert.AreSame(dagger, expired);
            Assert.IsFalse(c.Hand.Contains(dagger));
            Assert.Contains(dagger, c.ExhaustPile.ToList());
            Assert.IsFalse(c.TryPlay(dagger, enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.Expired, fail);
            Assert.AreEqual(40, enemy.Hp);
        }

        [Test]
        public void ClockOnlyRunsDuringPlayerInputWithoutPauses()
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), CombatFactory.Dummy(40));
            c.Tick(5.0); // Setup: no clock
            Assert.AreEqual(0.0, c.Now);

            c.Start();
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));
            c.PushPause("pause_menu");
            c.PushPause("inventory");
            c.Tick(10.0);
            c.PopPause("pause_menu");
            c.Tick(10.0);
            Assert.AreEqual(0.0, c.Now, "one remaining pause reason still freezes the clock");
            Assert.IsTrue(c.Hand.Contains(dagger));

            c.PopPause("inventory");
            c.Tick(1.0);
            Assert.AreEqual(1.0, c.Now);
        }

        [Test]
        public void UnplayedTimedCardIsExhaustedAtEndOfTurn()
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), CombatFactory.Dummy(40, Intent.Defend(0)));
            c.Start();
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));
            c.EndTurn();

            Assert.Contains(dagger, c.ExhaustPile.ToList());
            Assert.IsFalse(c.DiscardPile.Contains(dagger));
            Assert.IsFalse(c.DrawPile.Contains(dagger));
            Assert.IsFalse(c.Hand.Contains(dagger));
        }

        // ───────── Ultimates: Exhaust / CooldownTurns ─────────

        [Test]
        public void ExhaustUltimateLeavesTheDeck()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(100);
            var ult = new FakeCard("li_r") { Type = CardType.Attack, Rarity = CardRarity.Ultimate, Cost = 2,
                Target = TargetMode.Enemy, Keywords = CardKeywords.Exhaust | CardKeywords.Innate }.With(new DealDamageEffect(20));
            var deck = CombatFactory.Starter(4, 0);
            deck.Add(ult);
            CombatContext c = CombatFactory.Build(deck, enemy);
            c.Start();

            CardInstance r = InHand(c, "li_r");
            Assert.IsTrue(c.TryPlay(r, enemy, out _));
            Assert.Contains(r, c.ExhaustPile.ToList());
            Assert.IsFalse(c.DiscardPile.Contains(r));
        }

        [Test]
        public void CooldownUltimateWaitsCooldownTurns()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(500, Intent.Defend(0));
            var ult = new FakeCard("shoichi_r") { Type = CardType.Attack, Rarity = CardRarity.Ultimate, Cost = 0,
                Target = TargetMode.Enemy, CooldownTurns = 2, Keywords = CardKeywords.Retain }.With(new DealDamageEffect(10));
            var deck = CombatFactory.Starter(4, 0);
            deck.Add(ult);
            CombatContext c = CombatFactory.Build(deck, enemy);
            c.Start();

            CardInstance r = c.Hand.Concat(c.DrawPile).First(card => card.Def.Id == "shoichi_r");
            Assert.IsTrue(c.Hand.Contains(r));
            Assert.IsTrue(c.TryPlay(r, enemy, out _));
            Assert.AreEqual(2, r.CooldownRemaining);

            c.EndTurn(); // turn 2: cooldown 1
            CardInstance again = c.Hand.FirstOrDefault(card => card.Def.Id == "shoichi_r");
            Assert.IsNotNull(again, "reshuffled back into hand");
            Assert.AreEqual(1, again.CooldownRemaining);
            Assert.IsFalse(c.TryPlay(again, enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.OnCooldown, fail);

            c.EndTurn(); // turn 3: cooldown 0
            Assert.AreEqual(0, again.CooldownRemaining);
            Assert.IsTrue(c.Hand.Contains(again), "Retain keeps it in hand");
            Assert.IsTrue(c.TryPlay(again, enemy, out fail), fail.ToString());
        }

        // ───────── Li overdrunk seal ─────────

        [Test]
        public void OverdrunkSealsEverythingIncludingUltimateExceptTokens()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(500, Intent.Defend(0));
            var token = new FakeCard("li_drunken_flurry") { Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy,
                Keywords = CardKeywords.Token | CardKeywords.Exhaust }.With(new DealDamageEffect(3, 2));
            var drink = new FakeCard("li_drink") { Cost = 1, Keywords = CardKeywords.Innate }
                .With(new GainGaugeEffect(5)).With(new DrawCardsEffect(1));
            var ult = new FakeCard("li_r") { Type = CardType.Attack, Rarity = CardRarity.Ultimate, Cost = 0,
                Target = TargetMode.Enemy, Keywords = CardKeywords.Exhaust | CardKeywords.Innate }.With(new DealDamageEffect(30));
            var deck = new List<ICardData> { drink, ult };
            deck.AddRange(CombatFactory.Starter(4, 0)); // 6 cards: 5 in hand, 1 left to draw
            var bac = new BacMechanic(() => token);
            CombatContext c = CombatFactory.Build(deck, bac, null, enemy);
            c.Start();

            Assert.IsTrue(c.TryPlay(InHand(c, "li_drink"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(BacMechanic.MaxBac, bac.Bac);
            Assert.IsTrue(bac.OverdrunkThisTurn);

            CardInstance r = InHand(c, "li_r");
            Assert.IsTrue(r.Sealed, "R is sealed too");
            Assert.IsFalse(c.TryPlay(r, enemy, out fail));
            Assert.AreEqual(PlayFail.Sealed, fail);

            List<CardInstance> strikes = c.Hand.Where(card => card.Def.Id == "strike").ToList();
            Assert.AreEqual(4, strikes.Count, "3 in hand + 1 drawn after the seal");
            Assert.IsTrue(strikes.All(s => s.Sealed), "cards drawn after overdrinking are sealed");

            List<CardInstance> tokens = c.Hand.Where(card => card.IsToken).ToList();
            Assert.AreEqual(5, tokens.Count);
            Assert.IsTrue(tokens.All(t => !t.Sealed));
            Assert.IsTrue(c.TryPlay(tokens[0], enemy, out fail), fail.ToString());
            Assert.AreEqual(494, enemy.Hp);

            c.EndTurn();
            Assert.IsFalse(c.Hand.Any(card => card.Sealed), "seal clears at end of turn");
            Assert.IsFalse(c.Hand.Any(card => card.IsToken), "unplayed tokens are exhausted");
            Assert.IsTrue(bac.DrinkBlockedThisTurn);
            CardInstance drinkAgain = c.Hand.FirstOrDefault(card => card.Def.Id == "li_drink");
            if (drinkAgain != null)
            {
                Assert.IsFalse(c.TryPlay(drinkAgain, null, out fail));
                Assert.AreEqual(PlayFail.BlockedByMechanic, fail);
            }
        }

        // ───────── Queue ─────────

        [Test]
        public void ActionQueueIsNonReentrantAndOrdered()
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), CombatFactory.Dummy(40));
            var log = new List<string>();
            c.Queue.Enqueue(new LambdaAction(ctx =>
            {
                log.Add("a");
                ctx.Queue.Enqueue(new LambdaAction(_ => log.Add("c")));
                ctx.Queue.Drain(ctx); // re-entrant call is ignored
                log.Add("a-end");
            }));
            c.Queue.Enqueue(new LambdaAction(_ => log.Add("b")));
            c.Queue.Drain(c);
            CollectionAssert.AreEqual(new[] { "a", "a-end", "b", "c" }, log);
        }

        [Test]
        public void ActionQueueCatchesRunawayLoops()
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), CombatFactory.Dummy(40));
            c.Queue.MaxActionsPerDrain = 100;
            LambdaAction loop = null;
            loop = new LambdaAction(ctx => ctx.Queue.Enqueue(loop));
            c.Queue.Enqueue(loop);
            Assert.Throws<System.InvalidOperationException>(() => c.Queue.Drain(c));
            Assert.AreEqual(0, c.Queue.Count);
        }
    }
}
