using System.Collections.Generic;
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
    /// <summary>Phase 5: Li D AoE without BAC, 호연각 3-hit chain, choice-based "?" events.</summary>
    public sealed class Phase5Tests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static CardInstance InHand(CombatContext c, string id) => c.Hand.First(card => card.Def.Id == id);
        private static EnemyCombatant Passive(int hp = 500) => CombatFactory.Dummy(hp, Intent.Defend(0));

        private static List<int> RecordHits(CombatContext c)
        {
            var hits = new List<int>();
            c.DamageDealt += (src, tgt, hp, blocked) =>
            {
                if (src != null && src.IsPlayer)
                    hits.Add(hp + blocked);
            };
            return hits;
        }

        // ══════════════════════ Li D: 맹룡과강 ══════════════════════

        private static readonly string[] LiWeaponSkills =
            { "li_weapon_d", "li_weapon_d_iron", "li_weapon_d_meteor", "li_weapon_d_legend" };

        [Test]
        public void LiWeaponSkills_AreNotDrunken()
        {
            GameDatabase db = LoadSample();
            foreach (string id in LiWeaponSkills)
            {
                CardDef card = db.FindCard(id);
                Assert.That(card, Is.Not.Null, id);
                Assert.IsFalse(card.keywords.HasFlag(CardKeywords.Drunken), id);
                Assert.IsTrue(card.weaponSkillSlot, id);
            }
        }

        [Test]
        public void LiD_MaengryongGwagang_IsPureAoe()
        {
            GameDatabase db = LoadSample();
            CardDef liD = db.FindCard("li_weapon_d");
            Assert.AreEqual("맹룡과강", db.T(liD.nameKey));
            Assert.AreEqual(1, liD.cost);
            Assert.AreEqual(TargetMode.AllEnemies, liD.target);
            DealDamageEffect damage = liD.effects.OfType<DealDamageEffect>().Single();
            Assert.AreEqual(TargetMode.AllEnemies, damage.Target);
            Assert.AreEqual(1, liD.effects.Count, "pure damage: no BAC or other effects");
        }

        [Test]
        public void LiD_HitsAllEnemiesWithoutConsumingBac()
        {
            GameDatabase db = LoadSample();
            CardDef liD = db.FindCard("li_weapon_d");
            int damage = liD.effects.OfType<DealDamageEffect>().Single().Amount;
            EnemyCombatant a = Passive(100), b = Passive(100), d = Passive(100);
            var bac = new BacMechanic();
            CombatContext c = CombatFactory.Build(new ICardData[] { liD, TestCards.Strike() }, bac, null, a, b, d);
            c.Start();
            bac.GainGauge(c, 3);
            List<int> hits = RecordHits(c);

            Assert.IsTrue(c.TryPlay(InHand(c, "li_weapon_d"), null, out PlayFail fail), fail.ToString());

            Assert.AreEqual(3, bac.Bac, "D never spends BAC");
            CollectionAssert.AreEqual(new[] { damage, damage, damage }, hits, "one plain hit on each enemy");
            foreach (EnemyCombatant enemy in new[] { a, b, d })
                Assert.AreEqual(100 - damage, enemy.Hp);
        }

        // ══════════════════════ Li Q: 호연각 3-hit chain ══════════════════════

        private const int Base1 = 6, Base2 = 4, Base3 = 4;

        private static FakeCard Hoyeongak3() => new FakeCard(CharacterDef.LiHoyeongak3Id)
        {
            Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy, Keywords = CardKeywords.Token | CardKeywords.Exhaust
        }.With(new DealDamageEffect(Base3));

        private static FakeCard Hoyeongak2() => new FakeCard(CharacterDef.LiHoyeongak2Id)
        {
            Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy, Keywords = CardKeywords.Token | CardKeywords.Exhaust
        }.With(new DealDamageEffect(Base2)).With(new DrunkenChainEffect(CharacterDef.LiHoyeongak3Id));

        private static FakeCard Hoyeongak() => new FakeCard(CharacterDef.LiHoyeongakId)
        {
            Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy, Keywords = CardKeywords.Drunken | CardKeywords.Innate
        }.With(new DealDamageEffect(Base1)).With(new DrunkenChainEffect(CharacterDef.LiHoyeongak2Id));

        private static BacMechanic ChainBac()
        {
            var cards = new Dictionary<string, ICardData>
            {
                [CharacterDef.LiHoyeongak2Id] = Hoyeongak2(),
                [CharacterDef.LiHoyeongak3Id] = Hoyeongak3()
            };
            return new BacMechanic(null, 5, "li_drink", id => cards.TryGetValue(id, out ICardData def) ? def : null);
        }

        private static CombatContext ChainCombat(BacMechanic bac, EnemyCombatant enemy)
        {
            var deck = new List<ICardData> { Hoyeongak() };
            deck.AddRange(CombatFactory.Starter(6, 0));
            CombatContext c = CombatFactory.Build(deck, bac, new CombatConfig { HandLimit = 12 }, enemy);
            c.Start();
            return c;
        }

        [Test]
        public void Hoyeongak_WithBac_OnlyFirstHitSpends_AndWholeChainIsEmpowered()
        {
            EnemyCombatant enemy = Passive();
            BacMechanic bac = ChainBac();
            CombatContext c = ChainCombat(bac, enemy);
            bac.GainGauge(c, 3);
            List<int> hits = RecordHits(c);
            int bonus = bac.DrunkenBonusDamage;

            Assert.IsTrue(c.TryPlay(InHand(c, CharacterDef.LiHoyeongakId), enemy, out PlayFail fail), fail.ToString());
            Assert.AreEqual(2, bac.Bac, "1타 spends 1 BAC");
            CollectionAssert.AreEqual(new[] { Base1 + bonus, Base1 + bonus }, hits);
            CardInstance second = InHand(c, CharacterDef.LiHoyeongak2Id);
            Assert.IsTrue(second.InheritedDrunken);
            Assert.IsFalse(second.Has(CardKeywords.Drunken));
            Assert.AreEqual(0, second.Cost);

            hits.Clear();
            Assert.IsTrue(c.TryPlay(second, enemy, out fail), fail.ToString());
            Assert.AreEqual(2, bac.Bac, "2타 never spends BAC");
            CollectionAssert.AreEqual(new[] { Base2 + bonus, Base2 + bonus }, hits, "2타 inherits bonus + 2 hits");
            CardInstance third = InHand(c, CharacterDef.LiHoyeongak3Id);
            Assert.IsTrue(third.InheritedDrunken);

            hits.Clear();
            Assert.IsTrue(c.TryPlay(third, enemy, out fail), fail.ToString());
            Assert.AreEqual(2, bac.Bac, "3타 never spends BAC");
            CollectionAssert.AreEqual(new[] { Base3 + bonus, Base3 + bonus }, hits, "3타 inherits bonus + 2 hits");

            Assert.IsFalse(c.Hand.Any(h => h.Def.Id.StartsWith(CharacterDef.LiHoyeongakId)), "chain ends after 3타");
            Assert.That(c.ExhaustPile.Select(x => x.Def.Id),
                Is.SupersetOf(new[] { CharacterDef.LiHoyeongak2Id, CharacterDef.LiHoyeongak3Id }), "tokens exhaust");
            Assert.AreEqual(2, c.Energy, "only the 1타 costs energy");
        }

        [Test]
        public void Hoyeongak_WithoutBac_AllThreeHitsAreSingleNormalHits()
        {
            EnemyCombatant enemy = Passive();
            BacMechanic bac = ChainBac();
            CombatContext c = ChainCombat(bac, enemy);
            List<int> hits = RecordHits(c);

            Assert.IsTrue(c.TryPlay(InHand(c, CharacterDef.LiHoyeongakId), enemy, out _));
            CardInstance second = InHand(c, CharacterDef.LiHoyeongak2Id);
            Assert.IsFalse(second.InheritedDrunken);

            // BAC gained mid-chain is never spent by 2타/3타 and does not empower them.
            bac.GainGauge(c, 2);
            Assert.IsTrue(c.TryPlay(second, enemy, out _));
            CardInstance third = InHand(c, CharacterDef.LiHoyeongak3Id);
            Assert.IsFalse(third.InheritedDrunken);
            Assert.IsTrue(c.TryPlay(third, enemy, out _));

            CollectionAssert.AreEqual(new[] { Base1, Base2, Base3 }, hits);
            Assert.AreEqual(2, bac.Bac);
        }

        [Test]
        public void Hoyeongak_FollowUpsAreNotSealedByOverdrink()
        {
            EnemyCombatant enemy = Passive();
            BacMechanic bac = ChainBac();
            CombatContext c = ChainCombat(bac, enemy);
            bac.GainGauge(c, 1);
            Assert.IsTrue(c.TryPlay(InHand(c, CharacterDef.LiHoyeongakId), enemy, out _));
            Assert.AreEqual(0, bac.Bac);

            bac.GainGauge(c, BacMechanic.MaxBac);
            Assert.IsTrue(bac.OverdrunkThisTurn);
            Assert.IsTrue(c.Hand.Where(h => h.Def.Id == "strike").All(h => h.Sealed), "non-tokens sealed");
            CardInstance second = InHand(c, CharacterDef.LiHoyeongak2Id);
            Assert.IsFalse(second.Sealed, "Token follow-up stays playable");

            List<int> hits = RecordHits(c);
            Assert.IsTrue(c.TryPlay(second, enemy, out PlayFail fail), fail.ToString());
            Assert.AreEqual(BacMechanic.MaxBac, bac.Bac, "still no BAC spent");
            Assert.AreEqual(2, hits.Count, "empowerment inherited from the 1타");
            Assert.IsFalse(InHand(c, CharacterDef.LiHoyeongak3Id).Sealed);
        }

        [Test]
        public void SampleContent_HoyeongakChainIsWired()
        {
            GameDatabase db = LoadSample();
            CardDef first = db.FindCard(CharacterDef.LiHoyeongakId);
            CardDef second = db.FindCard(CharacterDef.LiHoyeongak2Id);
            CardDef third = db.FindCard(CharacterDef.LiHoyeongak3Id);
            Assert.That(new[] { first, second, third }, Has.None.Null);

            Assert.AreEqual("호연각", db.T(first.nameKey));
            Assert.AreEqual("호연각 2타", db.T(second.nameKey));
            Assert.AreEqual("호연각 3타", db.T(third.nameKey));
            Assert.AreEqual(1, first.cost);
            Assert.IsTrue(first.keywords.HasFlag(CardKeywords.Drunken));
            Assert.AreEqual(CharacterDef.LiHoyeongak2Id, first.effects.OfType<DrunkenChainEffect>().Single().NextCardId);
            Assert.AreEqual(CharacterDef.LiHoyeongak2Id,
                first.upgraded.effects.OfType<DrunkenChainEffect>().Single().NextCardId, "호연각+ chains too");
            Assert.AreEqual(CharacterDef.LiHoyeongak3Id, second.effects.OfType<DrunkenChainEffect>().Single().NextCardId);
            Assert.IsFalse(third.effects.OfType<DrunkenChainEffect>().Any());
            foreach (CardDef token in new[] { second, third })
            {
                Assert.AreEqual(0, token.cost, token.id);
                Assert.AreEqual(CardKeywords.Token | CardKeywords.Exhaust, token.keywords, token.id);
            }
            Assert.IsTrue(db.FindCharacter("li_dailin").starterDeck.Contains(first));
        }

        [Test]
        public void SampleContent_LiMechanicResolvesChainFromDatabase()
        {
            GameDatabase db = LoadSample();
            var bac = (BacMechanic)db.FindCharacter("li_dailin").CreateMechanic(db);
            EnemyCombatant enemy = Passive();
            CombatContext c = CombatFactory.Build(new ICardData[] { db.FindCard(CharacterDef.LiHoyeongakId) }, bac, null, enemy);
            c.Start();
            bac.GainGauge(c, 1);

            Assert.IsTrue(c.TryPlay(InHand(c, CharacterDef.LiHoyeongakId), enemy, out _));
            CardInstance second = InHand(c, CharacterDef.LiHoyeongak2Id);
            Assert.IsTrue(second.InheritedDrunken);
            Assert.IsTrue(c.TryPlay(second, enemy, out _));
            Assert.IsTrue(InHand(c, CharacterDef.LiHoyeongak3Id).InheritedDrunken);
            Assert.AreEqual(0, bac.Bac);
        }

        // ══════════════════════ "?" choice events ══════════════════════

        private static FakeCard Upgradable(string id) => new FakeCard(id) { Rarity = CardRarity.Common };

        private static MysteryEventPool EventPool()
        {
            var plus = new Dictionary<string, ICardData>
            {
                ["strike"] = new FakeCard("strike_plus"),
                ["defend"] = new FakeCard("defend_plus")
            };
            return new MysteryEventPool(
                new IConsumableData[] { FakeConsumable.Potion("potion_a"), FakeConsumable.Food("food_a", 10) },
                new ICardData[] { Upgradable("common_a"), Upgradable("common_b") },
                new ICardData[] { new FakeCard("rare_a") { Rarity = CardRarity.Rare } },
                def => plus.TryGetValue(def.Id, out ICardData up) ? up : null);
        }

        private static RunState EventRun(int seed = 1, int hp = 20)
        {
            var run = new RunState(seed, CharacterTag.Li, 50);
            run.BeginChapter(1);
            run.AddCard(TestCards.Strike());
            run.AddCard(TestCards.Defend());
            run.SetHp(hp);
            return run;
        }

        [Test]
        public void Catalog_HasFiveToSixWellFormedEvents()
        {
            Assert.That(MysteryEventCatalog.All.Count, Is.InRange(5, 6));
            Assert.That(MysteryEventCatalog.All.Select(e => e.Id).Distinct().Count(), Is.EqualTo(MysteryEventCatalog.All.Count));
            foreach (MysteryEvent ev in MysteryEventCatalog.All)
            {
                Assert.That(ev.Title, Is.Not.Empty, ev.Id);
                Assert.That(ev.Description, Is.Not.Empty, ev.Id);
                Assert.That(ev.AccentColor, Does.Match("^#[0-9A-Fa-f]{6}$"), ev.Id);
                Assert.That(ev.Choices.Count, Is.InRange(2, 3), ev.Id);
                Assert.That(ev.Choices.Select(c => c.Id).Distinct().Count(), Is.EqualTo(ev.Choices.Count), ev.Id);
                foreach (MysteryChoice choice in ev.Choices)
                {
                    Assert.That(choice.Label, Is.Not.Empty, ev.Id + "/" + choice.Id);
                    Assert.That(choice.EffectHint, Is.Not.Empty, ev.Id + "/" + choice.Id);
                }
                Assert.AreSame(ev, MysteryEventCatalog.Find(ev.Id));
            }
        }

        [Test]
        public void Hospital_TreatHealsAndUpgradesACard()
        {
            RunState run = EventRun(hp: 20);
            MysteryChoiceResult r = MysteryEventCatalog.Execute(run, MysteryEventCatalog.Hospital, "treat", EventPool());

            Assert.AreEqual(10, r.HpHealed, "20% of 50");
            Assert.AreEqual(30, run.Hp);
            Assert.That(r.CardUpgraded, Is.Not.Null);
            Assert.IsTrue(r.CardUpgraded.Upgraded);
            Assert.That(r.CardUpgraded.Def.Id, Does.EndWith("_plus"));
            Assert.AreEqual(1, run.Deck.Count(c => c.Upgraded));
            Assert.IsFalse(r.StartsCombat);
            Assert.That(r.Summary, Is.Not.Empty);
        }

        [Test]
        public void Hospital_CreditsAndMedicine()
        {
            RunState run = EventRun();
            MysteryChoiceResult credits = MysteryEventCatalog.Execute(run, MysteryEventCatalog.Hospital, "credits", EventPool());
            Assert.That(credits.CreditsGained, Is.InRange(35, 50));
            Assert.AreEqual(credits.CreditsGained, run.Wallet.Credits);

            MysteryChoiceResult potion = MysteryEventCatalog.Execute(run, MysteryEventCatalog.Hospital, "medicine", EventPool());
            Assert.That(potion.Consumable, Is.Not.Null);
            Assert.IsTrue(potion.ConsumableGranted);
            Assert.AreEqual(1, run.Consumables.Potions.Count + run.Consumables.Food.Count);
        }

        [Test]
        public void ResearchLab_RiskHpForRareCard_OrLeaveSafely()
        {
            RunState run = EventRun(hp: 30);
            MysteryChoiceResult r = MysteryEventCatalog.Execute(run, MysteryEventCatalog.ResearchLab, "experiment", EventPool());
            Assert.AreEqual(8, r.HpLost);
            Assert.AreEqual(22, run.Hp);
            Assert.AreEqual("rare_a", r.CardAdded.Def.Id);
            Assert.That(run.Deck, Does.Contain(r.CardAdded));

            RunState safe = EventRun(hp: 30);
            MysteryChoiceResult leave = MysteryEventCatalog.Execute(safe, MysteryEventCatalog.ResearchLab, "leave", EventPool());
            Assert.AreEqual(0, leave.HpLost);
            Assert.AreEqual(30, safe.Hp);
            Assert.AreEqual(2, safe.Deck.Count);

            RunState serum = EventRun(hp: 30);
            MysteryEventCatalog.Execute(serum, MysteryEventCatalog.ResearchLab, "serum", EventPool());
            Assert.AreEqual(56, serum.MaxHp);
            Assert.AreEqual(24, serum.Hp, "30 - 12 + 6");
        }

        [Test]
        public void HpLoss_NeverKills()
        {
            RunState run = EventRun(hp: 2);
            MysteryChoiceResult r = MysteryEventCatalog.Execute(run, MysteryEventCatalog.ResearchLab, "experiment", EventPool());
            Assert.AreEqual(1, run.Hp);
            Assert.AreEqual(1, r.HpLost);
        }

        [Test]
        public void WildAnimals_FightStartsAmbush_SneakCostsLittleOrNothing()
        {
            RunState run = EventRun(hp: 40);
            MysteryChoiceResult fight = MysteryEventCatalog.Execute(run, MysteryEventCatalog.WildAnimals, "fight", EventPool());
            Assert.IsTrue(fight.StartsCombat);
            Assert.AreEqual(RunPhase.Prep, run.Phase, "the caller starts the combat");
            Assert.AreEqual(40, run.Hp);

            bool scratched = false, clean = false;
            for (int seed = 0; seed < 60; seed++)
            {
                RunState r = EventRun(seed, 40);
                MysteryChoiceResult sneak = MysteryEventCatalog.Execute(r, MysteryEventCatalog.WildAnimals, "sneak", EventPool());
                Assert.IsFalse(sneak.StartsCombat);
                Assert.That(sneak.HpLost, Is.InRange(0, 6));
                scratched |= sneak.HpLost > 0;
                clean |= sneak.HpLost == 0;
            }
            Assert.IsTrue(scratched && clean, "both sneak outcomes occur");
        }

        [Test]
        public void SupplyCrate_OpenGivesRewardOrTrap_LeaveDoesNothing()
        {
            bool trapped = false, rewarded = false;
            for (int seed = 0; seed < 80; seed++)
            {
                RunState run = EventRun(seed, 40);
                MysteryChoiceResult r = MysteryEventCatalog.Execute(run, MysteryEventCatalog.SupplyCrate, "open", EventPool());
                if (r.Trapped)
                {
                    trapped = true;
                    Assert.That(r.HpLost, Is.InRange(4, 7));
                    Assert.AreEqual(40 - r.HpLost, run.Hp);
                }
                else
                {
                    rewarded = true;
                    Assert.IsTrue(r.CreditsGained > 0 || r.Consumable != null || r.CardAdded != null, $"seed {seed}");
                    Assert.AreEqual(40, run.Hp);
                }
            }
            Assert.IsTrue(trapped && rewarded);

            RunState idle = EventRun(hp: 40);
            MysteryChoiceResult leave = MysteryEventCatalog.Execute(idle, MysteryEventCatalog.SupplyCrate, "leave", EventPool());
            Assert.AreEqual(0, leave.CreditsGained + leave.HpLost);
            Assert.IsFalse(leave.Trapped);
        }

        [Test]
        public void Merchant_RequiresCredits()
        {
            RunState broke = EventRun();
            MysteryEvent merchant = MysteryEventCatalog.Find(MysteryEventCatalog.Merchant);
            Assert.IsFalse(merchant.FindChoice("buy").CanChoose(broke));
            MysteryChoiceResult none = MysteryEventCatalog.Execute(broke, merchant, "buy", EventPool());
            Assert.IsNull(none.Consumable);
            Assert.AreEqual(0, broke.Deck.Count(c => c.Upgraded));

            RunState rich = EventRun();
            rich.Wallet.Add(80);
            MysteryChoiceResult bought = MysteryEventCatalog.Execute(rich, merchant, "buy", EventPool());
            Assert.AreEqual(MysteryEventCatalog.MerchantPrice, bought.CreditsSpent);
            Assert.AreEqual(30, rich.Wallet.Credits);
            Assert.IsTrue(bought.ConsumableGranted);
            Assert.That(bought.CardUpgraded, Is.Not.Null);
        }

        [Test]
        public void Campfire_TrainFallsBackToHealWhenNothingToUpgrade()
        {
            RunState run = EventRun(hp: 20);
            run.Deck.Clear();
            MysteryChoiceResult r = MysteryEventCatalog.Execute(run, MysteryEventCatalog.Campfire, "train", EventPool());
            Assert.IsNull(r.CardUpgraded);
            Assert.AreEqual(5, r.HpHealed);
        }

        [Test]
        public void Events_AreDeterministicPerSeed()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                RunState a = EventRun(seed), b = EventRun(seed);
                for (int i = 0; i < 4; i++)
                {
                    MysteryEvent ea = MysteryEventCatalog.Roll(a), eb = MysteryEventCatalog.Roll(b);
                    Assert.AreEqual(ea.Id, eb.Id);
                    string choice = ea.Choices[0].Id;
                    MysteryChoiceResult ra = MysteryEventCatalog.Execute(a, ea, choice, EventPool());
                    MysteryChoiceResult rb = MysteryEventCatalog.Execute(b, eb, choice, EventPool());
                    Assert.AreEqual(ra.Summary, rb.Summary);
                    Assert.AreEqual(ra.CardUpgraded?.Uid, rb.CardUpgraded?.Uid);
                }
                Assert.AreEqual(a.Hp, b.Hp);
                Assert.AreEqual(a.Wallet.Credits, b.Wallet.Credits);
                Assert.AreEqual(a.Rng.Loot.State, b.Rng.Loot.State);
            }
        }

        [Test]
        public void Roll_SkipsExcludedEvents()
        {
            RunState run = EventRun();
            string[] exclude = MysteryEventCatalog.All.Skip(1).Select(e => e.Id).ToArray();
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(MysteryEventCatalog.All[0].Id, MysteryEventCatalog.Roll(run, exclude).Id);
        }

        [Test]
        public void Execute_RejectsCombat()
        {
            RunState run = EventRun();
            run.Phase = RunPhase.InCombat;
            Assert.Throws<System.InvalidOperationException>(() =>
                MysteryEventCatalog.Execute(run, MysteryEventCatalog.Campfire, "rest"));
        }
    }
}
