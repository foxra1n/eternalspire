using System.Collections.Generic;
using EternalSpire.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Tests
{
    /// <summary>Phase 11: campfire room illustration and enemy sprites (mutants reuse base art with a tint).</summary>
    public sealed class Phase11ArtTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        [Test]
        public void CampfireIllustration_IsWired()
        {
            Assert.That(LoadSample().campfireIllustration, Is.Not.Null);
        }

        [Test]
        public void EveryEnemy_HasSprite()
        {
            GameDatabase db = LoadSample();
            Assert.That(db.enemies, Is.Not.Empty);
            foreach (EnemyDef enemy in db.enemies)
            {
                Assert.That(enemy, Is.Not.Null);
                Assert.That(enemy.sprite, Is.Not.Null, enemy.id);
            }
        }

        [TestCase("elite_chicken", "chicken")]
        [TestCase("mutant_dog", "wild_dog")]
        [TestCase("mutant_bear", "bear")]
        public void Mutant_ReusesBaseSprite_WithDistinctTint(string mutantId, string baseId)
        {
            GameDatabase db = LoadSample();
            EnemyDef mutant = db.FindEnemy(mutantId), baseEnemy = db.FindEnemy(baseId);
            Assert.That(mutant.sprite, Is.SameAs(baseEnemy.sprite));
            Assert.That(baseEnemy.tint, Is.EqualTo(Color.white));
            Assert.That(mutant.tint, Is.Not.EqualTo(Color.white));
        }

        [Test]
        public void NormalEnemies_UseUntintedSprites()
        {
            GameDatabase db = LoadSample();
            foreach (string id in new[] { "chicken", "bat", "boar", "wild_dog", "wolf", "bear" })
                Assert.That(db.FindEnemy(id).tint, Is.EqualTo(Color.white), id);
        }
    }
}
