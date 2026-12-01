using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>
    /// Phase 18: Shoichi kit rebuild. Passive 부당이득 (5 stacks → free 비약), W 비약 timed AoE token,
    /// Q1 표리 → Q2 단검 분사 → 비약, E 협상 → 비약, R 무자비 → 4 비약, D draw 1 + 1 stack.
    /// </summary>
    public sealed class Phase18ShoichiTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static CombatContext StartShoichi(GameDatabase db, out DaggerMechanic daggers, params string[] enemyIds)
        {
            if (enemyIds.Length == 0)
                enemyIds = new[] { "bear" };
            CharacterDef hero = db.FindCharacter("shoichi");
            RunState run = hero.CreateRun(7);
            run.BeginChapter(1);
            daggers = (DaggerMechanic)hero.CreateMechanic(db);
            CombatContext combat = run.BeginCombat(enemyIds.Select(id => db.FindEnemy(id).CreateCombatant()).ToList(), daggers);
            combat.Start();
            combat.Energy = 10;
            return combat;
        }

        private static int Damage(CardDef card) => card.effects.OfType<DealDamageEffect>().Single().Amount;
        private static int Stacks(CardDef card) => card.effects.OfType<GainPassiveStackEffect>().Sum(e => e.Count);
        private static int Drops(CardDef card) => card.effects.OfType<DropDaggerEffect>().Sum(e => e.Count);
        private static int BiyakInHand(CombatContext c, DaggerMechanic d) => c.Hand.Count(d.IsDagger);

        // ── Content ──

        [Test]
        public void Biyak_IsSpecialTimedAoeTokenThatGrantsAStack()
        {
            GameDatabase db = LoadSample();
            CardDef biyak = db.FindCard(CharacterDef.ShoichiBiyakId);
            Assert.That(biyak.id, Is.EqualTo("shoichi_biyak"));
            Assert.That(db.T(biyak.nameKey), Is.EqualTo("비약"));
            Assert.That(biyak.rarity, Is.EqualTo(CardRarity.Special));
            Assert.That(biyak.keywords, Is.EqualTo(CardKeywords.Token | CardKeywords.Timed | CardKeywords.Exhaust));
            Assert.That(biyak.cost, Is.EqualTo(0));
            Assert.That(biyak.target, Is.EqualTo(TargetMode.AllEnemies));
            Assert.That(biyak.timedSeconds, Is.EqualTo(3.0));
            Assert.That(Damage(biyak), Is.EqualTo(5));
            Assert.That(biyak.effects.OfType<DealDamageEffect>().Single().Target, Is.EqualTo(TargetMode.AllEnemies));
            Assert.That(Stacks(biyak), Is.EqualTo(1));
            Assert.That(biyak.upgraded, Is.Null, "tokens have no + variant");
            Assert.That(biyak.art, Is.Not.Null);
            Assert.That(biyak.art.name, Is.EqualTo("Shoichi_W"));
            Assert.That(db.FindCharacter("shoichi").mechanicCard, Is.SameAs(biyak));
        }

        [TestCase("shoichi_pyori", 1, TargetMode.Enemy, 5, 7, "Shoichi_Q")]
        [TestCase("shoichi_q2", 0, TargetMode.Enemy, 4, 6, "Shoichi_Q2")]
        [TestCase("shoichi_ultimate", 3, TargetMode.Enemy, 5, 7, "Shoichi_R")]
        public void Attacks_CostTargetDamageArt(string id, int cost, TargetMode target, int damage, int plusDamage, string art)
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(id);
            Assert.That(card, Is.Not.Null, id);
            Assert.That(card.cost, Is.EqualTo(cost));
            Assert.That(card.target, Is.EqualTo(target));
            Assert.That(Damage(card), Is.EqualTo(damage));
            Assert.That(card.upgraded, Is.Not.Null);
            Assert.That(card.upgraded.cost, Is.EqualTo(cost));
            Assert.That(Damage(card.upgraded), Is.EqualTo(plusDamage));
            Assert.That(card.art.name, Is.EqualTo(art));
        }

        [Test]
        public void Pyori_StackAndSpawnsQ2_Q2_StackAndOneBiyak()
        {
            GameDatabase db = LoadSample();
            CardDef pyori = db.FindCard("shoichi_pyori");
            Assert.That(Stacks(pyori), Is.EqualTo(0), "표리 grants no passive stack");
            Assert.That(Stacks(pyori.upgraded), Is.EqualTo(0), "표리+ grants no passive stack");
            Assert.That(pyori.effects.OfType<SpawnShoichiCardEffect>().Single().CardId, Is.EqualTo("shoichi_q2"));
            Assert.That(pyori.upgraded.effects.OfType<SpawnShoichiCardEffect>().Single().CardId, Is.EqualTo("shoichi_q2_plus"));

            CardDef q2 = db.FindCard("shoichi_q2");
            Assert.That(db.T(q2.nameKey), Is.EqualTo("단검 분사"));
            Assert.That(q2.keywords, Is.EqualTo(CardKeywords.Token | CardKeywords.Exhaust));
            Assert.That(Stacks(q2), Is.EqualTo(1));
            Assert.That(Stacks(q2.upgraded), Is.EqualTo(1));
            Assert.That(Drops(q2), Is.EqualTo(1));
            Assert.That(Drops(q2.upgraded), Is.EqualTo(1));
        }

        [Test]
        public void Negotiation_SkillSelfBlockAndOneBiyak()
        {
            GameDatabase db = LoadSample();
            CardDef e = db.FindCard("shoichi_negotiation");
            Assert.That(db.T(e.nameKey), Is.EqualTo("협상"));
            Assert.That(e.type, Is.EqualTo(CardType.Skill));
            Assert.That(e.target, Is.EqualTo(TargetMode.Self));
            Assert.That(e.cost, Is.EqualTo(1));
            Assert.That(e.effects.OfType<GainBlockEffect>().Single().Amount, Is.EqualTo(3));
            Assert.That(e.upgraded.effects.OfType<GainBlockEffect>().Single().Amount, Is.EqualTo(5));
            Assert.That(Drops(e), Is.EqualTo(1));
            Assert.That(Drops(e.upgraded), Is.EqualTo(1));
            Assert.That(e.art.name, Is.EqualTo("Shoichi_E"));
        }

        [Test]
        public void Ultimate_NoExhaust_FourBiyak()
        {
            GameDatabase db = LoadSample();
            CardDef r = db.FindCard("shoichi_ultimate");
            foreach (CardDef c in new[] { r, r.upgraded })
            {
                Assert.That(c.keywords, Is.EqualTo(CardKeywords.None), c.id);
                Assert.That(Drops(c), Is.EqualTo(4), c.id);
            }
        }

        [Test]
        public void WeaponSkills_AreSelfSkillsThatDrawAndStack()
        {
            GameDatabase db = LoadSample();
            CardDef d = db.FindCard("shoichi_weapon_d");
            Assert.That(d.effects.OfType<DrawCardsEffect>().Single().Count, Is.EqualTo(1));
            Assert.That(Stacks(d), Is.EqualTo(1));
            foreach (string id in new[] { "shoichi_weapon_d", "shoichi_weapon_d_iron", "shoichi_weapon_d_meteor", "shoichi_weapon_d_legend" })
            {
                CardDef card = db.FindCard(id);
                Assert.That(card.type, Is.EqualTo(CardType.Skill), id);
                Assert.That(card.target, Is.EqualTo(TargetMode.Self), id);
                Assert.That(card.weaponSkillSlot, Is.True, id);
                Assert.That(card.effects.OfType<DrawCardsEffect>().Sum(e => e.Count), Is.GreaterThanOrEqualTo(1), id);
                Assert.That(Stacks(card), Is.GreaterThanOrEqualTo(1), id);
                Assert.That(Drops(card), Is.EqualTo(0), id);
            }
        }

        [Test]
        public void StarterDeck_HasQ_E_R_Mai_AndNoTokens()
        {
            GameDatabase db = LoadSample();
            var deck = db.FindCharacter("shoichi").starterDeck.Select(c => c.id).OrderBy(id => id).ToList();
            var expected = Enumerable.Repeat("strike", 4).Concat(Enumerable.Repeat("defend", 4))
                .Concat(new[] { "shoichi_pyori", "shoichi_negotiation", "shoichi_ultimate" })
                .OrderBy(id => id).ToList();
            Assert.That(deck, Is.EqualTo(expected));
            foreach (string token in new[] { "shoichi_biyak", "shoichi_q2", "shoichi_q2_plus" })
                Assert.That(db.FindCard(token).keywords.HasFlag(CardKeywords.Token), Is.True, token + " never in rewards/shop");
        }

        // ── Combat ──

        [Test]
        public void Combat_Q1_SpawnsQ2_SpawnsBiyak_AllGrantStacks()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers, "bear", "wolf");
            EnemyCombatant bear = c.Enemies[0], wolf = c.Enemies[1];

            int hp = bear.Hp;
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("shoichi_pyori")), bear, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(hp - bear.Hp, Is.EqualTo(5));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(0), "표리 grants no stack");
            CardInstance q2 = c.Hand.Single(card => card.Def.Id == "shoichi_q2");
            Assert.That(BiyakInHand(c, daggers), Is.EqualTo(0));

            hp = bear.Hp;
            Assert.That(c.TryPlay(q2, bear, out fail), Is.True, fail.ToString());
            Assert.That(hp - bear.Hp, Is.EqualTo(4));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(1), "단검 분사 +1");
            Assert.That(c.ExhaustPile.Contains(q2), Is.True, "단검 분사 exhausts");
            CardInstance biyak = c.Hand.Single(daggers.IsDagger);
            Assert.That(biyak.Timer.ExpiresAt - biyak.Timer.StartedAt, Is.EqualTo(3.0).Within(1e-9));

            int[] before = c.Enemies.Select(e => e.Hp).ToArray();
            Assert.That(c.TryPlay(biyak, null, out fail), Is.True, fail.ToString());
            Assert.That(before[0] - bear.Hp, Is.EqualTo(5));
            Assert.That(before[1] - wolf.Hp, Is.EqualTo(5));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(2), "비약 +1");
            Assert.That(daggers.Snapshot().Gauge, Is.EqualTo(2));
        }

        [Test]
        public void Combat_PyoriPlus_SpawnsQ2Plus()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("shoichi_pyori_plus")), c.Enemies[0], out PlayFail fail), Is.True, fail.ToString());
            Assert.That(daggers.PassiveStacks, Is.EqualTo(0), "표리+ grants no stack");
            CardInstance q2 = c.Hand.Single(card => card.Def.Id == "shoichi_q2_plus");
            Assert.That(c.TryPlay(q2, c.Enemies[0], out fail), Is.True, fail.ToString());
            Assert.That(daggers.PassiveStacks, Is.EqualTo(1), "단검 분사+ +1");
        }

        [Test]
        public void Combat_Negotiation_BlocksAndDropsBiyak()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            int block = c.Player.Block;
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("shoichi_negotiation")), null, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(c.Player.Block - block, Is.EqualTo(3));
            Assert.That(BiyakInHand(c, daggers), Is.EqualTo(1));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(0));
        }

        [Test]
        public void Combat_Ultimate_FiveSingleDamage_FourBiyak_NotExhausted()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers, "bear", "wolf");
            EnemyCombatant bear = c.Enemies[0], wolf = c.Enemies[1];
            int bearHp = bear.Hp, wolfHp = wolf.Hp;

            CardInstance r = c.AddToHand(db.FindCard("shoichi_ultimate"));
            Assert.That(c.TryPlay(r, bear, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(bearHp - bear.Hp, Is.EqualTo(5));
            Assert.That(wolf.Hp, Is.EqualTo(wolfHp), "single target");
            Assert.That(BiyakInHand(c, daggers), Is.EqualTo(4));
            Assert.That(c.ExhaustPile.Contains(r), Is.False, "무자비 does not exhaust");
        }

        [Test]
        public void Combat_WeaponD_DrawsOneAndGrantsStack()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            int draw = c.DrawPile.Count;
            Assert.That(draw, Is.GreaterThan(0));
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("shoichi_weapon_d")), null, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(c.DrawPile.Count, Is.EqualTo(draw - 1));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(1));
        }

        [Test]
        public void Combat_FiveStacks_ResetAndGrantFreeBiyak()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            Assert.That(daggers.Snapshot().GaugeMax, Is.EqualTo(DaggerMechanic.MaxPassiveStacks));
            Assert.That(DaggerMechanic.MaxPassiveStacks, Is.EqualTo(5));

            for (int i = 1; i <= 4; i++)
            {
                CardInstance b = daggers.DropDagger(c, 1).Single();
                Assert.That(c.TryPlay(b, null, out PlayFail f), Is.True, f.ToString());
                Assert.That(daggers.PassiveStacks, Is.EqualTo(i));
                Assert.That(BiyakInHand(c, daggers), Is.EqualTo(0));
            }

            CardInstance fifth = daggers.DropDagger(c, 1).Single();
            Assert.That(c.TryPlay(fifth, null, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(daggers.PassiveStacks, Is.EqualTo(0), "5 stacks spent");
            Assert.That(daggers.Snapshot().Gauge, Is.EqualTo(0));
            Assert.That(daggers.FreeBiyakThisCombat, Is.EqualTo(1));
            CardInstance free = c.Hand.Single(daggers.IsDagger);
            Assert.That(free.Timer, Is.Not.Null, "free 비약 has the 3s timer");
            Assert.That(free.Timer.ExpiresAt - free.Timer.StartedAt, Is.EqualTo(3.0).Within(1e-9));
        }

        [Test]
        public void Combat_StackOverflowCarriesRemainder()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            Assert.That(daggers.AddPassiveStacks(c, 4), Is.EqualTo(0));
            Assert.That(daggers.AddPassiveStacks(c, 3), Is.EqualTo(1));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(2));
            Assert.That(BiyakInHand(c, daggers), Is.EqualTo(1));
        }

        [TestCase(0.0, 5)]
        [TestCase(1.5, 2)]   // 5 x 0.5 = 2.5 floored
        [TestCase(2.999, 0)] // decays to 0
        public void Combat_BiyakDamageDecaysLinearlyToZero(double elapsed, int expected)
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            EnemyCombatant bear = c.Enemies[0];
            CardInstance biyak = daggers.DropDagger(c, 1).Single();
            c.Tick(elapsed);
            int hp = bear.Hp;
            Assert.That(c.TryPlay(biyak, null, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(hp - bear.Hp, Is.EqualTo(expected));
            Assert.That(c.ExhaustPile.Contains(biyak), Is.True);
        }

        [Test]
        public void Combat_BiyakExpiresAtThreeSecondsToExhaust()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartShoichi(db, out DaggerMechanic daggers);
            CardInstance biyak = daggers.DropDagger(c, 1).Single();
            c.Tick(3.0);
            c.Tick(1e-9);
            Assert.That(c.Hand.Contains(biyak), Is.False);
            Assert.That(c.ExhaustPile.Contains(biyak), Is.True);
            Assert.That(daggers.PassiveStacks, Is.EqualTo(0), "expired 비약 grants no stack");
        }
    }
}
