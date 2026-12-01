using System.Collections.Generic;
using System.Linq;
using EternalSpire.Data;
using EternalSpire.Map;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 10: 박쥐 / 멧돼지 normal packs and the 루미 shopkeeper sprite.</summary>
    public sealed class Phase10EnemiesLumiTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";
        private static readonly RoomKind[] Fights = { RoomKind.Combat, RoomKind.Elite, RoomKind.Boss };

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static IEnumerable<Encounter> AllEncounters()
        {
            for (int chapter = 1; chapter <= 3; chapter++)
                foreach (RoomKind kind in Fights)
                    foreach (Encounter e in EncounterCatalog.Pool(kind, chapter))
                        yield return e;
        }

        private static IEnumerable<Encounter> Containing(string id) =>
            AllEncounters().Where(e => e.EnemyIds.Contains(id));

        [Test]
        public void Bat_SpawnsOneOrTwo_InNormalFights()
        {
            for (int chapter = 1; chapter <= 3; chapter++)
            {
                string[] normal = EncounterCatalog.Pool(RoomKind.Combat, chapter).Select(e => e.Id).ToArray();
                CollectionAssert.Contains(normal, "bat_x1");
                CollectionAssert.Contains(normal, "bat_x2");
            }
            foreach (Encounter e in Containing(EncounterCatalog.Bat))
                Assert.That(e.EnemyIds.Count(id => id == EncounterCatalog.Bat), Is.InRange(1, 2), e.ToString());
        }

        [Test]
        public void Boar_SpawnsOneOrTwo_FromChapter1()
        {
            for (int chapter = 1; chapter <= 3; chapter++)
            {
                string[] normal = EncounterCatalog.Pool(RoomKind.Combat, chapter).Select(e => e.Id).ToArray();
                CollectionAssert.Contains(normal, "boar_x1");
                CollectionAssert.Contains(normal, "boar_x2");
            }
            foreach (Encounter e in Containing(EncounterCatalog.Boar))
                Assert.That(e.EnemyIds.Count(id => id == EncounterCatalog.Boar), Is.InRange(1, 2), e.ToString());
        }

        [Test]
        public void OnlyFourPack_IsEliteChickenX4()
        {
            foreach (Encounter e in AllEncounters())
            {
                Assert.LessOrEqual(e.Count, 4, e.ToString());
                if (e.Count == 4)
                    Assert.IsTrue(e.EnemyIds.All(id => id == EncounterCatalog.EliteChicken), e.ToString());
            }
            for (int chapter = 1; chapter <= 3; chapter++)
                Assert.IsTrue(EncounterCatalog.Pool(RoomKind.Combat, chapter).All(e => e.Count <= 3));
        }

        [Test]
        public void Bears_StayChapter2Plus()
        {
            var bears = new[] { EncounterCatalog.Bear, EncounterCatalog.MutantBear };
            // Boss rooms are exempt: Phase 15 makes 변이 곰 the chapter 1 ER boss.
            foreach (RoomKind kind in new[] { RoomKind.Combat, RoomKind.Elite })
                Assert.IsFalse(EncounterCatalog.Pool(kind, 1).Any(e => e.EnemyIds.Intersect(bears).Any()), kind.ToString());
            Assert.IsTrue(EncounterCatalog.Pool(RoomKind.Combat, EncounterCatalog.BearMinChapter)
                .Any(e => e.EnemyIds.Contains(EncounterCatalog.Bear)));
        }

        [Test]
        public void BatAndBoar_InDatabase_WithBalance()
        {
            GameDatabase db = LoadSample();
            EnemyDef chicken = db.FindEnemy(EncounterCatalog.Chicken);
            EnemyDef dog = db.FindEnemy(EncounterCatalog.WildDog);
            EnemyDef bat = db.FindEnemy(EncounterCatalog.Bat);
            EnemyDef boar = db.FindEnemy(EncounterCatalog.Boar);
            Assert.IsNotNull(bat);
            Assert.IsNotNull(boar);
            Assert.That(bat.maxHp, Is.GreaterThan(chicken.maxHp).And.LessThan(dog.maxHp + 4));
            Assert.AreEqual("박쥐", db.T(bat.nameKey));
            Assert.AreEqual("멧돼지", db.T(boar.nameKey));
            int MaxHit(EnemyDef e) => e.intentPattern.Max(i => i.damage * System.Math.Max(1, i.hits));
            Assert.That(MaxHit(boar), Is.GreaterThan(MaxHit(dog)), "멧돼지 should hit harder than 들개");
        }

        [Test]
        public void ShopkeeperLumi_IsWired()
        {
            GameDatabase db = LoadSample();
            Assert.IsNotNull(db.shopkeeperLumi);
            Assert.That(AssetDatabase.GetAssetPath(db.shopkeeperLumi), Does.EndWith("Art/Shop/Lumi.jpg"));
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/EternalSpire/Art/Shop/Lumi.jpg");
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.IsFalse(importer.mipmapEnabled);
        }
    }
}
