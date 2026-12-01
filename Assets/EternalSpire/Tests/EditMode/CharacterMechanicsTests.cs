using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Effects;
using NUnit.Framework;

namespace EternalSpire.Tests
{
    public sealed class CharacterMechanicsTests
    {
        private static CardInstance InHand(CombatContext c, string id) => c.Hand.First(card => card.Def.Id == id);

        private static EnemyCombatant Passive(int hp = 500) => CombatFactory.Dummy(hp, Intent.Defend(0));

        /// <summary>Filler that is never Innate, so Innate cards are drawn first.</summary>
        private static List<ICardData> WithFiller(int strikes, params ICardData[] innate)
        {
            var deck = new List<ICardData>(innate);
            deck.AddRange(CombatFactory.Starter(strikes, 0));
            return deck;
        }

        // ══════════════════════ Li Dailin: BAC ══════════════════════

        private static FakeCard LiToken() => new FakeCard("li_drunken_flurry")
        {
            NameKey = "취권 연타", Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy,
            Keywords = CardKeywords.Token | CardKeywords.Exhaust
        }.With(new DealDamageEffect(3, 2));

        private static FakeCard LiDrink() => new FakeCard("li_drink")
        {
            NameKey = "술 마시기", Cost = 0, Keywords = CardKeywords.Innate
        }.With(new DrinkEffect(1));

        private static FakeCard LiR() => new FakeCard("li_r")
        {
            NameKey = "취호격파산", Type = CardType.Attack, Rarity = CardRarity.Ultimate, Cost = 0,
            Target = TargetMode.Enemy, Keywords = CardKeywords.Exhaust | CardKeywords.Innate
        }.With(new DrunkenUltimateEffect(5));

        private static FakeCard LiDrunkenAttack() => new FakeCard("li_drunken_punch")
        {
            Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy,
            Keywords = CardKeywords.Drunken | CardKeywords.Innate
        }.With(new DealDamageEffect(4));

        [Test]
        public void Li_DrinkGainsOneBac()
        {
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(6, LiDrink()), bac, null, Passive());
            c.Start();

            Assert.IsTrue(c.TryPlay(InHand(c, "li_drink"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(1, bac.Bac);
            Assert.AreEqual(1, bac.Snapshot().Gauge);
            Assert.AreEqual(BacMechanic.MaxBac, bac.Snapshot().GaugeMax);
            Assert.IsFalse(bac.OverdrunkThisTurn);
        }

        [Test]
        public void Li_DrunkenAttackSpendsOneBacForBonusAndTwoHits()
        {
            EnemyCombatant enemy = Passive(100);
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(6, LiDrunkenAttack()), bac, null, enemy);
            c.Start();
            bac.GainGauge(c, 2);

            var hits = new List<int>();
            c.DamageDealt += (src, tgt, hp, blocked) => hits.Add(hp + blocked);
            Assert.IsTrue(c.TryPlay(InHand(c, "li_drunken_punch"), enemy, out PlayFail fail), fail.ToString());

            Assert.AreEqual(1, bac.Bac, "spends exactly 1 BAC");
            CollectionAssert.AreEqual(new[] { 7, 7 }, hits, "(4 + 3 bonus) x 2 hits");
            Assert.AreEqual(86, enemy.Hp);
            Assert.IsFalse(bac.IsDrunkenActive(c.DiscardPile.Last()), "bonus does not linger after the play");
        }

        [Test]
        public void Li_DrunkenAttackWithoutBacIsNormal()
        {
            EnemyCombatant enemy = Passive(100);
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(6, LiDrunkenAttack()), bac, null, enemy);
            c.Start();

            Assert.IsTrue(c.TryPlay(InHand(c, "li_drunken_punch"), enemy, out _));
            Assert.AreEqual(96, enemy.Hp, "one 4-damage hit");
            Assert.AreEqual(0, bac.Bac);
        }

        [Test]
        public void Li_NonDrunkenAttackDoesNotSpendBac()
        {
            EnemyCombatant enemy = Passive(100);
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(6, 0), bac, null, enemy);
            c.Start();
            bac.GainGauge(c, 3);

            Assert.IsTrue(c.TryPlay(InHand(c, "strike"), enemy, out _));
            Assert.AreEqual(94, enemy.Hp);
            Assert.AreEqual(3, bac.Bac);
        }

        [Test]
        public void Li_FiveBacSealsHandIncludingUltimateAndLaterDrawsButNotTokens()
        {
            EnemyCombatant enemy = Passive();
            var bac = new BacMechanic(LiToken);
            var config = new CombatConfig { HandLimit = 12 };
            CombatContext c = CombatFactory.Build(WithFiller(8, LiDrink(), LiR()), bac, config, enemy);
            c.Start();
            bac.GainGauge(c, 4);
            Assert.IsFalse(bac.OverdrunkThisTurn);

            Assert.IsTrue(c.TryPlay(InHand(c, "li_drink"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(BacMechanic.MaxBac, bac.Bac);
            Assert.IsTrue(bac.OverdrunkThisTurn);
            Assert.IsTrue(bac.Snapshot().Overloaded);
            Assert.IsTrue(bac.DrinkBlockedNextTurn);
            Assert.IsTrue(c.SealDrawsThisTurn);

            CardInstance r = InHand(c, "li_r");
            Assert.IsTrue(r.Sealed, "Ultimate R is sealed too");
            Assert.IsFalse(c.TryPlay(r, enemy, out fail));
            Assert.AreEqual(PlayFail.Sealed, fail);
            Assert.IsTrue(c.Hand.Where(card => !card.IsToken).All(card => card.Sealed));

            // Cards entering hand later this turn are sealed too (drawn or generated), tokens never.
            Assert.AreEqual(1, c.Draw(1));
            Assert.IsTrue(c.Hand.Last().Sealed, "drawn after overdrink");
            CardInstance generated = c.AddToHand(TestCards.Defend());
            Assert.IsTrue(generated.Sealed);

            List<CardInstance> tokens = c.Hand.Where(card => card.IsToken).ToList();
            Assert.AreEqual(5, tokens.Count);
            Assert.IsTrue(tokens.All(t => !t.Sealed && t.Cost == 0 && t.Has(CardKeywords.Exhaust)));

            int hpBefore = enemy.Hp;
            Assert.IsTrue(c.TryPlay(tokens[0], enemy, out fail), fail.ToString());
            Assert.AreEqual(hpBefore - 6, enemy.Hp, "취권 연타: 3 x 2 hits");
            Assert.Contains(tokens[0], c.ExhaustPile.ToList());
        }

        [Test]
        public void Li_OverdrinkSealClearsAtTurnEndAndBlocksDrinkNextTurnOnly()
        {
            EnemyCombatant enemy = Passive();
            var drinkByEffect = new FakeCard("li_drink_alt") { Cost = 0, Keywords = CardKeywords.Innate | CardKeywords.Retain }
                .With(new DrinkEffect(1));
            var drink = LiDrink();
            drink.Keywords |= CardKeywords.Retain;
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(10, drink, drinkByEffect), bac, null, enemy);
            c.Start();

            bac.GainGauge(c, BacMechanic.MaxBac);
            Assert.IsTrue(InHand(c, "li_drink").Sealed);

            bac.OnTurnEnd(c);
            Assert.IsFalse(c.Hand.Any(card => card.Sealed), "OnTurnEnd clears all seals");

            Assert.IsTrue(c.EndTurn());
            Assert.AreEqual(2, c.Turn);
            Assert.IsFalse(c.Hand.Any(card => card.Sealed));
            Assert.IsFalse(c.Hand.Any(card => card.IsToken), "unplayed tokens are exhausted");
            Assert.IsFalse(c.SealDrawsThisTurn);
            Assert.IsTrue(bac.DrinkBlockedThisTurn);
            Assert.IsFalse(bac.OverdrunkThisTurn);

            Assert.IsFalse(c.TryPlay(InHand(c, "li_drink"), null, out PlayFail fail));
            Assert.AreEqual(PlayFail.BlockedByMechanic, fail);
            Assert.IsFalse(c.TryPlay(InHand(c, "li_drink_alt"), null, out fail), "any DrinkEffect card is blocked");
            Assert.AreEqual(PlayFail.BlockedByMechanic, fail);
            Assert.IsFalse(bac.TryDrink(c, 1));

            Assert.IsTrue(c.EndTurn());
            Assert.IsFalse(bac.DrinkBlockedThisTurn, "block lasts one turn");
            bac.SpendGauge(int.MaxValue);
            Assert.IsTrue(c.TryPlay(InHand(c, "li_drink"), null, out fail), fail.ToString());
            Assert.AreEqual(1, bac.Bac);
        }

        [Test]
        public void Li_OverdrinkTriggersOnlyOnReachingFive()
        {
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), bac, null, Passive());
            c.Start();
            bac.GainGauge(c, 9);
            Assert.AreEqual(BacMechanic.MaxBac, bac.Bac, "clamped");
            Assert.AreEqual(5, c.Hand.Count(card => card.IsToken));

            c.EndTurn();
            Assert.IsFalse(bac.OverdrunkThisTurn);
            bac.GainGauge(c, 1); // still at 5: no transition, no second overdrink
            Assert.IsFalse(bac.OverdrunkThisTurn);
            Assert.AreEqual(0, c.Hand.Count(card => card.IsToken));
            Assert.IsFalse(c.Hand.Any(card => card.Sealed));
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        public void Li_UltimateConsumesAllBacForNHitsAndCancelsAtThree(int bacLevel, bool cancels)
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Attack(10));
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(6, LiR()), bac, null, enemy);
            c.Start();
            bac.GainGauge(c, bacLevel);

            int hitCount = 0;
            c.DamageDealt += (src, tgt, hp, blocked) => { if (tgt == enemy) hitCount++; };
            Assert.IsTrue(c.TryPlay(InHand(c, "li_r"), enemy, out PlayFail fail), fail.ToString());

            Assert.AreEqual(0, bac.Bac, "R consumes all BAC");
            Assert.AreEqual(bacLevel, hitCount);
            Assert.AreEqual(200 - 5 * bacLevel, enemy.Hp);
            Assert.AreEqual(cancels, enemy.CurrentIntent.Cancelled);
            Assert.AreEqual(cancels ? 0 : 10, c.PreviewIntentDamage(enemy));

            int playerHp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(cancels ? playerHp : playerHp - 10, c.Player.Hp);
            Assert.IsFalse(enemy.CurrentIntent.Cancelled, "cancel only lasts one round");
        }

        [Test]
        public void Li_UltimateDoesNotCancelImmuneBoss()
        {
            EnemyCombatant boss = CombatFactory.Dummy(200, Intent.Attack(10));
            boss.CancelImmune = true;
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(6, LiR()), bac, null, boss);
            c.Start();
            bac.GainGauge(c, 4);

            Assert.IsTrue(c.TryPlay(InHand(c, "li_r"), boss, out _));
            Assert.AreEqual(180, boss.Hp, "still deals 4 hits");
            Assert.IsFalse(boss.CurrentIntent.Cancelled);
        }

        [Test]
        public void Li_UltimateSealedAtFiveThenUsableNextTurnForFiveHits()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Attack(10));
            var r = LiR();
            r.Keywords |= CardKeywords.Retain;
            var bac = new BacMechanic(LiToken);
            CombatContext c = CombatFactory.Build(WithFiller(8, r), bac, null, enemy);
            c.Start();
            bac.GainGauge(c, 5);
            Assert.IsFalse(c.TryPlay(InHand(c, "li_r"), enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.Sealed, fail);

            c.EndTurn();
            Assert.IsTrue(c.TryPlay(InHand(c, "li_r"), enemy, out fail), fail.ToString());
            Assert.AreEqual(175, enemy.Hp);
            Assert.IsTrue(enemy.CurrentIntent.Cancelled);
        }

        // ══════════════════════ Shoichi: 비약 (timed token) ══════════════════════

        private static FakeCard ShoichiDagger(int damage = 10, int hits = 1) => new FakeCard("shoichi_biyak")
        {
            NameKey = "비약", Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy,
            Keywords = CardKeywords.Timed | CardKeywords.Token, TimedSeconds = 3.0
        }.With(new DealDamageEffect(damage, hits));

        private static CombatContext ShoichiCombat(out DaggerMechanic daggers, FakeCard dagger,
            IEnumerable<ICardData> deck = null, params EnemyCombatant[] enemies)
        {
            daggers = new DaggerMechanic(() => dagger);
            if (enemies.Length == 0)
                enemies = new[] { Passive() };
            CombatContext c = CombatFactory.Build(deck ?? CombatFactory.Starter(0, 6), daggers, null, enemies);
            c.Start();
            return c;
        }

        [Test]
        public void Shoichi_DropDaggerSpawnsTimedCardsOnCombatClock()
        {
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger());
            c.Tick(0.5);
            List<CardInstance> spawned = daggers.DropDagger(c, 2);

            Assert.AreEqual(2, spawned.Count);
            Assert.AreEqual(3.0, (double)DaggerMechanic.DefaultTimedSeconds, 1e-12);
            foreach (CardInstance d in spawned)
            {
                Assert.IsTrue(c.Hand.Contains(d));
                Assert.IsTrue(daggers.IsDagger(d));
                Assert.AreEqual(0.5, d.Timer.StartedAt, 1e-12);
                Assert.AreEqual(3.5, d.Timer.ExpiresAt, 1e-12);
                Assert.AreEqual(1.0, daggers.CurrentMultiplier(d, c), 1e-12);
            }
        }

        [Test]
        public void Shoichi_DropDaggerEffectFromCard()
        {
            var thrower = new FakeCard("shoichi_throw") { Cost = 1, Keywords = CardKeywords.Innate }.With(new DropDaggerEffect(3));
            var deck = new List<ICardData> { thrower };
            deck.AddRange(CombatFactory.Starter(0, 6));
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger(), deck);

            Assert.IsTrue(c.TryPlay(InHand(c, "shoichi_throw"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(3, c.Hand.Count(daggers.IsDagger));
        }

        [TestCase(0.0, 10)]   // fraction 1.0 → x1.0
        [TestCase(1.5, 5)]    // fraction 0.5 → x0.5
        [TestCase(2.4, 2)]    // fraction 0.2 → x0.2
        [TestCase(2.999, 0)]  // fraction ~0 → ~x0 (linear decay to 0)
        public void Shoichi_DaggerDamageDecaysWithRemainingTime(double elapsed, int expected)
        {
            EnemyCombatant enemy = Passive(100);
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger(10), null, enemy);
            CardInstance dagger = daggers.DropDagger(c, 1)[0];
            c.Tick(elapsed);

            Assert.IsTrue(c.TryPlay(dagger, enemy, out PlayFail fail), fail.ToString());
            Assert.AreEqual(100 - expected, enemy.Hp);
            Assert.Contains(dagger, c.ExhaustPile.ToList(), "played Timed cards exhaust");
            Assert.AreEqual(1, daggers.DaggersRecoveredThisTurn);
        }

        [Test]
        public void Shoichi_DamageMultiplierIsSnapshottedAtPlayTime()
        {
            EnemyCombatant enemy = Passive(100);
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger(10, 2), null, enemy);
            CardInstance dagger = daggers.DropDagger(c, 1)[0];
            c.Tick(1.5);

            var seen = new List<double?>();
            var hits = new List<int>();
            c.DamageDealt += (src, tgt, hp, blocked) =>
            {
                seen.Add(daggers.SnapshotFor(dagger));
                hits.Add(hp + blocked);
                c.Tick(1.0); // clock is frozen while resolving; snapshot is fixed regardless
            };
            Assert.IsTrue(c.TryPlay(dagger, enemy, out _));

            Assert.AreEqual(1.5, c.Now, 1e-12, "clock did not advance during resolution");
            CollectionAssert.AreEqual(new double?[] { 0.5, 0.5 }, seen);
            CollectionAssert.AreEqual(new[] { 5, 5 }, hits);
            Assert.IsNull(daggers.SnapshotFor(dagger), "snapshot cleared after play");
        }

        [Test]
        public void Shoichi_CustomDecayCurve()
        {
            EnemyCombatant enemy = Passive(100);
            var dagger = ShoichiDagger(10);
            var daggers = new DaggerMechanic(() => dagger, 3.0, f => f >= 0.5 ? 2.0 : 1.0);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(0, 6), daggers, null, enemy);
            c.Start();
            CardInstance d = daggers.DropDagger(c, 1)[0];
            Assert.IsTrue(c.TryPlay(d, enemy, out _));
            Assert.AreEqual(80, enemy.Hp);
        }

        [Test]
        public void Shoichi_DaggerExpiresExactlyAtBoundaryToExhaust()
        {
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger());
            CardInstance dagger = daggers.DropDagger(c, 1)[0];
            int expiredEvents = 0;
            c.CardExpired += card => { if (card == dagger) expiredEvents++; };

            c.Tick(2.9999);
            Assert.IsTrue(c.Hand.Contains(dagger), "still alive just before the boundary");
            Assert.AreEqual(PlayFail.None, c.CanPlay(dagger, null));

            c.Tick(0.0001);
            Assert.GreaterOrEqual(c.Now, dagger.Timer.ExpiresAt - 1e-9);
            c.Tick(1e-9); // guarantees Now >= ExpiresAt despite float summation
            Assert.IsFalse(c.Hand.Contains(dagger));
            Assert.Contains(dagger, c.ExhaustPile.ToList());
            Assert.IsFalse(c.DiscardPile.Contains(dagger));
            Assert.AreEqual(1, expiredEvents);
            Assert.AreEqual(1, daggers.DaggersExpiredThisTurn);
            Assert.AreEqual(0, daggers.DaggersRecoveredThisTurn);

            Assert.IsFalse(c.TryPlay(dagger, null, out PlayFail fail));
            Assert.AreEqual(PlayFail.Expired, fail);
        }

        [Test]
        public void Shoichi_ExpiryWinsAtExactBoundary()
        {
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger());
            CardInstance dagger = daggers.DropDagger(c, 1)[0];
            c.Tick(3.0); // Now == ExpiresAt exactly (0 + 3.0)
            Assert.AreEqual(dagger.Timer.ExpiresAt, c.Now);
            Assert.IsFalse(c.TryPlay(dagger, null, out PlayFail fail));
            Assert.AreEqual(PlayFail.Expired, fail);
            Assert.Contains(dagger, c.ExhaustPile.ToList());
        }

        [Test]
        public void Shoichi_RecoveredCountFeedsAoePayoffAndResetsNextTurn()
        {
            EnemyCombatant a = Passive(100), b = Passive(100);
            var payoff = new FakeCard("shoichi_storm") { Type = CardType.Attack, Cost = 1, Target = TargetMode.AllEnemies,
                Keywords = CardKeywords.Innate | CardKeywords.Retain }.With(new RecoveredDaggerStrikeEffect(2, 3));
            var deck = new List<ICardData> { payoff };
            deck.AddRange(CombatFactory.Starter(0, 8));
            CombatContext c = ShoichiCombat(out DaggerMechanic daggers, ShoichiDagger(10), deck, a, b);

            List<CardInstance> spawned = daggers.DropDagger(c, 3);
            Assert.IsTrue(c.TryPlay(spawned[0], a, out _));
            Assert.IsTrue(c.TryPlay(spawned[1], b, out _));
            Assert.AreEqual(2, daggers.DaggersRecoveredThisTurn);
            Assert.AreEqual(90, a.Hp);
            Assert.AreEqual(90, b.Hp);

            Assert.IsTrue(c.TryPlay(InHand(c, "shoichi_storm"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(82, a.Hp, "2 + 3 x 2 recovered");
            Assert.AreEqual(82, b.Hp);
            Assert.AreEqual(daggers.PassiveStacks, daggers.Snapshot().Gauge, "HUD pips show 부당이득 stacks");
            Assert.AreEqual(DaggerMechanic.MaxPassiveStacks, daggers.Snapshot().GaugeMax);

            c.EndTurn();
            Assert.AreEqual(0, daggers.DaggersRecoveredThisTurn);
            Assert.AreEqual(2, daggers.DaggersRecoveredThisCombat);
            Assert.Contains(spawned[2], c.ExhaustPile.ToList(), "unplayed dagger exhausts at end of turn");
        }

        // ══════════════════════ Eva: VF ══════════════════════

        private static FakeCard EvaBuild(int vf) => new FakeCard("eva_build")
        {
            Cost = 0, Keywords = CardKeywords.Innate | CardKeywords.Retain
        }.With(new GainGaugeEffect(vf));

        private static FakeCard EvaW(bool exhaust = true) => new FakeCard("eva_w")
        {
            NameKey = "속박의 빛", Cost = 1, Target = TargetMode.Enemy, Rarity = CardRarity.Ultimate,
            Keywords = (exhaust ? CardKeywords.Exhaust : CardKeywords.None) | CardKeywords.Innate
        }.With(new BindingLightEffect(BindingLightEffect.DefaultVfCost));

        [Test]
        public void Eva_GaugeBuildsAndClampsToMax()
        {
            var vf = new VfMechanic(10);
            CombatContext c = CombatFactory.Build(WithFiller(6, EvaBuild(4)), vf, null, Passive());
            c.Start();

            CardInstance build = InHand(c, "eva_build");
            Assert.IsTrue(c.TryPlay(build, null, out _));
            Assert.AreEqual(4, vf.Vf);
            vf.GainGauge(c, 100);
            Assert.AreEqual(10, vf.Vf);
            Assert.IsTrue(vf.Snapshot().Overloaded);
            Assert.AreEqual(10, vf.Snapshot().GaugeMax);
            vf.GainGauge(c, -5);
            Assert.AreEqual(10, vf.Vf, "negative gain ignored");
        }

        [Test]
        public void Eva_VfPerAttackBuildsAfterAttacks()
        {
            EnemyCombatant enemy = Passive(100);
            var vf = new VfMechanic(10, vfPerAttack: 2);
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(3, 3), vf, null, enemy);
            c.Start();
            CardInstance strike = c.Hand.FirstOrDefault(card => card.Def.Id == "strike");
            CardInstance defend = c.Hand.FirstOrDefault(card => card.Def.Id == "defend");
            Assume.That(strike != null && defend != null);

            Assert.IsTrue(c.TryPlay(strike, enemy, out _));
            Assert.AreEqual(2, vf.Vf);
            Assert.IsTrue(c.TryPlay(defend, null, out _));
            Assert.AreEqual(2, vf.Vf, "skills do not build VF");
        }

        [Test]
        public void Eva_SpendCardBlockedWithoutEnoughVfAndPaysWhenAble()
        {
            EnemyCombatant enemy = Passive(100);
            var spender = new FakeCard("eva_lance") { Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy,
                Keywords = CardKeywords.Innate | CardKeywords.Retain }.With(new SpendVfEffect(3)).With(new DealDamageEffect(12));
            var vf = new VfMechanic(10);
            CombatContext c = CombatFactory.Build(WithFiller(6, spender), vf, null, enemy);
            c.Start();
            vf.GainGauge(c, 2);

            CardInstance lance = InHand(c, "eva_lance");
            Assert.AreEqual(3, VfMechanic.VfCostOf(lance));
            Assert.IsFalse(c.TryPlay(lance, enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.BlockedByMechanic, fail);
            Assert.AreEqual(3, c.Energy, "no energy spent on a blocked play");

            vf.GainGauge(c, 2);
            Assert.IsTrue(c.TryPlay(lance, enemy, out fail), fail.ToString());
            Assert.AreEqual(1, vf.Vf);
            Assert.AreEqual(88, enemy.Hp);
        }

        [Test]
        public void Eva_BurstSpendsAllVf()
        {
            EnemyCombatant enemy = Passive(100);
            var burst = new FakeCard("eva_burst") { Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy,
                Keywords = CardKeywords.Innate }.With(new VfBurstEffect(2, minVf: 2));
            var vf = new VfMechanic(10);
            CombatContext c = CombatFactory.Build(WithFiller(6, burst), vf, null, enemy);
            c.Start();
            vf.GainGauge(c, 1);
            Assert.AreEqual(PlayFail.BlockedByMechanic, c.CanPlay(InHand(c, "eva_burst"), enemy));

            vf.GainGauge(c, 6);
            Assert.IsTrue(c.TryPlay(InHand(c, "eva_burst"), enemy, out _));
            Assert.AreEqual(0, vf.Vf);
            Assert.AreEqual(86, enemy.Hp, "2 x 7 VF");
        }

        [Test]
        public void Eva_WAppliesWeakCostsHighVfAndExhaustsWithoutStun()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(100, Intent.Attack(8));
            var vf = new VfMechanic(10);
            CombatContext c = CombatFactory.Build(WithFiller(8, EvaW()), vf, null, enemy);
            c.Start();
            vf.GainGauge(c, BindingLightEffect.DefaultVfCost - 1);

            CardInstance w = InHand(c, "eva_w");
            Assert.IsFalse(c.TryPlay(w, enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.BlockedByMechanic, fail, "W needs high VF");

            vf.GainGauge(c, 3);
            Assert.AreEqual(8, vf.Vf);
            Assert.IsTrue(c.TryPlay(w, enemy, out fail), fail.ToString());
            Assert.AreEqual(2, vf.Vf, "W costs 6 VF");
            Assert.Contains(w, c.ExhaustPile.ToList());
            Assert.IsTrue(enemy.HasStatus(StatusIds.Weak));
            Assert.IsFalse(enemy.CurrentIntent.Cancelled, "no hard stun");
            Assert.AreEqual(6, c.PreviewIntentDamage(enemy), "Weak: 8 x 0.75");

            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(hp - 6, c.Player.Hp, "enemy still acts, at 25% less");
            Assert.IsTrue(enemy.HasStatus(StatusIds.Weak), "Weak lasts 2 enemy turns");

            hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(hp - 6, c.Player.Hp);
            Assert.IsFalse(enemy.HasStatus(StatusIds.Weak), "Weak wears off: not permanent");
            Assert.AreEqual(8, c.PreviewIntentDamage(enemy));
        }

        [Test]
        public void Eva_WWithoutExhaustIsUnplayable()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(100, Intent.Attack(8));
            var vf = new VfMechanic(10, startingVf: 10);
            CombatContext c = CombatFactory.Build(WithFiller(6, EvaW(exhaust: false)), vf, null, enemy);
            c.Start();
            Assert.IsFalse(c.TryPlay(InHand(c, "eva_w"), enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.Unplayable, fail);
            Assert.AreEqual(10, vf.Vf);
        }

        [Test]
        public void Eva_TrySpendIsAllOrNothing()
        {
            var vf = new VfMechanic(5, startingVf: 3);
            Assert.IsFalse(vf.TrySpend(4));
            Assert.AreEqual(3, vf.Vf);
            Assert.IsTrue(vf.TrySpend(3));
            Assert.AreEqual(0, vf.Vf);
            Assert.AreEqual(0, vf.SpendUpTo(int.MaxValue));
        }
    }
}
