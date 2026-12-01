using System.Collections.Generic;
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
    /// <summary>Phase 3: this-turn Strength, energy gain, AoE daggers, upgrades and evolution content.</summary>
    public sealed class Phase3Tests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static FakeCard Skill(string id, int cost, params IEffect[] effects)
        {
            var card = new FakeCard(id) { Cost = cost, Target = TargetMode.Self };
            foreach (IEffect e in effects)
                card.With(e);
            return card;
        }

        // ───────── StrengthThisTurn ─────────

        [Test]
        public void StrengthThisTurn_AddsDamageAndExpiresAtTurnEnd()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Defend(0));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            c.Energy = 10;

            Assert.IsTrue(c.TryPlay(c.AddToHand(Skill("kihap", 1, new GainStrengthThisTurnEffect(2))), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(2, c.Player.StacksOf(StatusIds.StrengthThisTurn));

            int hp = enemy.Hp;
            Assert.IsTrue(c.TryPlay(c.Hand.First(h => h.Def.Id == "strike"), enemy));
            Assert.AreEqual(6 + 2, hp - enemy.Hp);

            Assert.IsTrue(c.EndTurn());
            Assert.IsNull(c.Player.GetStatus(StatusIds.StrengthThisTurn));
            hp = enemy.Hp;
            Assert.IsTrue(c.TryPlay(c.Hand.First(h => h.Def.Id == "strike"), enemy));
            Assert.AreEqual(6, hp - enemy.Hp);
        }

        [Test]
        public void StrengthThisTurn_DoesNotMergeIntoPermanentStrength()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Defend(0));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Player.AddStatus(StatusIds.Strength, 1, StatusInstance.Permanent);
            c.Start();
            c.Energy = 10;

            Assert.IsTrue(c.TryPlay(c.AddToHand(Skill("prep", 1, new GainStrengthThisTurnEffect(3))), null));
            int hp = enemy.Hp;
            Assert.IsTrue(c.TryPlay(c.Hand.First(h => h.Def.Id == "strike"), enemy));
            Assert.AreEqual(6 + 1 + 3, hp - enemy.Hp);

            c.EndTurn();
            Assert.AreEqual(1, c.Player.StacksOf(StatusIds.Strength));
            Assert.AreEqual(0, c.Player.StacksOf(StatusIds.StrengthThisTurn));
        }

        // ───────── Energy ─────────

        [Test]
        public void GainEnergy_AddsEnergyThisTurn()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Defend(0));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();
            Assert.AreEqual(3, c.Energy);

            Assert.IsTrue(c.TryPlay(c.AddToHand(Skill("focus", 0, new GainEnergyEffect(1))), null));
            Assert.AreEqual(4, c.Energy);
            Assert.AreEqual(0, c.NextTurnEnergyBonus);
        }

        [Test]
        public void GainNextTurnEnergy_AppliesOnceAtNextTurnStart()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(200, Intent.Defend(0));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(), enemy);
            c.Start();

            Assert.IsTrue(c.TryPlay(c.AddToHand(Skill("reserve", 1, new GainNextTurnEnergyEffect(2))), null));
            Assert.AreEqual(2, c.Energy, "no energy this turn");
            Assert.AreEqual(2, c.NextTurnEnergyBonus);

            c.EndTurn();
            Assert.AreEqual(2, c.Turn);
            Assert.AreEqual(3 + 2, c.Energy);
            Assert.AreEqual(0, c.NextTurnEnergyBonus);

            c.EndTurn();
            Assert.AreEqual(3, c.Energy);
        }

        [Test]
        public void GainNextTurnEnergy_ClearedAtCombatEnd()
        {
            EnemyCombatant enemy = CombatFactory.Dummy(1, Intent.Defend(0));
            CombatContext c = CombatFactory.Build(CombatFactory.Starter(10, 0), enemy);
            c.Start();
            c.Energy = 10;

            Assert.IsTrue(c.TryPlay(c.AddToHand(Skill("reserve", 1, new GainNextTurnEnergyEffect(2))), null));
            Assert.AreEqual(2, c.NextTurnEnergyBonus);
            Assert.IsTrue(c.TryPlay(c.Hand.First(h => h.Def.Id == "strike"), enemy));
            Assert.AreEqual(CombatPhase.Victory, c.Phase);
            Assert.AreEqual(0, c.NextTurnEnergyBonus);
        }

        // ───────── Real content ─────────

        private static CombatContext StartCombat(GameDatabase db, string heroId, out CharacterMechanic mechanic,
            params string[] enemyIds)
        {
            CharacterDef hero = db.FindCharacter(heroId);
            RunState run = hero.CreateRun(11);
            run.BeginChapter(1);
            mechanic = hero.CreateMechanic(db);
            CombatContext combat = run.BeginCombat(enemyIds.Select(id => db.FindEnemy(id).CreateCombatant()).ToList(), mechanic);
            combat.Start();
            return combat;
        }

        [Test]
        public void ShoichiDagger_HitsAllEnemies()
        {
            GameDatabase db = LoadSample();
            CardDef daggerDef = db.FindCard(CharacterDef.ShoichiDaggerCardId);
            Assert.AreEqual(TargetMode.AllEnemies, daggerDef.target);
            Assert.AreEqual("shoichi_biyak", daggerDef.id);

            CombatContext c = StartCombat(db, "shoichi", out CharacterMechanic m, "bear", "wolf");
            var daggers = (DaggerMechanic)m;
            c.Energy = 10;
            daggers.DropDagger(c, 1);
            CardInstance dagger = c.Hand.Single(daggers.IsDagger);

            int[] before = c.Enemies.Select(e => e.Hp).ToArray();
            Assert.IsTrue(c.TryPlay(dagger, null, out PlayFail fail), fail.ToString());
            for (int i = 0; i < c.Enemies.Count; i++)
                Assert.AreEqual(5, before[i] - c.Enemies[i].Hp, c.Enemies[i].Id);
        }

        [TestCase("shoichi_deadly_prep", "치명적 준비", 3)]
        [TestCase("common_kihap", "기합", 2)]
        public void StrengthBuffCards_AreThisTurnOnly(string id, string name, int amount)
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(id);
            Assert.That(card, Is.Not.Null, id);
            Assert.AreEqual(name, db.T(card.nameKey));
            Assert.AreEqual(1, card.cost);
            Assert.AreEqual(amount, card.effects.OfType<GainStrengthThisTurnEffect>().Single().Amount);
            Assert.IsFalse(card.effects.OfType<ApplyStatusEffect>().Any(e => e.StatusId == StatusIds.Strength),
                "no permanent Strength stacking");
        }

        [Test]
        public void EnergyCards_Exist()
        {
            GameDatabase db = LoadSample();
            CardDef focus = db.FindCard("common_battle_focus");
            Assert.AreEqual("전투 집중", db.T(focus.nameKey));
            Assert.AreEqual(0, focus.cost);
            Assert.IsTrue(focus.keywords.HasFlag(CardKeywords.Exhaust));
            Assert.AreEqual(1, focus.effects.OfType<GainEnergyEffect>().Single().Amount);

            CardDef reserve = db.FindCard("common_reserve");
            Assert.AreEqual("여력 축적", db.T(reserve.nameKey));
            Assert.AreEqual(1, reserve.cost);
            Assert.AreEqual(2, reserve.effects.OfType<GainNextTurnEnergyEffect>().Single().Amount);
        }

        [Test]
        public void StarterAndKitCards_HaveUpgradedVariants()
        {
            GameDatabase db = LoadSample();
            IEnumerable<CardDef> starters = db.roster.SelectMany(h => h.starterDeck).Distinct();
            foreach (CardDef card in starters)
            {
                Assert.That(card.upgraded, Is.Not.Null, card.id);
                Assert.AreEqual(card.id + "_plus", card.upgraded.id);
                Assert.AreSame(card.upgraded, db.FindCard(card.upgraded.id));
                Assert.AreEqual(db.T(card.nameKey) + "+", db.T(card.upgraded.nameKey));
                Assert.AreEqual(card.keywords, card.upgraded.keywords);
                Assert.IsNull(card.upgraded.upgraded);
            }
        }

        [Test]
        public void Evolution_StartingWeaponsUpgradeToEpic()
        {
            GameDatabase db = LoadSample();
            Assert.That(db.evolutionTable, Is.Not.Null);
            EvolutionMaterialDef[] epicMaterials = { db.FindMaterial("mithril"), db.FindMaterial("meteorite") };

            foreach (CharacterDef hero in db.roster)
            {
                EquipmentDef weapon = hero.startingWeapon;
                foreach (EvolutionMaterialDef material in epicMaterials)
                {
                    IReadOnlyList<EquipmentDef> results = db.evolutionTable.Find(weapon, material);
                    Assert.That(results.Count, Is.GreaterThan(0), $"{weapon.id} + {material.id}");
                    foreach (EquipmentDef result in results)
                    {
                        Assert.That(result.grade, Is.GreaterThan(weapon.grade));
                        Assert.That(result.allowedFor, Does.Contain(hero.hero));
                        Assert.That(result.weaponSkillCard, Is.Not.Null);
                        Assert.IsTrue(result.weaponSkillCard.weaponSkillSlot);
                        Assert.AreSame(result, db.FindEquipment(result.id));
                        Assert.AreSame(result.weaponSkillCard, db.FindCard(result.weaponSkillCard.id));
                        Assert.IsTrue(db.text.Contains(result.nameKey), result.nameKey);
                    }
                }
            }
        }
    }
}
