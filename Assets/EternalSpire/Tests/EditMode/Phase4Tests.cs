using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Map;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    internal sealed class FakeEquipment : IEquipmentData
    {
        public string Id { get; set; }
        public string NameKey { get; set; }
        public EquipSlot Slot { get; set; }
        public EquipmentGrade Grade { get; set; } = EquipmentGrade.Rare;
        public ICardData WeaponSkillCard { get; set; }
        public IReadOnlyList<CharacterTag> AllowedFor { get; set; } = Array.Empty<CharacterTag>();
        public int MaxHpBonus { get; set; }
        public int DamageBonus { get; set; }
        public int EnergyBonus { get; set; }

        public FakeEquipment(string id, EquipSlot slot) { Id = id; NameKey = id; Slot = slot; }
    }

    /// <summary>Phase 4: gear stats, ER grades + chapter gates, ER materials, 5-slot evolution, "?" rooms.</summary>
    public sealed class Phase4Tests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static RunState NewRun(int seed = 1, int maxHp = 50) => new RunState(seed, CharacterTag.Li, maxHp);

        // ───────── Loadout stats → RunState ─────────

        [Test]
        public void Loadout_SumsStatBonuses()
        {
            var loadout = new Loadout();
            loadout.TryEquip(new FakeEquipment("w", EquipSlot.Weapon) { DamageBonus = 2, EnergyBonus = 1 }, RunPhase.Prep,
                CharacterTag.Li, out _);
            loadout.TryEquip(new FakeEquipment("b", EquipSlot.Body) { MaxHpBonus = 10, DamageBonus = 1 }, RunPhase.Prep,
                CharacterTag.Li, out _);
            loadout.TryEquip(new FakeEquipment("l", EquipSlot.Leg) { MaxHpBonus = 4, EnergyBonus = 1 }, RunPhase.Prep,
                CharacterTag.Li, out _);

            Assert.AreEqual(14, loadout.TotalMaxHpBonus);
            Assert.AreEqual(3, loadout.TotalDamageBonus);
            Assert.AreEqual(2, loadout.TotalEnergyBonus);
        }

        [Test]
        public void Equip_RaisesMaxHpAndHpByDelta_UnequipClamps()
        {
            RunState run = NewRun(maxHp: 50);
            run.SetHp(30);

            Assert.AreEqual(EquipFail.None, run.TryEquip(new FakeEquipment("b", EquipSlot.Body) { MaxHpBonus = 10 }, out _));
            Assert.AreEqual(60, run.MaxHp);
            Assert.AreEqual(50, run.BaseMaxHp);
            Assert.AreEqual(40, run.Hp, "gaining max HP heals by the same amount");

            // Replacing with a smaller bonus lowers max HP but does not drain Hp below the new max.
            run.TryEquip(new FakeEquipment("b2", EquipSlot.Body) { MaxHpBonus = 4 }, out IEquipmentData previous);
            Assert.AreEqual("b", previous.Id);
            Assert.AreEqual(54, run.MaxHp);
            Assert.AreEqual(40, run.Hp);

            run.SetHp(54);
            Assert.IsTrue(run.TryUnequip(EquipSlot.Body, out _));
            Assert.AreEqual(50, run.MaxHp);
            Assert.AreEqual(50, run.Hp, "losing max HP clamps Hp");
        }

        [Test]
        public void DirectLoadoutEquip_StillUpdatesRunHp()
        {
            RunState run = NewRun(maxHp: 50);
            run.Loadout.TryEquip(new FakeEquipment("h", EquipSlot.Head) { MaxHpBonus = 6 }, run.Phase, run.Hero, out _);
            Assert.AreEqual(56, run.MaxHp);
            Assert.AreEqual(56, run.Hp);
        }

        [Test]
        public void Equip_LockedInCombat()
        {
            RunState run = NewRun();
            run.Phase = RunPhase.InCombat;
            Assert.AreEqual(EquipFail.InCombat, run.TryEquip(new FakeEquipment("b", EquipSlot.Body) { MaxHpBonus = 5 }, out _));
            Assert.AreEqual(50, run.MaxHp);
        }

        // ───────── Loadout stats → CombatContext ─────────

        private static CombatContext GearedCombat(int damageBonus, int energyBonus, int maxHpBonus, out RunState run,
            out EnemyCombatant enemy)
        {
            run = NewRun(maxHp: 50);
            run.TryEquip(new FakeEquipment("w", EquipSlot.Weapon) { DamageBonus = damageBonus, EnergyBonus = energyBonus },
                out _);
            run.TryEquip(new FakeEquipment("b", EquipSlot.Body) { MaxHpBonus = maxHpBonus }, out _);
            for (int i = 0; i < 10; i++)
                run.AddCard(TestCards.Strike());
            enemy = CombatFactory.Dummy(200, Intent.Defend(0));
            CombatContext combat = run.BeginCombat(new[] { enemy });
            combat.Start();
            return combat;
        }

        [Test]
        public void Combat_AppliesGearDamageBonusPerHit()
        {
            CombatContext combat = GearedCombat(3, 0, 0, out _, out EnemyCombatant enemy);
            Assert.AreEqual(3, combat.EquipmentDamageBonus);
            Assert.IsTrue(combat.TryPlay(combat.Hand[0], enemy));
            Assert.AreEqual(200 - 9, enemy.Hp, "6 base + 3 gear");
        }

        [Test]
        public void Combat_GearDamageBonusDoesNotBoostEnemies()
        {
            CombatContext combat = GearedCombat(5, 0, 0, out _, out EnemyCombatant enemy);
            enemy.CurrentIntent = Intent.Attack(8);
            Assert.AreEqual(8, combat.PreviewIntentDamage(enemy));
        }

        [Test]
        public void Combat_GearEnergyBonusEveryTurn()
        {
            CombatContext combat = GearedCombat(0, 2, 0, out _, out _);
            Assert.AreEqual(combat.Config.EnergyPerTurn + 2, combat.Energy);
            combat.EndTurn();
            Assert.AreEqual(combat.Config.EnergyPerTurn + 2, combat.Energy);
        }

        [Test]
        public void Combat_PlayerUsesGearMaxHp()
        {
            CombatContext combat = GearedCombat(0, 0, 12, out RunState run, out _);
            Assert.AreEqual(62, run.MaxHp);
            Assert.AreEqual(62, combat.Player.MaxHp);
            Assert.AreEqual(62, combat.Player.Hp);
        }

        // ───────── Grades + chapter gate ─────────

        [Test]
        public void BloodGrade_GatedToChapterThree()
        {
            Assert.IsTrue(EquipmentRules.IsGradeAllowed(EquipmentGrade.Epic, 1));
            Assert.IsTrue(EquipmentRules.IsGradeAllowed(EquipmentGrade.Legend, 1));
            Assert.IsTrue(EquipmentRules.IsGradeAllowed(EquipmentGrade.Legend, 2));
            Assert.IsFalse(EquipmentRules.IsGradeAllowed(EquipmentGrade.Blood, 1));
            Assert.IsFalse(EquipmentRules.IsGradeAllowed(EquipmentGrade.Blood, 2));
            Assert.IsTrue(EquipmentRules.IsGradeAllowed(EquipmentGrade.Blood, 3));

            RunState run = NewRun();
            var blood = new FakeEquipment("blood", EquipSlot.Body) { Grade = EquipmentGrade.Blood, MaxHpBonus = 20 };
            run.BeginChapter(2);
            Assert.AreEqual(EquipFail.GradeLocked, run.TryEquip(blood, out _));
            Assert.IsNull(run.Loadout.Get(EquipSlot.Body));
            run.BeginChapter(3);
            Assert.AreEqual(EquipFail.None, run.TryEquip(blood, out _));
            Assert.AreEqual(70, run.MaxHp);
        }

        [Test]
        public void CoreEvolve_ChecksMaterialChapterAndConsumes()
        {
            RunState run = NewRun();
            run.BeginChapter(1);
            var rare = new FakeEquipment("rare", EquipSlot.Body) { MaxHpBonus = 5 };
            var epic = new FakeEquipment("epic", EquipSlot.Body) { Grade = EquipmentGrade.Epic, MaxHpBonus = 10 };
            var blood = new FakeEquipment("blood", EquipSlot.Body) { Grade = EquipmentGrade.Blood, MaxHpBonus = 20 };
            run.TryEquip(rare, out _);
            Assert.AreEqual(55, run.Hp);

            Assert.AreEqual(EvolveFail.NoMaterial, run.TryEvolve(rare, "mithril", 1, new[] { epic }, out _));
            run.Materials.Add("mithril");
            Assert.AreEqual(EvolveFail.NotEquipped, run.TryEvolve(epic, "mithril", 1, new[] { blood }, out _));
            Assert.AreEqual(EvolveFail.None, run.TryEvolve(rare, "mithril", 1, new[] { epic }, out IEquipmentData result));
            Assert.AreSame(epic, result);
            Assert.AreSame(epic, run.Loadout.Get(EquipSlot.Body));
            Assert.AreEqual(0, run.Materials.Count("mithril"));
            Assert.AreEqual(60, run.MaxHp);
            Assert.AreEqual(60, run.Hp);

            run.Materials.Add("blood_pack");
            Assert.AreEqual(EvolveFail.ChapterLocked, run.TryEvolve(epic, "blood_pack", 3, new[] { blood }, out _));
            // Even a chapter-1 material cannot roll a Blood result before chapter 3.
            Assert.AreEqual(EvolveFail.NoValidResult, run.TryEvolve(epic, "blood_pack", 1, new[] { blood }, out _));
            Assert.AreEqual(1, run.Materials.Count("blood_pack"), "failed evolutions keep the material");

            run.Phase = RunPhase.InCombat;
            Assert.AreEqual(EvolveFail.InCombat, run.TryEvolve(epic, "blood_pack", 3, new[] { blood }, out _));
        }

        // ───────── Sample content: ER materials + 5-slot ladder ─────────

        private static readonly (string Id, string Name, int MinChapter)[] ErMaterials =
        {
            ("life_tree", "생명의 나무", 1), ("meteorite", "운석", 1), ("mithril", "미스릴", 1),
            ("force_core", "포스 코어", 1), ("blood_pack", "혈액팩", 2)
        };

        [Test]
        public void Content_FiveErMaterials()
        {
            GameDatabase db = LoadSample();
            Assert.AreEqual(5, db.materials.Count);
            foreach ((string id, string name, int minChapter) in ErMaterials)
            {
                EvolutionMaterialDef mat = db.FindMaterial(id);
                Assert.That(mat, Is.Not.Null, id);
                Assert.AreEqual(name, db.T(mat.nameKey));
                Assert.AreEqual(minChapter, mat.minChapter, id);
                Assert.That(mat.shopPrice, Is.GreaterThan(0), id);
            }
            Assert.IsFalse(db.FindMaterial("blood_pack").IsUnlocked(1));
            Assert.IsTrue(db.FindMaterial("blood_pack").IsUnlocked(2));
        }

        [Test]
        public void Content_HeroesStartWithAllFiveRareSlots()
        {
            GameDatabase db = LoadSample();
            Assert.AreEqual(4, db.startingArmor.Count);
            foreach (CharacterDef hero in db.roster)
            {
                RunState run = hero.CreateRun(5, db);
                foreach (EquipSlot slot in Enum.GetValues(typeof(EquipSlot)))
                {
                    IEquipmentData item = run.Loadout.Get(slot);
                    Assert.That(item, Is.Not.Null, $"{hero.id} {slot}");
                    Assert.AreEqual(EquipmentGrade.Rare, item.Grade, $"{hero.id} {slot}");
                }
                Assert.AreEqual(hero.maxHp + run.Loadout.TotalMaxHpBonus, run.MaxHp);
                Assert.That(run.Loadout.TotalMaxHpBonus, Is.GreaterThan(0));
                Assert.AreEqual(run.MaxHp, run.Hp);
                // CreateRun without a database uses the hero's own starting armor list.
                Assert.AreEqual(5, hero.CreateRun(5).Loadout.Equipped.Count());
            }
        }

        /// <summary>Walks Rare → Epic → Legend (chapter 1) → Blood (chapter 3) for one slot using the real table.</summary>
        private static void WalkLadder(GameDatabase db, RunState run, EquipSlot slot)
        {
            var seen = new List<EquipmentGrade> { run.Loadout.Get(slot).Grade };
            for (int step = 0; step < 3; step++)
            {
                var current = (EquipmentDef)run.Loadout.Get(slot);
                List<EvolutionRule> rules = db.evolutionTable.RulesFrom(current).ToList();
                Assert.That(rules, Is.Not.Empty, $"{current.id} has no evolution");
                EvolutionRule rule = rules[0];
                run.Materials.Add(rule.material.id);

                if (rule.material.id == "blood_pack")
                {
                    Assert.AreEqual(1, run.Chapter);
                    Assert.AreEqual(EvolveFail.ChapterLocked,
                        db.evolutionTable.TryEvolve(run, current, rule.material, out _), current.id);
                    run.BeginChapter(3);
                }

                int hpBefore = run.MaxHp;
                Assert.AreEqual(EvolveFail.None, db.evolutionTable.TryEvolve(run, current, rule.material, out EquipmentDef next),
                    $"{current.id} + {rule.material.id}");
                Assert.AreSame(next, run.Loadout.Get(slot));
                Assert.That(next.grade, Is.GreaterThan(current.grade));
                Assert.That(run.MaxHp, Is.GreaterThanOrEqualTo(hpBefore));
                Assert.IsTrue(db.text.Contains(next.nameKey), next.nameKey);
                Assert.AreSame(next, db.FindEquipment(next.id));
                seen.Add(next.grade);
            }
            CollectionAssert.AreEqual(
                new[] { EquipmentGrade.Rare, EquipmentGrade.Epic, EquipmentGrade.Legend, EquipmentGrade.Blood }, seen,
                slot.ToString());
        }

        [Test]
        public void Content_EverySlotEvolvesRareEpicLegendBlood()
        {
            GameDatabase db = LoadSample();
            foreach (CharacterDef hero in db.roster)
            {
                foreach (EquipSlot slot in Enum.GetValues(typeof(EquipSlot)))
                {
                    RunState run = hero.CreateRun(17, db);
                    run.BeginChapter(1);
                    WalkLadder(db, run, slot);
                    if (slot == EquipSlot.Weapon)
                        Assert.That(run.Loadout.Weapon.WeaponSkillCard, Is.Not.Null);
                }
            }
        }

        [Test]
        public void Content_ShopMaterialsReachLegendAndOnlyBloodPackMakesBlood()
        {
            GameDatabase db = LoadSample();
            var used = new HashSet<string>();
            foreach (EvolutionRule rule in db.evolutionTable.rules)
            {
                used.Add(rule.material.id);
                foreach (EquipmentDef result in rule.results)
                {
                    if (result.grade == EquipmentGrade.Blood)
                        Assert.AreEqual("blood_pack", rule.material.id, result.id);
                    else
                    {
                        Assert.AreNotEqual("blood_pack", rule.material.id, result.id);
                        Assert.That(result.grade, Is.EqualTo(EquipmentGrade.Epic).Or.EqualTo(EquipmentGrade.Legend));
                    }
                    Assert.AreEqual(rule.from.slot, result.slot);
                }
            }
            CollectionAssert.AreEquivalent(ErMaterials.Select(m => m.Id), used);
            Assert.That(db.equipment.Where(e => e.grade == EquipmentGrade.Blood).Select(e => e.slot).Distinct().Count(),
                Is.EqualTo(5));
        }

        [Test]
        public void Content_LegendGearAddsCombatStats()
        {
            GameDatabase db = LoadSample();
            CharacterDef hero = db.FindCharacter("li_dailin");
            RunState run = hero.CreateRun(3, db);
            run.BeginChapter(1);
            Assert.AreEqual(EquipFail.None, run.TryEquip(db.FindEquipment("li_dragon_staff"), out _));
            Assert.AreEqual(EquipFail.None, run.TryEquip(db.FindEquipment("leg_mithril_boots"), out _));
            Assert.AreEqual(EquipFail.GradeLocked, run.TryEquip(db.FindEquipment("li_blood_staff"), out _));

            CombatContext combat = run.BeginCombat(new[] { db.FindEnemy("chicken").CreateCombatant() });
            combat.Start();
            Assert.AreEqual(run.Loadout.TotalDamageBonus, combat.EquipmentDamageBonus);
            Assert.That(combat.EquipmentDamageBonus, Is.GreaterThan(0));
            Assert.AreEqual(combat.Config.EnergyPerTurn + 1, combat.Energy);
        }

        // ───────── "?" Mystery rooms ─────────

        private static MysteryRoomPool Pool() => new MysteryRoomPool(
            new IConsumableData[] { FakeConsumable.Potion("potion_a"), FakeConsumable.Food("food_a", 10) },
            new ICardData[] { TestCards.Strike(), TestCards.Defend() });

        private static MysteryRoomConfig Only(MysteryOutcome outcome)
        {
            var c = new MysteryRoomConfig
            {
                CreditsWeight = 0, HealWeight = 0, ConsumableWeight = 0, CardWeight = 0, NothingWeight = 0,
                TrapWeight = 0, AmbushWeight = 0
            };
            switch (outcome)
            {
                case MysteryOutcome.GoodCredits: c.CreditsWeight = 1; break;
                case MysteryOutcome.GoodHeal: c.HealWeight = 1; break;
                case MysteryOutcome.GoodConsumable: c.ConsumableWeight = 1; break;
                case MysteryOutcome.GoodCard: c.CardWeight = 1; break;
                case MysteryOutcome.Nothing: c.NothingWeight = 1; break;
                case MysteryOutcome.TrapDamage: c.TrapWeight = 1; break;
                case MysteryOutcome.AmbushCombat: c.AmbushWeight = 1; break;
            }
            return c;
        }

        [Test]
        public void Mystery_SameSeedSameResults()
        {
            for (int seed = 0; seed < 25; seed++)
            {
                RunState a = NewRun(seed), b = NewRun(seed);
                a.BeginChapter(1);
                b.BeginChapter(1);
                for (int i = 0; i < 6; i++)
                {
                    MysteryResult ra = MysteryRoomResolver.Resolve(a, Pool());
                    MysteryResult rb = MysteryRoomResolver.Resolve(b, Pool());
                    Assert.AreEqual(ra.Outcome, rb.Outcome, $"seed {seed} room {i}");
                    Assert.AreEqual(ra.CreditsGained, rb.CreditsGained);
                    Assert.AreEqual(ra.HpLost, rb.HpLost);
                    Assert.AreEqual(ra.Consumable?.Id, rb.Consumable?.Id);
                    Assert.AreEqual(ra.CardAdded?.Def.Id, rb.CardAdded?.Def.Id);
                }
                Assert.AreEqual(a.Wallet.Credits, b.Wallet.Credits);
                Assert.AreEqual(a.Hp, b.Hp);
                Assert.AreEqual(a.Deck.Count, b.Deck.Count);
            }
        }

        [Test]
        public void Mystery_AllOutcomesAppearAcrossSeeds()
        {
            var seen = new HashSet<MysteryOutcome>();
            for (int seed = 0; seed < 300; seed++)
            {
                RunState run = NewRun(seed);
                run.BeginChapter(1);
                seen.Add(MysteryRoomResolver.Resolve(run, Pool()).Outcome);
            }
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(MysteryOutcome)), seen);
        }

        [Test]
        public void Mystery_DoesNotShiftOtherStreams()
        {
            RunState a = NewRun(99), b = NewRun(99);
            MysteryRoomResolver.Resolve(a, Pool());
            Assert.AreEqual(a.Rng.Loot.State, b.Rng.Loot.State);
            Assert.AreEqual(a.Rng.Shuffle.State, b.Rng.Shuffle.State);
            Assert.AreNotEqual(a.Rng.Reward.State, b.Rng.Reward.State);
        }

        [Test]
        public void Mystery_GoodOutcomesMutateRun()
        {
            RunState run = NewRun(4);
            run.BeginChapter(2);
            int credits = run.Wallet.Credits;
            MysteryResult r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.GoodCredits));
            Assert.AreEqual(MysteryOutcome.GoodCredits, r.Outcome);
            Assert.That(r.CreditsGained, Is.InRange(20 + 15, 40 + 15));
            Assert.AreEqual(credits + r.CreditsGained, run.Wallet.Credits);

            run.SetHp(10);
            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.GoodHeal));
            Assert.AreEqual(13, r.HpHealed, "25% of 50, rounded up");
            Assert.AreEqual(23, run.Hp);

            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.GoodConsumable));
            Assert.IsTrue(r.ConsumableGranted);
            Assert.That(run.Consumables.Potions.Concat(run.Consumables.Food), Does.Contain(r.Consumable));

            int deck = run.Deck.Count;
            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.GoodCard));
            Assert.AreEqual(deck + 1, run.Deck.Count);
            Assert.AreSame(r.CardAdded, run.Deck.Last());
        }

        [Test]
        public void Mystery_BadOutcomes()
        {
            RunState run = NewRun(8);
            run.BeginChapter(1);
            int credits = run.Wallet.Credits;

            MysteryResult r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.Nothing));
            Assert.AreEqual(MysteryOutcome.Nothing, r.Outcome);
            Assert.AreEqual(50, run.Hp);
            Assert.AreEqual(credits, run.Wallet.Credits);

            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.TrapDamage));
            Assert.That(r.HpLost, Is.InRange(3, 6));
            Assert.AreEqual(50 - r.HpLost, run.Hp);

            run.SetHp(2);
            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.TrapDamage));
            Assert.AreEqual(1, run.Hp, "a trap never kills");
            Assert.AreEqual(1, r.HpLost);

            RunPhase phase = run.Phase;
            r = MysteryRoomResolver.Resolve(run, Pool(), Only(MysteryOutcome.AmbushCombat));
            Assert.IsTrue(r.StartsCombat);
            Assert.AreEqual(phase, run.Phase, "the caller starts the ambush combat");
        }

        [Test]
        public void Mystery_FullSlotsAndEmptyPools()
        {
            RunState run = NewRun(12);
            for (int i = 0; i < ConsumableSlots.DefaultPotionCap; i++)
                run.Consumables.TryAdd(FakeConsumable.Potion("p" + i));
            var potionOnly = new MysteryRoomPool(new IConsumableData[] { FakeConsumable.Potion("extra") });
            MysteryResult r = MysteryRoomResolver.Resolve(run, potionOnly, Only(MysteryOutcome.GoodConsumable));
            Assert.AreEqual(MysteryOutcome.GoodConsumable, r.Outcome);
            Assert.IsFalse(r.ConsumableGranted, "full slots: UI offers replace/discard");
            Assert.AreEqual("extra", r.Consumable.Id);

            r = MysteryRoomResolver.Resolve(run, new MysteryRoomPool(), Only(MysteryOutcome.GoodCard));
            Assert.AreEqual(MysteryOutcome.GoodCredits, r.Outcome, "empty pool falls back to credits");
        }

        [Test]
        public void Mystery_NotInCombat()
        {
            RunState run = NewRun();
            run.Phase = RunPhase.InCombat;
            Assert.Throws<InvalidOperationException>(() => MysteryRoomResolver.Resolve(run, Pool()));
        }
    }
}
