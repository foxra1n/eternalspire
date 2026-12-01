using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Map;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 14: ER chapter regions (숲 / 학교 / 연구소) and wild-animal mechanics (출혈, 기절, 무리, 곰 강타).</summary>
    public sealed class Phase14ChapterMobsTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static CombatContext Fight(params EnemyCombatant[] enemies)
        {
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemies);
            c.Start();
            return c;
        }

        private static CombatContext Fight(GameDatabase db, params string[] enemyIds) =>
            Fight(enemyIds.Select(id => db.FindEnemy(id).CreateCombatant()).ToArray());

        private static EnemyCombatant Passive(int hp = 200) => CombatFactory.Dummy(hp, Intent.Defend(0));

        // ───────── Regions ─────────

        [TestCase(1, "숲", ChapterRegions.Forest)]
        [TestCase(2, "학교", ChapterRegions.School)]
        [TestCase(3, "연구소", ChapterRegions.Lab)]
        public void Region_PerChapter(int chapter, string name, string id)
        {
            ChapterRegion region = ChapterRegions.ForChapter(chapter);
            Assert.AreEqual(name, region.DefaultName);
            Assert.AreEqual(id, region.Id);
            Assert.AreEqual($"region.ch{chapter}", region.NameKey);

            GameDatabase db = LoadSample();
            Assert.AreEqual(name, db.T($"region.ch{chapter}"));
            Assert.AreEqual(name, db.RegionName(chapter));
            RegionEntry entry = db.FindRegion(chapter);
            Assert.IsNotNull(entry);
            Assert.AreEqual(chapter, entry.chapter);
            Assert.AreEqual(id, entry.id);
        }

        [Test]
        public void Region_ClampsOutOfRangeChapters()
        {
            Assert.AreEqual("숲", ChapterRegions.ForChapter(0).DefaultName);
            Assert.AreEqual("연구소", ChapterRegions.ForChapter(7).DefaultName);
            GameDatabase db = LoadSample();
            Assert.AreEqual(3, db.regions.Count);
            Assert.AreEqual("연구소", db.RegionName(4));
        }

        // ───────── Bleed ─────────

        [Test]
        public void Bleed_TicksAtTurnStart_IgnoresBlock_AndDecays()
        {
            EnemyCombatant enemy = Passive();
            CombatContext c = Fight(enemy);
            c.ApplyStatus(c.Player, StatusIds.Bleed, 3, 1);
            c.ApplyStatus(enemy, StatusIds.Bleed, 4, 1);
            Assert.AreEqual(3, c.Player.StacksOf(StatusIds.Bleed));

            int playerHp = c.Player.Hp, enemyHp = enemy.Hp;
            Assert.IsTrue(c.EndTurn());
            // Enemy bled 4 at the start of its turn, then decayed to 3.
            Assert.AreEqual(enemyHp - 4, enemy.Hp);
            Assert.AreEqual(3, enemy.StacksOf(StatusIds.Bleed));
            // Player bled 3 at the start of the next turn (Block is ignored), then decayed to 2.
            Assert.AreEqual(playerHp - 3, c.Player.Hp);
            Assert.AreEqual(2, c.Player.StacksOf(StatusIds.Bleed));

            c.Player.Block = 50;
            c.EndTurn();
            c.EndTurn();
            Assert.AreEqual(playerHp - 3 - 2 - 1, c.Player.Hp, "Block never stops Bleed");
            Assert.IsFalse(c.Player.HasStatus(StatusIds.Bleed), "Bleed is gone after decaying to 0");
        }

        [Test]
        public void Bleed_CanKillAnEnemyBeforeItActs()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(3, Intent.Attack(30));
            CombatContext c = Fight(enemy);
            c.ApplyStatus(enemy, StatusIds.Bleed, 5, -1);
            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(CombatPhase.Victory, c.Phase);
            Assert.AreEqual(hp, c.Player.Hp);
        }

        // ───────── Stun ─────────

        [Test]
        public void Stun_PlayerSkipsTurnCleanly_EndTurnClearsIt()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.HeavyStunAttack(5), Intent.Defend(0), Intent.Defend(0));
            CombatContext c = Fight(enemy);
            c.EndTurn();

            Assert.IsTrue(c.IsPlayerStunned);
            Assert.AreEqual(0, c.Energy);
            Assert.AreEqual(CombatPhase.PlayerInput, c.Phase);
            CardInstance card = c.Hand.First();
            Assert.AreEqual(PlayFail.Stunned, c.CanPlay(card, enemy));
            Assert.IsFalse(c.TryPlay(card, enemy, out PlayFail fail));
            Assert.AreEqual(PlayFail.Stunned, fail);
            c.GainEnergy(2);
            Assert.AreEqual(0, c.Energy, "no energy while stunned");

            Assert.IsTrue(c.EndTurn(), "End Turn is always allowed");
            Assert.IsFalse(c.IsPlayerStunned);
            Assert.AreEqual(c.Config.EnergyPerTurn, c.Energy);
            Assert.AreEqual(PlayFail.None, c.CanPlay(c.Hand.First(h => h.Cost <= c.Energy), enemy));
        }

        [Test]
        public void Stun_OnEnemy_CancelsIntent_AndIsNotStored()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Attack(9));
            CombatContext c = Fight(enemy);
            c.Queue.Enqueue(new ApplyStatusAction(enemy, StatusIds.Stun, 1, 1));
            c.Queue.Drain(c);
            Assert.IsTrue(enemy.CurrentIntent.Cancelled);
            Assert.IsFalse(enemy.HasStatus(StatusIds.Stun));
            Assert.AreEqual(0, c.PreviewIntentDamage(enemy));
            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(hp, c.Player.Hp);
        }

        // ───────── Pack (무리) ─────────

        [Test]
        public void Wolf_PackBuff_GivesEveryLivingEnemyStrength()
        {
            var wolf = new EnemyCombatant("wolf", 40, new CyclingIntentSource(Intent.PackBuff(StatusIds.Strength, 2)));
            EnemyCombatant ally = Passive();
            EnemyCombatant dead = Passive();
            CombatContext c = Fight(wolf, ally, dead);
            dead.Hp = 0;
            c.EndTurn();
            Assert.AreEqual(2, wolf.StacksOf(StatusIds.Strength));
            Assert.AreEqual(2, ally.StacksOf(StatusIds.Strength));
            Assert.AreEqual(0, dead.StacksOf(StatusIds.Strength));
        }

        [Test]
        public void Wolf_Content_PackAttackScalesWithLivingAllies_AndRallies()
        {
            GameDatabase db = LoadSample();
            EnemyDef def = db.FindEnemy("wolf");
            Assert.IsTrue(def.intentPattern.Any(i => i.kind == IntentKind.PackBuff && i.statusId == StatusIds.Strength));
            Assert.IsTrue(def.intentPattern.Any(i => i.packBonus > 0));

            CombatContext c = Fight(db, "wolf", "wolf", "wolf");
            EnemyCombatant first = c.Enemies[0];
            Intent intent = first.CurrentIntent;
            Assert.That(intent.PackBonus, Is.GreaterThan(0));
            int full = c.PreviewIntentDamage(first);
            Assert.AreEqual(intent.Damage + intent.PackBonus * 2, full);
            c.Enemies[1].Hp = 0;
            Assert.AreEqual(full - intent.PackBonus, c.PreviewIntentDamage(first));
        }

        [TestCase("wild_dog")]
        [TestCase("mutant_dog")]
        public void Dogs_InflictBleed_AndScaleWithPack(string id)
        {
            GameDatabase db = LoadSample();
            EnemyDef def = db.FindEnemy(id);
            Assert.IsTrue(def.intentPattern.Any(i => i.statusId == StatusIds.Bleed && i.statusStacks > 0), "bleeding bite");
            Assert.IsTrue(def.intentPattern.Any(i => i.packBonus > 0), "pack scaling");

            CombatContext solo = Fight(db, id);
            Intent bite = solo.Enemies[0].CurrentIntent;
            Assert.AreEqual(StatusIds.Bleed, bite.StatusId);
            Assert.AreEqual(bite.Damage, solo.PreviewIntentDamage(solo.Enemies[0]), "no pack bonus alone");
            int hp = solo.Player.Hp;
            solo.EndTurn();
            // Bite lands, Bleed is applied, then ticks once at the player's turn start.
            Assert.AreEqual(hp - bite.Damage * bite.Hits - bite.StatusStacks, solo.Player.Hp);
            Assert.AreEqual(bite.StatusStacks - 1, solo.Player.StacksOf(StatusIds.Bleed));

            CombatContext pack = Fight(db, id, id, id);
            Assert.AreEqual(bite.Damage + bite.PackBonus * 2, pack.PreviewIntentDamage(pack.Enemies[0]));
        }

        // ───────── Bears: Charge -> Heavy Slam + Stun ─────────

        private static void AdvanceToCharge(CombatContext c, EnemyCombatant bear)
        {
            for (int i = 0; i < 6 && bear.CurrentIntent.Kind != IntentKind.Charge; i++)
            {
                c.Player.Hp = c.Player.MaxHp;
                c.EndTurn();
            }
            Assert.AreEqual(IntentKind.Charge, bear.CurrentIntent.Kind);
            c.Player.Hp = c.Player.MaxHp;
        }

        [TestCase("bear")]
        [TestCase("mutant_bear")]
        public void Bear_ChargeThenHeavySlamStuns(string id)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = c.Enemies[0];
            AdvanceToCharge(c, bear);
            Assert.AreEqual(0, c.PreviewIntentDamage(bear), "charging does not attack");

            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(hp, c.Player.Hp, "Charge turn deals no damage");
            Assert.AreEqual(IntentKind.HeavyStunAttack, bear.CurrentIntent.Kind);
            int slam = c.PreviewIntentDamage(bear);
            Assert.That(slam, Is.GreaterThanOrEqualTo(20));

            c.EndTurn();
            Assert.AreEqual(hp - slam, c.Player.Hp);
            Assert.IsTrue(c.IsPlayerStunned);
            Assert.AreEqual(0, c.Energy);
            c.EndTurn();
            Assert.IsFalse(c.IsPlayerStunned);
        }

        [TestCase("bear")]
        [TestCase("mutant_bear")]
        public void Bear_DamageAndWeakDoNotInterrupt_StunDoes_AndSlamNeverFires(string id)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = c.Enemies[0];
            AdvanceToCharge(c, bear);

            c.ApplyDamage(c.Player, bear, 6);
            c.ApplyStatus(bear, StatusIds.Weak, 1, 2);
            Assert.IsFalse(bear.CurrentIntent.Cancelled, "chip damage / Weak never break the charge");

            Assert.IsTrue(c.ApplyStatus(bear, StatusIds.Stun, 1, 1), "Stun interrupts the charge (even 변이 곰)");
            Assert.IsTrue(bear.CurrentIntent.Cancelled);

            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreNotEqual(IntentKind.HeavyStunAttack, bear.CurrentIntent.Kind, "pattern resets past the slam");
            Assert.AreNotEqual(IntentKind.Charge, bear.CurrentIntent.Kind);
            for (int i = 0; i < 2; i++)
            {
                c.EndTurn();
                Assert.IsFalse(c.IsPlayerStunned, "no Heavy Slam after an interrupted charge");
                c.Player.Hp = hp;
            }
        }

        [TestCase("bear")]
        [TestCase("mutant_bear")]
        public void Bear_CancelOnRevealedSlam_PreventsSlamAndStun(string id)
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, id);
            EnemyCombatant bear = c.Enemies[0];
            AdvanceToCharge(c, bear);
            c.EndTurn();
            Assert.AreEqual(IntentKind.HeavyStunAttack, bear.CurrentIntent.Kind);

            Assert.IsTrue(bear.TryCancelIntent(), "Li R style cancel interrupts the slam");
            int hp = c.Player.Hp;
            c.EndTurn();
            Assert.AreEqual(hp, c.Player.Hp);
            Assert.IsFalse(c.IsPlayerStunned);
        }

        [Test]
        public void MutantBear_StaysCancelImmuneForNormalIntents()
        {
            GameDatabase db = LoadSample();
            CombatContext c = Fight(db, "mutant_bear");
            EnemyCombatant bear = c.Enemies[0];
            Assert.IsTrue(bear.CancelImmune);
            Assert.AreEqual(IntentKind.Attack, bear.CurrentIntent.Kind);
            Assert.IsFalse(bear.TryCancelIntent());
            Assert.IsFalse(c.ApplyStatus(bear, StatusIds.Stun, 1, 1));
        }
    }
}
