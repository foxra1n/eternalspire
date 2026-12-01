using System.IO;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Map;
using EternalSpire.Rng;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Tests
{
    /// <summary>Phase 9: run auto-save (JsonUtility round-trip, RunSaveStore).</summary>
    public sealed class Phase9SaveTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        /// <summary>Li run in chapter 2, one room cleared and entered, with an upgraded card, gear, loot and rolled RNG.</summary>
        private static RunState BuildProgressedRun(GameDatabase db)
        {
            CharacterDef li = db.roster.First(c => c.hero == CharacterTag.Li);
            RunState run = li.CreateRun(4242, db);
            run.BeginChapter(2);
            ChapterProgress map = run.MapProgress;
            Assert.IsTrue(map.TryCompleteRoom());
            Assert.IsTrue(map.TryEnter(map.AvailableExits[0]));
            Assert.IsTrue(map.TryCompleteRoom());

            CardInstance upgradable = run.Deck.First(c => db.FindCard(c.Def.Id)?.upgraded != null);
            upgradable.Def = db.FindCard(upgradable.Def.Id).upgraded;
            upgradable.Upgraded = true;
            run.AddCard(db.FindCard("common_kihap"));

            EquipmentDef epicBody = db.equipment.First(e => e.slot == EquipSlot.Body && e.grade == EquipmentGrade.Epic);
            Assert.AreEqual(EquipFail.None, run.TryEquip(epicBody, out _));

            run.Materials.Add(db.materials[0].id, 2);
            run.Materials.Add(db.materials[1].id);
            run.Consumables.TryAdd(db.FindConsumable("potion_berserker"));
            run.Consumables.TryAdd(db.FindConsumable("potion_steel"));
            run.Consumables.TryAdd(db.FindConsumable("food_baked_potato"));
            run.Wallet.Add(57);
            run.SetHp(run.MaxHp - 13);
            run.Phase = RunPhase.Map;

            for (int i = 0; i < 7; i++)
                foreach (RngStream s in System.Enum.GetValues(typeof(RngStream)))
                    run.Rng.Get(s).Next(1000);
            run.Rng.Loot.Next(5);
            return run;
        }

        private static void AssertSameRun(RunState expected, RunState actual)
        {
            Assert.AreEqual(expected.Seed, actual.Seed);
            Assert.AreEqual(expected.CharacterId, actual.CharacterId);
            Assert.AreEqual(expected.Hero, actual.Hero);
            Assert.AreEqual(expected.Chapter, actual.Chapter);
            Assert.AreEqual(expected.MaxHp, actual.MaxHp, "max HP (gear included)");
            Assert.AreEqual(expected.BaseMaxHp, actual.BaseMaxHp);
            Assert.AreEqual(expected.Hp, actual.Hp);
            Assert.AreEqual(expected.Wallet.Credits, actual.Wallet.Credits);
            Assert.AreEqual(expected.Phase, actual.Phase);

            CollectionAssert.AreEqual(expected.Deck.Select(c => (c.Uid, c.Def.Id, c.Upgraded)).ToList(),
                actual.Deck.Select(c => (c.Uid, c.Def.Id, c.Upgraded)).ToList(), "deck");
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(expected.Loadout.Get((EquipSlot)i)?.Id, actual.Loadout.Get((EquipSlot)i)?.Id, $"slot {(EquipSlot)i}");
            CollectionAssert.AreEquivalent(expected.Materials.Counts, actual.Materials.Counts, "materials");
            CollectionAssert.AreEqual(expected.Consumables.Potions.Select(p => p.Id), actual.Consumables.Potions.Select(p => p.Id));
            CollectionAssert.AreEqual(expected.Consumables.Food.Select(p => p.Id), actual.Consumables.Food.Select(p => p.Id));

            Assert.That(actual.MapProgress, Is.Not.Null);
            Assert.AreEqual(expected.MapProgress.Route.Chapter, actual.MapProgress.Route.Chapter);
            Assert.AreEqual(expected.MapProgress.Route.Seed, actual.MapProgress.Route.Seed);
            Assert.AreEqual(expected.MapProgress.Current.Id, actual.MapProgress.Current.Id);
            CollectionAssert.AreEqual(expected.MapProgress.Visited, actual.MapProgress.Visited);
            Assert.AreEqual(expected.MapProgress.RoomComplete, actual.MapProgress.RoomComplete);
            CollectionAssert.AreEqual(expected.MapProgress.AvailableExits, actual.MapProgress.AvailableExits);
            CollectionAssert.AreEqual(expected.MapProgress.Route.Nodes.Select(n => (n.Id, n.Kind)),
                actual.MapProgress.Route.Nodes.Select(n => (n.Id, n.Kind)), "route regenerates identically");

            CollectionAssert.AreEqual(expected.Rng.CaptureState(), actual.Rng.CaptureState(), "RNG stream states");
        }

        [Test]
        public void RunSaveData_JsonRoundTrip_RestoresExactRun()
        {
            GameDatabase db = LoadSample();
            RunState run = BuildProgressedRun(db);

            string json = JsonUtility.ToJson(run.ToSaveData());
            var data = JsonUtility.FromJson<RunSaveData>(json);
            RunState loaded = RunState.FromSaveData(data, new GameDatabaseSaveResolver(db));

            AssertSameRun(run, loaded);
            Assert.IsTrue(loaded.Deck.Any(c => c.Upgraded), "upgraded card kept");
            Assert.AreEqual(5, loaded.Loadout.Equipped.Count(), "all 5 slots equipped");
            Assert.AreEqual(2, loaded.Consumables.Potions.Count);
            Assert.AreEqual(1, loaded.Consumables.Food.Count);
        }

        [Test]
        public void FromSaveData_ContinuesRngAndCardUidsExactly()
        {
            GameDatabase db = LoadSample();
            RunState run = BuildProgressedRun(db);
            RunState loaded = RunState.FromSaveData(JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(run.ToSaveData())),
                new GameDatabaseSaveResolver(db));

            foreach (RngStream s in System.Enum.GetValues(typeof(RngStream)))
                Assert.AreEqual(run.Rng.Get(s).Next(1_000_000), loaded.Rng.Get(s).Next(1_000_000), $"{s} continues");
            CardDef strike = db.FindCard("strike");
            Assert.AreEqual(run.AddCard(strike).Uid, loaded.AddCard(strike).Uid, "next card uid continues");
        }

        [Test]
        public void SaveData_UsesListsAndFixedSlots()
        {
            GameDatabase db = LoadSample();
            RunSaveData data = BuildProgressedRun(db).ToSaveData();

            Assert.AreEqual(5, data.equipmentIds.Length);
            Assert.IsTrue(data.equipmentIds.All(id => !string.IsNullOrEmpty(id)));
            Assert.AreEqual(2, data.materials.Count);
            Assert.AreEqual(2, data.materials.Single(m => m.id == db.materials[0].id).count);
            Assert.IsTrue(data.hasMap);
            Assert.AreEqual(2, data.map.chapter);
            Assert.IsTrue(data.map.roomComplete);
            Assert.GreaterOrEqual(data.map.visitedNodeIds.Count, 2);
            Assert.IsTrue(data.deck.Any(c => c.upgraded));
        }

        [Test]
        public void FreshRun_WithoutChapter_RoundTrips()
        {
            GameDatabase db = LoadSample();
            RunState run = db.roster.First(c => c.hero == CharacterTag.Eva).CreateRun(7, db);
            RunState loaded = RunState.FromSaveData(JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(run.ToSaveData())),
                new GameDatabaseSaveResolver(db));

            Assert.IsNull(loaded.MapProgress);
            Assert.AreEqual(run.Hp, loaded.Hp);
            Assert.AreEqual(run.MaxHp, loaded.MaxHp);
            Assert.AreEqual(run.Deck.Count, loaded.Deck.Count);
            CollectionAssert.AreEqual(run.Rng.CaptureState(), loaded.Rng.CaptureState());
        }

        [Test]
        public void InCombatPhase_SavesAsPrep()
        {
            GameDatabase db = LoadSample();
            RunState run = BuildProgressedRun(db);
            run.Phase = RunPhase.InCombat;
            Assert.AreEqual((int)RunPhase.Prep, run.ToSaveData().phase);
        }

        [Test]
        public void RunSaveStore_SaveLoadDelete_WithTempPath()
        {
            GameDatabase db = LoadSample();
            string dir = Path.Combine(Path.GetTempPath(), "EternalSpireSaveTest_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "autosave.json");
            try
            {
                var store = new RunSaveStore(path);
                Assert.AreEqual(path, store.SavePath);
                Assert.IsFalse(store.HasSave());
                Assert.IsFalse(store.TryLoad(db, out RunState none));
                Assert.IsNull(none);

                RunState run = BuildProgressedRun(db);
                store.Save(run);
                Assert.IsTrue(store.HasSave());
                Assert.IsTrue(File.Exists(path));

                Assert.IsTrue(store.TryLoad(db, out RunState loaded));
                AssertSameRun(run, loaded);

                store.Delete();
                Assert.IsFalse(store.HasSave());
                Assert.IsFalse(store.TryLoad(db, out _));
            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
        }

        [Test]
        public void RunSaveStore_CorruptFile_ReturnsFalse()
        {
            GameDatabase db = LoadSample();
            string path = Path.Combine(Path.GetTempPath(), "EternalSpireSaveTest_" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, "{ not json");
                var store = new RunSaveStore(path);
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                Assert.IsFalse(store.TryLoad(db, out RunState run));
                Assert.IsNull(run);
            }
            finally
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        [Test]
        public void RunSaveStore_DefaultPath_IsPersistentData()
        {
            var store = new RunSaveStore();
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, "eternal_spire_autosave.json"), store.SavePath);
        }
    }
}
