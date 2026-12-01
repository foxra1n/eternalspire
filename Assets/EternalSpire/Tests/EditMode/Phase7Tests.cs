using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Map;
using EternalSpire.Rng;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 7: chapter encounter rules, the enemy roster, draw cards, single food (영원한 스튜).</summary>
    public sealed class Phase7Tests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";
        private static readonly string[] Bears = { EncounterCatalog.Bear, EncounterCatalog.MutantBear };

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static IEnumerable<Encounter> Rolls(RoomKind kind, int chapter, int seed = 1, int count = 500)
        {
            var rng = new SeededRandom((ulong)seed);
            for (int i = 0; i < count; i++)
                yield return EncounterCatalog.Pick(kind, chapter, rng);
        }

        // ── EncounterCatalog ──

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void NormalCombat_NeverMoreThanThree(int chapter)
        {
            foreach (Encounter e in EncounterCatalog.Pool(RoomKind.Combat, chapter))
                Assert.LessOrEqual(e.Count, 3, e.ToString());
            Assert.IsTrue(Rolls(RoomKind.Combat, chapter).All(e => e.Count >= 1 && e.Count <= 3)); // 박쥐 / 멧돼지 may come alone
        }

        [Test]
        public void FourEnemies_OnlyEliteMutantChickenPack()
        {
            foreach (RoomKind kind in new[] { RoomKind.Combat, RoomKind.Elite, RoomKind.Boss })
                for (int chapter = 1; chapter <= 3; chapter++)
                    foreach (Encounter e in EncounterCatalog.Pool(kind, chapter).Where(e => e.Count >= 4))
                    {
                        Assert.AreEqual(RoomKind.Elite, kind, e.ToString());
                        Assert.AreEqual(4, e.Count, e.ToString());
                        Assert.IsTrue(e.EnemyIds.All(id => id == EncounterCatalog.EliteChicken), e.ToString());
                    }
            Assert.IsTrue(EncounterCatalog.Pool(RoomKind.Elite, 1)
                .Any(e => e.Count == 4 && e.EnemyIds.All(id => id == EncounterCatalog.EliteChicken)));
        }

        [Test]
        public void Chapter1_NormalAndElite_NeverSpawnBears()
        {
            foreach (RoomKind kind in new[] { RoomKind.Combat, RoomKind.Elite })
            {
                foreach (Encounter e in EncounterCatalog.Pool(kind, 1))
                    Assert.IsFalse(e.EnemyIds.Intersect(Bears).Any(), e.ToString());
                foreach (int seed in new[] { 1, 7, 42, 1234 })
                    Assert.IsFalse(Rolls(kind, 1, seed).Any(e => e.EnemyIds.Intersect(Bears).Any()));
            }
            // Phase 15: the chapter 1 boss room is the ER boss 변이 곰 (boss rooms are exempt).
            CollectionAssert.AreEqual(new[] { EncounterCatalog.MutantBear },
                EncounterCatalog.Pool(RoomKind.Boss, 1).Single().EnemyIds);
        }

        [TestCase(2)]
        [TestCase(3)]
        public void Chapter2Plus_BearsCanSpawn(int chapter)
        {
            List<Encounter> normal = Rolls(RoomKind.Combat, chapter).ToList();
            Assert.IsTrue(normal.Any(e => e.EnemyIds.All(id => id == EncounterCatalog.Bear) && e.Count == 2));
            Assert.IsTrue(normal.Any(e => e.EnemyIds.All(id => id == EncounterCatalog.MutantBear) && e.Count == 2));
            Assert.IsTrue(Rolls(RoomKind.Elite, chapter).Any(e => e.EnemyIds.Contains(EncounterCatalog.MutantBear)));
            Assert.IsFalse(EncounterCatalog.Pool(RoomKind.Boss, chapter).Single().EnemyIds
                .Contains(EncounterCatalog.MutantBear), "Phase 15: chapter 2+ bosses are 알파 / 오메가 / 위클라인");
            // Chapter 2+ keeps every chapter 1 group too.
            foreach (Encounter e in EncounterCatalog.Pool(RoomKind.Combat, 1))
                Assert.IsTrue(EncounterCatalog.Pool(RoomKind.Combat, chapter).Any(x => x.Id == e.Id), e.Id);
        }

        [Test]
        public void Chapter1_NormalPool_HasExpectedPacks()
        {
            string[] ids = EncounterCatalog.Pool(RoomKind.Combat, 1).Select(e => e.Id).ToArray();
            CollectionAssert.AreEquivalent(new[]
            {
                "chicken_x3", "wild_dog_x3", "mutant_dog_x3",
                "chicken_x2", "wolf_x2", "wild_dog_x2", "mutant_dog_x2",
                "bat_x1", "bat_x2", "boar_x1", "boar_x2"
            }, ids);
            CollectionAssert.AreEquivalent(new[] { "elite_chicken_x4", "mutant_dog_x3", "wolf_x2" },
                EncounterCatalog.Pool(RoomKind.Elite, 1).Select(e => e.Id));
        }

        [Test]
        public void Pick_IsDeterministicForSeed()
        {
            string[] a = Rolls(RoomKind.Combat, 2, 99, 50).Select(e => e.Id).ToArray();
            string[] b = Rolls(RoomKind.Combat, 2, 99, 50).Select(e => e.Id).ToArray();
            CollectionAssert.AreEqual(a, b);
            Assert.IsNull(EncounterCatalog.Pick(RoomKind.Rest, 1, new SeededRandom(1)));
        }

        // ── Content ──

        [Test]
        public void EveryEncounterEnemy_ExistsInDatabase()
        {
            GameDatabase db = LoadSample();
            foreach (string id in EncounterCatalog.AllEnemyIds())
                Assert.IsNotNull(db.FindEnemy(id), id);
            Assert.IsTrue(db.FindEnemy(EncounterCatalog.MutantBear).cancelImmune);
        }

        [Test]
        public void Food_IsOnlyPerpetualStew()
        {
            GameDatabase db = LoadSample();
            ConsumableDef[] food = db.consumables.Where(c => c.kind == ConsumableKind.Food).ToArray();
            Assert.AreEqual(1, food.Length);
            Assert.AreEqual("food_baked_potato", food[0].id);
            Assert.AreEqual("만년 수프", db.T(food[0].nameKey));
            Assert.IsNotNull(food[0].icon);
            Assert.AreEqual("035. Perpetual Stew", food[0].icon.name);
        }

        [TestCase("common_tactical_draw", "전술 재정비", 1, 3, 4)]
        [TestCase("common_quick_search", "빠른 탐색", 0, 2, 3)]
        public void DrawCard_ContentAndUpgrade(string id, string name, int cost, int draw, int plusDraw)
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(id);
            Assert.IsNotNull(card, id);
            Assert.AreEqual(name, db.T(card.nameKey));
            Assert.AreEqual(CardRarity.Common, card.rarity);
            Assert.AreEqual(CardType.Skill, card.type);
            Assert.AreEqual(cost, card.cost);
            Assert.AreEqual(draw, card.effects.OfType<DrawCardsEffect>().Single().Count);
            Assert.IsNotNull(card.upgraded);
            Assert.AreEqual(name + "+", db.T(card.upgraded.nameKey));
            Assert.AreEqual(plusDraw, card.upgraded.effects.OfType<DrawCardsEffect>().Single().Count);
            Assert.IsTrue(db.cards.Contains(card.upgraded));
        }

        private static CombatContext StartCombat(GameDatabase db)
        {
            CharacterDef hero = db.FindCharacter("li_dailin");
            RunState run = hero.CreateRun(7);
            run.BeginChapter(1);
            CombatContext combat = run.BeginCombat(new[] { db.FindEnemy("chicken").CreateCombatant() },
                hero.CreateMechanic(db));
            combat.Start();
            combat.Energy = 10;
            return combat;
        }

        [TestCase("common_tactical_draw", 3, false)]
        [TestCase("common_tactical_draw_plus", 4, false)]
        [TestCase("common_quick_search", 2, true)]
        [TestCase("common_quick_search_plus", 3, true)]
        public void DrawCard_DrawsIntoHand(string id, int draws, bool exhausts)
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartCombat(db);
            CardInstance card = c.AddToHand(db.FindCard(id));
            int handBefore = c.Hand.Count, pileBefore = c.DrawPile.Count;
            Assume.That(pileBefore, Is.GreaterThanOrEqualTo(draws));

            Assert.IsTrue(c.TryPlay(card, null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(handBefore - 1 + draws, c.Hand.Count);
            Assert.AreEqual(pileBefore - draws, c.DrawPile.Count);
            Assert.AreEqual(exhausts, c.ExhaustPile.Contains(card));
        }

        [Test]
        public void GuardDraw_WasRemoved()
        {
            GameDatabase db = LoadSample();
            Assert.IsNull(db.FindCard("common_guard_draw"), "Phase 35 removed 침착한 대응");
            Assert.IsNull(db.FindCard("common_guard_draw_plus"));
        }
    }
}
