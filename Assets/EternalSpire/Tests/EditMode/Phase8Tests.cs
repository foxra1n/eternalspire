using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Map;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 8: Li E 술 뿌리기, start-room blessings, gear changes in Prep / Rest / Shop.</summary>
    public sealed class Phase8Tests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static EnemyCombatant Passive(int hp = 100) => CombatFactory.Dummy(hp, Intent.Defend(0));

        // ══════════════════════ Li E: 술 뿌리기 ══════════════════════

        private static FakeCard BoozeSplash(int damage = 7) => new FakeCard("li_booze_splash")
        {
            Type = CardType.Attack, Cost = 1, Target = TargetMode.AllEnemies, Owner = CharacterTag.Li,
            Keywords = CardKeywords.Drunken
        }.With(new DealDamageEffect(damage, 1, TargetMode.AllEnemies))
            .With(new DrunkenStatusEffect(StatusIds.Weak, 1, 1, TargetMode.AllEnemies));

        private static CombatContext Setup(ICardData card, int startBac, out BacMechanic bac, out EnemyCombatant[] enemies)
        {
            bac = new BacMechanic();
            enemies = new[] { Passive(), Passive(), Passive() };
            CombatContext c = CombatFactory.Build(new[] { card }, bac, null, enemies);
            c.Start();
            bac.GainGauge(c, startBac);
            return c;
        }

        [Test]
        public void BoozeSplash_WithBac_HitsAllEnemiesAndAppliesWeak1()
        {
            CombatContext c = Setup(BoozeSplash(), 2, out BacMechanic bac, out EnemyCombatant[] enemies);
            Assert.IsTrue(c.TryPlay(c.Hand.Single(), null, out PlayFail fail), fail.ToString());

            Assert.AreEqual(1, bac.Bac, "spends 1 BAC");
            foreach (EnemyCombatant e in enemies)
            {
                Assert.AreEqual(100 - 2 * (7 + BacMechanic.DefaultDrunkenBonusDamage), e.Hp, "drunken: 2 hits of 7+3");
                StatusInstance weak = e.GetStatus(StatusIds.Weak);
                Assert.That(weak, Is.Not.Null, "Weak on every enemy");
                Assert.AreEqual(1, weak.Stacks);
                Assert.AreEqual(1, weak.Duration);
            }
        }

        [Test]
        public void BoozeSplash_WithoutBac_HitsAllEnemiesButNoWeak()
        {
            CombatContext c = Setup(BoozeSplash(), 0, out BacMechanic bac, out EnemyCombatant[] enemies);
            Assert.IsTrue(c.TryPlay(c.Hand.Single(), null, out PlayFail fail), fail.ToString());

            Assert.AreEqual(0, bac.Bac);
            foreach (EnemyCombatant e in enemies)
            {
                Assert.AreEqual(93, e.Hp, "one plain hit of 7");
                Assert.IsFalse(e.HasStatus(StatusIds.Weak));
            }
        }

        [Test]
        public void BoozeSplash_WeakWearsOffAfterEnemyTurn()
        {
            CombatContext c = Setup(BoozeSplash(), 1, out _, out EnemyCombatant[] enemies);
            Assert.IsTrue(c.TryPlay(c.Hand.Single(), null, out _));
            c.EndTurn();
            foreach (EnemyCombatant e in enemies)
                Assert.IsFalse(e.HasStatus(StatusIds.Weak), "1 turn only");
        }

        [Test]
        public void BoozeSplash_SampleCard_ReplacesKihapAsLiE()
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(CharacterDef.LiBoozeSplashId);
            Assert.That(card, Is.Not.Null);
            Assert.AreEqual("술 뿌리기", db.T(card.nameKey));
            Assert.AreEqual(TargetMode.AllEnemies, card.target);
            Assert.AreEqual(1, card.cost);
            Assert.AreEqual(CardType.Attack, card.type);
            Assert.IsTrue(card.keywords.HasFlag(CardKeywords.Drunken));
            DealDamageEffect damage = card.effects.OfType<DealDamageEffect>().Single();
            Assert.AreEqual(7, damage.Amount);
            Assert.AreEqual(TargetMode.AllEnemies, damage.Target);
            DrunkenStatusEffect weak = card.effects.OfType<DrunkenStatusEffect>().Single();
            Assert.AreEqual(StatusIds.Weak, weak.StatusId);
            Assert.AreEqual(1, weak.Stacks);
            Assert.AreEqual(1, weak.Duration);
            Assert.AreEqual(TargetMode.AllEnemies, weak.Target);
            Assert.AreEqual(10, card.upgraded.effects.OfType<DealDamageEffect>().Single().Amount);
            Assert.IsTrue(card.upgraded.effects.OfType<DrunkenStatusEffect>().Any());

            Assert.That(card.art, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(card.art), Does.EndWith("Characters/LiDailin/Li Dailin_E.png"));

            CharacterDef li = db.FindCharacter("li_dailin");
            Assert.That(li.starterDeck, Does.Contain(card));
            Assert.That(li.starterDeck.Select(c => c.id), Does.Not.Contain("common_kihap"));
            CardDef kihap = db.FindCard("common_kihap");
            Assert.That(kihap, Is.Not.Null, "기합 stays as a common Strength card");
            Assert.That(kihap.art, Is.Null, "the E art moved to 술 뿌리기");
        }

        [Test]
        public void BoozeSplash_SampleCard_PlaysThroughLiMechanic()
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(CharacterDef.LiBoozeSplashId);
            var bac = (BacMechanic)db.FindCharacter("li_dailin").CreateMechanic(db);
            EnemyCombatant[] enemies = { Passive(), Passive() };
            CombatContext c = CombatFactory.Build(new ICardData[] { card }, bac, null, enemies);
            c.Start();
            bac.GainGauge(c, 1);
            Assert.IsTrue(c.TryPlay(c.Hand.Single(), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(0, bac.Bac);
            Assert.IsTrue(enemies.All(e => e.HasStatus(StatusIds.Weak)));
        }

        // ══════════════════════ Start room blessings ══════════════════════

        private static RunState NewRun()
        {
            var run = new RunState(7, CharacterTag.Li, 80);
            run.Wallet.Add(100);
            return run;
        }

        [Test]
        public void StartBlessing_HasThreeChoicesForStartRoom()
        {
            Assert.IsTrue(StartBlessingCatalog.AppliesTo(RoomKind.Start));
            Assert.IsFalse(StartBlessingCatalog.AppliesTo(RoomKind.Combat));
            CollectionAssert.AreEqual(new[] { "체력 단련", "초기 보급", "전술 연마" },
                StartBlessingCatalog.Blessing.Choices.Select(c => c.Label).ToArray());
        }

        [Test]
        public void StartBlessing_Vitality_RaisesMaxAndCurrentHp()
        {
            RunState run = NewRun();
            run.SetHp(50);
            MysteryChoiceResult r = StartBlessingCatalog.Execute(run, StartBlessingCatalog.Vitality);
            Assert.AreEqual(86, run.MaxHp);
            Assert.AreEqual(56, run.Hp);
            Assert.AreEqual(6, r.MaxHpGained);
            Assert.AreEqual(RunPhase.Prep, run.Phase, "no combat forced");
        }

        [Test]
        public void StartBlessing_Supplies_Adds60Credits()
        {
            RunState run = NewRun();
            MysteryChoiceResult r = StartBlessingCatalog.Execute(run, StartBlessingCatalog.Supplies);
            Assert.AreEqual(160, run.Wallet.Credits);
            Assert.AreEqual(60, r.CreditsGained);
        }

        private static RunState UpgradeSetup(out MysteryEventPool pool, out FakeCard plus)
        {
            RunState run = NewRun();
            FakeCard strike = TestCards.Strike();
            FakeCard strikePlus = new FakeCard("strike_plus");
            run.AddCard(strike);
            run.AddCard(strike);
            run.AddCard(new FakeCard("no_plus"));
            pool = new MysteryEventPool(upgradeOf: d => d.Id == "strike" ? strikePlus : null);
            plus = strikePlus;
            return run;
        }

        [Test]
        public void StartBlessing_Training_UpgradesRandomUpgradableCard()
        {
            RunState run = UpgradeSetup(out MysteryEventPool pool, out FakeCard plus);
            MysteryChoiceResult r = StartBlessingCatalog.Execute(run, StartBlessingCatalog.Training, pool);
            Assert.That(r.CardUpgraded, Is.Not.Null);
            Assert.AreSame(plus, r.CardUpgraded.Def);
            Assert.AreEqual(1, run.Deck.Count(c => c.Upgraded));
        }

        [Test]
        public void StartBlessing_Training_UpgradesChosenCard()
        {
            RunState run = UpgradeSetup(out MysteryEventPool pool, out FakeCard plus);
            int uid = run.Deck[1].Uid;
            MysteryChoiceResult r = StartBlessingCatalog.Execute(run, StartBlessingCatalog.Training, pool, uid);
            Assert.AreEqual(uid, r.CardUpgraded.Uid);
            Assert.AreSame(plus, run.Deck[1].Def);
            Assert.IsFalse(run.Deck[0].Upgraded);
        }

        [Test]
        public void StartBlessing_Training_WithSampleContent()
        {
            GameDatabase db = LoadSample();
            RunState run = db.FindCharacter("li_dailin").CreateRun(3);
            var pool = new MysteryEventPool(upgradeOf: d => (d as CardDef)?.upgraded);
            MysteryChoiceResult r = StartBlessingCatalog.Execute(run, StartBlessingCatalog.Training, pool);
            Assert.That(r.CardUpgraded, Is.Not.Null);
            Assert.That(r.CardUpgraded.Def.Id, Does.EndWith("_plus"));
        }

        // ══════════════════════ Gear outside combat ══════════════════════

        private static RunState EvolveRun(RunPhase phase, out FakeEquipment from, out FakeEquipment to)
        {
            var run = new RunState(1, CharacterTag.Li, 80);
            from = new FakeEquipment("rare_staff", EquipSlot.Weapon);
            to = new FakeEquipment("epic_staff", EquipSlot.Weapon) { Grade = EquipmentGrade.Epic };
            Assert.AreEqual(EquipFail.None, run.TryEquip(from, out _));
            run.Materials.Add("mithril");
            run.Phase = phase;
            return run;
        }

        [TestCase(RunPhase.Prep)]
        [TestCase(RunPhase.Rest)]
        [TestCase(RunPhase.Shop)]
        [TestCase(RunPhase.Reward)]
        [TestCase(RunPhase.Map)]
        public void TryEvolve_SucceedsOutOfCombat(RunPhase phase)
        {
            RunState run = EvolveRun(phase, out FakeEquipment from, out FakeEquipment to);
            Assert.IsTrue(run.CanChangeGear);
            Assert.AreEqual(EvolveFail.None, run.TryEvolve(from, "mithril", 1, new[] { to }, out IEquipmentData result));
            Assert.AreSame(to, result);
            Assert.AreSame(to, run.Loadout.Weapon);
            Assert.AreEqual(0, run.Materials.Count("mithril"));
        }

        [Test]
        public void TryEvolve_FailsInCombat()
        {
            RunState run = EvolveRun(RunPhase.InCombat, out FakeEquipment from, out FakeEquipment to);
            Assert.IsFalse(run.CanChangeGear);
            Assert.AreEqual(EvolveFail.InCombat, run.TryEvolve(from, "mithril", 1, new[] { to }, out _));
            Assert.AreSame(from, run.Loadout.Weapon);
            Assert.AreEqual(1, run.Materials.Count("mithril"));
        }

        [Test]
        public void TryEvolveAndEquip_FailWhenRunEnded()
        {
            RunState run = EvolveRun(RunPhase.Ended, out FakeEquipment from, out FakeEquipment to);
            Assert.IsFalse(run.CanChangeGear);
            Assert.AreEqual(EvolveFail.RunEnded, run.TryEvolve(from, "mithril", 1, new[] { to }, out _));
            Assert.AreEqual(EquipFail.RunEnded, run.TryEquip(to, out _));
            Assert.IsFalse(run.TryUnequip(EquipSlot.Weapon, out _));
            Assert.AreSame(from, run.Loadout.Weapon);
        }

        [TestCase(RunPhase.Prep)]
        [TestCase(RunPhase.Rest)]
        [TestCase(RunPhase.Shop)]
        public void SampleEvolution_WorksInPrepRestShop(RunPhase phase)
        {
            GameDatabase db = LoadSample();
            CharacterDef li = db.FindCharacter("li_dailin");
            RunState run = li.CreateRun(5);
            run.Phase = phase;
            EvolutionMaterialDef mithril = db.materials.Find(m => m.id == "mithril");
            run.Materials.Add(mithril.id);
            Assert.AreEqual(EvolveFail.None,
                db.evolutionTable.TryEvolve(run, li.startingWeapon, mithril, out EquipmentDef result));
            Assert.AreEqual(EquipmentGrade.Epic, result.grade);
        }
    }
}
