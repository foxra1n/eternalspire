using System.Linq;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Map;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 15: Charge broken by Stun / cancel OR heavy damage, and the ER chapter bosses.</summary>
    public sealed class Phase15BossesTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static CombatContext Fight(GameDatabase db, string id)
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), db.FindEnemy(id).CreateCombatant());
            c.Start();
            return c;
        }

        /// <summary>Ends turns until the enemy reveals its Charge (player HP topped up so nothing dies).</summary>
        private static EnemyCombatant AdvanceToCharge(CombatContext c)
        {
            EnemyCombatant enemy = c.Enemies[0];
            for (int i = 0; i < 8 && enemy.CurrentIntent.Kind != IntentKind.Charge; i++)
            {
                c.Player.Hp = c.Player.MaxHp;
                c.EndTurn();
            }
            Assert.AreEqual(IntentKind.Charge, enemy.CurrentIntent.Kind);
            c.Player.Hp = c.Player.MaxHp;
            return enemy;
        }

        /// <summary>Asserts the next two enemy turns contain no Heavy Slam and the player is never stunned.</summary>
        private static void AssertSlamSkipped(CombatContext c, EnemyCombatant enemy)
        {
            c.EndTurn();
            Assert.AreNotEqual(IntentKind.HeavyStunAttack, enemy.CurrentIntent.Kind, "slam skipped after interrupt");
            for (int i = 0; i < 2; i++)
            {
                c.Player.Hp = c.Player.MaxHp;
                c.EndTurn();
                Assert.IsFalse(c.IsPlayerStunned);
            }
        }

        // ───────── Charge break threshold ─────────

        [TestCase("bear", 15)]
        [TestCase("mutant_bear", 22)]
        [TestCase("omega", 20)]
        [TestCase("wickeline", 28)]
        public void ChargeBreakDamage_IsConfigured(string id, int threshold)
        {
            GameDatabase db = LoadSample();
            EnemyDef def = db.FindEnemy(id);
            Assert.AreEqual(threshold, def.chargeBreakDamage);
            Assert.AreEqual(threshold, def.CreateCombatant().ChargeBreakDamage);
            Assert.IsTrue(def.intentPattern.Any(i => i.kind == IntentKind.Charge));
        }

        [TestCase("bear")]
        [TestCase("mutant_bear")]
        public void Charge_NotBrokenBySixDamage(string id)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = AdvanceToCharge(c);
            int threshold = bear.ChargeBreakDamage;
            Assert.AreEqual(threshold, bear.ChargeBreakRemaining);

            c.ApplyDamage(c.Player, bear, 6);
            Assert.IsFalse(bear.CurrentIntent.Cancelled);
            Assert.AreEqual(threshold - 6, bear.ChargeBreakRemaining);

            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(IntentKind.HeavyStunAttack, bear.CurrentIntent.Kind);
            Assert.AreEqual(0, bear.ChargeBreakRemaining, "no break counter outside a Charge");
            c.EndTurn();
            Assert.That(c.Player.Hp, Is.LessThan(hp));
            Assert.IsTrue(c.IsPlayerStunned);
        }

        [TestCase("bear")]
        [TestCase("mutant_bear")]
        public void Charge_BrokenByCumulativeDamage_SkipsSlam(string id)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = AdvanceToCharge(c);
            int threshold = bear.ChargeBreakDamage;

            c.ApplyDamage(c.Player, bear, 6);
            c.ApplyDamage(c.Player, bear, threshold - 7);
            Assert.IsFalse(bear.CurrentIntent.Cancelled, "one short of the threshold");
            Assert.AreEqual(1, bear.ChargeBreakRemaining);
            c.ApplyDamage(c.Player, bear, 1);
            Assert.IsTrue(bear.CurrentIntent.Cancelled, "cumulative damage >= threshold breaks the charge");
            Assert.AreEqual(0, bear.ChargeBreakRemaining);

            AssertSlamSkipped(c, bear);
        }

        [Test]
        public void Charge_BlockedDamageDoesNotCount()
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, "bear");
            EnemyCombatant bear = AdvanceToCharge(c);
            bear.Block = 100;
            c.ApplyDamage(c.Player, bear, 40);
            Assert.IsFalse(bear.CurrentIntent.Cancelled);
            Assert.AreEqual(bear.ChargeBreakDamage, bear.ChargeBreakRemaining);
        }

        [Test]
        public void Charge_DamageBeforeChargeTurnDoesNotCarryOver()
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, "bear");
            EnemyCombatant bear = c.Enemies[0];
            Assert.AreNotEqual(IntentKind.Charge, bear.CurrentIntent.Kind);
            c.ApplyDamage(c.Player, bear, 14);
            c.EndTurn();
            Assert.AreEqual(IntentKind.Charge, bear.CurrentIntent.Kind);
            Assert.AreEqual(bear.ChargeBreakDamage, bear.ChargeBreakRemaining);
            c.ApplyDamage(c.Player, bear, 6);
            Assert.IsFalse(bear.CurrentIntent.Cancelled);
        }

        [TestCase("bear", true)]
        [TestCase("mutant_bear", true)]
        [TestCase("bear", false)]
        [TestCase("mutant_bear", false)]
        public void Charge_BrokenByStunOrCancel(string id, bool stun)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = AdvanceToCharge(c);
            if (stun)
                Assert.IsTrue(c.ApplyStatus(bear, StatusIds.Stun, 1, 1));
            else
                Assert.IsTrue(bear.TryCancelIntent());
            Assert.IsTrue(bear.CurrentIntent.Cancelled);
            AssertSlamSkipped(c, bear);
        }

        [Test]
        public void Wickeline_CancelImmuneForNormalIntents_ButChargeBreaks()
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, "wickeline");
            EnemyCombatant boss = c.Enemies[0];
            Assert.IsTrue(boss.CancelImmune);
            Assert.IsFalse(boss.TryCancelIntent(), "opening attack is cancel-immune");
            AdvanceToCharge(c);
            c.ApplyDamage(c.Player, boss, 28);
            Assert.IsTrue(boss.CurrentIntent.Cancelled);
            AssertSlamSkipped(c, boss);
        }

        // ───────── ER bosses ─────────

        [Test]
        public void BossPools_PerChapter()
        {
            CollectionAssert.AreEqual(new[] { "mutant_bear" }, EncounterCatalog.Pool(RoomKind.Boss, 1).Single().EnemyIds);
            CollectionAssert.AreEqual(new[] { "alpha", "omega" }, EncounterCatalog.Pool(RoomKind.Boss, 2).Single().EnemyIds);
            CollectionAssert.AreEqual(new[] { "wickeline" }, EncounterCatalog.Pool(RoomKind.Boss, 3).Single().EnemyIds);
        }

        [TestCase("alpha", "알파", false)]
        [TestCase("omega", "오메가", false)]
        [TestCase("wickeline", "위클라인", true)]
        public void Bosses_RegisteredWithKoreanNames(string id, string name, bool cancelImmune)
        {
            GameDatabase db = LoadSample();
            EnemyDef def = db.FindEnemy(id);
            Assert.IsNotNull(def, id);
            Assert.AreEqual(name, db.T(def.nameKey));
            Assert.AreEqual(cancelImmune, def.cancelImmune);
            Assert.IsNotNull(def.sprite);
            Assert.IsTrue(db.enemies.Contains(def));
        }

        [Test]
        public void Alpha_AttacksBleedsAndRalliesPack()
        {
            GameDatabase db = LoadSample();
            EnemyDef alpha = db.FindEnemy("alpha");
            Assert.That(alpha.maxHp, Is.InRange(65, 85));
            Assert.IsTrue(alpha.intentPattern.Any(i => i.kind == IntentKind.Attack && string.IsNullOrEmpty(i.statusId)));
            Assert.IsTrue(alpha.intentPattern.Any(i => i.statusId == StatusIds.Bleed && i.statusStacks > 0));
            Assert.IsTrue(alpha.intentPattern.Any(i => i.kind == IntentKind.PackBuff));
        }

        [Test]
        public void Omega_ChargesThenSlams()
        {
            GameDatabase db = LoadSample();
            EnemyDef omega = db.FindEnemy("omega");
            Assert.That(omega.maxHp, Is.InRange(75, 95));
            int charge = omega.intentPattern.FindIndex(i => i.kind == IntentKind.Charge);
            Assert.That(charge, Is.GreaterThanOrEqualTo(0));
            Assert.AreEqual(IntentKind.HeavyStunAttack, omega.intentPattern[charge + 1].kind);
            Assert.IsTrue(omega.intentPattern.Any(i => i.kind == IntentKind.AttackDefend));
        }

        [Test]
        public void Wickeline_PatternBleedMultiHitChargeSlam()
        {
            GameDatabase db = LoadSample();
            EnemyDef boss = db.FindEnemy("wickeline");
            Assert.That(boss.maxHp, Is.InRange(140, 180));
            IntentKind[] kinds = boss.intentPattern.Select(i => i.kind).ToArray();
            CollectionAssert.AreEqual(
                new[] { IntentKind.Attack, IntentKind.Attack, IntentKind.Charge, IntentKind.HeavyStunAttack }, kinds);
            Assert.AreEqual(StatusIds.Bleed, boss.intentPattern[0].statusId);
            Assert.That(boss.intentPattern[1].hits, Is.GreaterThan(1));
        }
    }
}
