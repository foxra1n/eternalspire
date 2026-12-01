using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Tests
{
    /// <summary>Phase 2 sample content: 3 playable hero kits, allies, consumables, enemies, factory wiring.</summary>
    public sealed class Phase2ContentTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
                Object.DestroyImmediate(o);
            created.Clear();
        }

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        // ── Database contents ──

        [TestCase("strike", "타격")]
        [TestCase("defend", "수비")]
        [TestCase("ally_estelle_shield", "에스텔: 방패 방어")]
        [TestCase("ally_johan_blessing", "요한: 축복의 빛")]
        [TestCase("ally_mai_couture", "마이: 오뜨 꾸뛰르")]
        [TestCase("li_weapon_d", "맹룡과강")]
        [TestCase("shoichi_weapon_d", "망토와 단검")]
        [TestCase("eva_weapon_d", "별의 소용돌이")]
        [TestCase("li_drink", "술 마시기")]
        [TestCase("li_hoyeongak", "호연각")]
        [TestCase("li_ultimate", "취호격파산")]
        [TestCase("shoichi_pyori", "표리")]
        [TestCase("shoichi_q2", "단검 분사")]
        [TestCase("shoichi_negotiation", "협상")]
        [TestCase("shoichi_biyak", "비약")]
        [TestCase("shoichi_ultimate", "무자비")]
        [TestCase("eva_light_triad", "빛의 트라이어드")]
        [TestCase("eva_binding_light", "속박의 빛")]
        [TestCase("eva_ultimate", "VF 방출")]
        public void Card_ExistsWithKoreanName(string id, string koreanName)
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(id);
            Assert.That(card, Is.Not.Null, id);
            Assert.That(db.T(card.nameKey), Is.EqualTo(koreanName));
            Assert.That(db.text.Contains(card.descriptionKey), Is.True, card.descriptionKey);
            Assert.That(card.effects.Count, Is.GreaterThan(0));
            Assert.That(card.effects.All(e => e != null), Is.True);
        }

        [Test]
        public void EveryCardEnemyConsumableAndWeapon_HasKoreanText()
        {
            GameDatabase db = LoadSample();
            var keys = db.cards.SelectMany(c => new[] { c.nameKey, c.descriptionKey })
                .Concat(db.enemies.Select(e => e.nameKey))
                .Concat(db.consumables.SelectMany(c => new[] { c.nameKey, c.descriptionKey }))
                .Concat(db.equipment.Select(e => e.nameKey))
                .Concat(db.roster.SelectMany(c => new[] { c.nameKey, c.roleKey, c.summaryKey }));
            foreach (string key in keys)
                Assert.That(db.text.Contains(key), Is.True, key);
            Assert.That(db.cards.Select(c => c.id).Distinct().Count(), Is.EqualTo(db.cards.Count));
        }

        [TestCase("chicken", "닭", false)]
        [TestCase("elite_chicken", "변이 닭", false)]
        [TestCase("wild_dog", "들개", false)]
        [TestCase("mutant_dog", "변이 들개", false)]
        [TestCase("wolf", "늑대", false)]
        [TestCase("bear", "곰", false)]
        [TestCase("mutant_bear", "변이 곰", true)]
        public void Enemy_ExistsWithPattern(string id, string koreanName, bool cancelImmune)
        {
            GameDatabase db = LoadSample();
            EnemyDef enemy = db.FindEnemy(id);
            Assert.That(enemy, Is.Not.Null);
            Assert.That(db.T(enemy.nameKey), Is.EqualTo(koreanName));
            Assert.That(enemy.cancelImmune, Is.EqualTo(cancelImmune));
            Assert.That(enemy.intentPattern.Count, Is.GreaterThan(0));
            EnemyCombatant combatant = enemy.CreateCombatant();
            Assert.That(combatant.CancelImmune, Is.EqualTo(cancelImmune));
            Assert.That(combatant.Hp, Is.EqualTo(enemy.maxHp));
        }

        [Test]
        public void Consumables_FoodAndPotions()
        {
            GameDatabase db = LoadSample();
            ConsumableDef potato = db.FindConsumable("food_baked_potato");
            Assert.That(db.T(potato.nameKey), Is.EqualTo("만년 수프"));
            Assert.That(potato.kind, Is.EqualTo(ConsumableKind.Food));
            Assert.That(potato.heal, Is.GreaterThan(0));
            Assert.That(ConsumableSlots.FoodCap, Is.EqualTo(2));

            ConsumableDef berserker = db.FindConsumable("potion_berserker");
            Assert.That(db.T(berserker.nameKey), Is.EqualTo("광전사의 물약"));
            Assert.That(berserker.kind, Is.EqualTo(ConsumableKind.Potion));
            Assert.That(berserker.effects.OfType<ApplyStatusEffect>().Single().StatusId, Is.EqualTo(StatusIds.Strength));

            ConsumableDef steel = db.FindConsumable("potion_steel");
            Assert.That(db.T(steel.nameKey), Is.EqualTo("강철의 물약"));
            Assert.That(steel.kind, Is.EqualTo(ConsumableKind.Potion));
            Assert.That(steel.effects.OfType<GainBlockEffect>().Any(), Is.True);
        }

        // ── Hero kits ──

        [TestCase("li_dailin", "li_weapon_d", new[] { "li_drink", "li_hoyeongak", "li_ultimate", "li_booze_splash" })]
        [TestCase("shoichi", "shoichi_weapon_d", new[] { "shoichi_pyori", "shoichi_negotiation", "shoichi_ultimate" })]
        [TestCase("eva", "eva_weapon_d", new[] { "eva_light_triad", "eva_binding_light", "eva_ultimate" })]
        public void Hero_StarterDeckSignaturesAndWeapon(string heroId, string weaponSkillId, string[] kitCards)
        {
            GameDatabase db = LoadSample();
            CharacterDef hero = db.FindCharacter(heroId);
            List<string> deck = hero.starterDeck.Select(c => c.id).ToList();

            Assert.That(deck.Count(id => id == "strike"), Is.EqualTo(4));
            Assert.That(deck.Count(id => id == "defend"), Is.EqualTo(4));
            foreach (string id in kitCards)
                Assert.That(deck, Does.Contain(id));
            Assert.That(deck.Count, Is.EqualTo(8 + kitCards.Length));
            // Phase 35: ally cards live in the shared reward/shop pool, not in starter decks.
            Assert.That(hero.starterDeck.Any(c => !string.IsNullOrEmpty(c.allyId) || c.owner == CharacterTag.Ally), Is.False);

            Assert.That(hero.signaturePreviewCards.Select(c => c.id), Is.EqualTo(kitCards.Take(3)));
            Assert.That(hero.accentColor, Is.Not.EqualTo(Color.white));

            CardDef d = hero.startingWeapon.weaponSkillCard;
            Assert.That(d.id, Is.EqualTo(weaponSkillId));
            Assert.That(d.weaponSkillSlot, Is.True);
            Assert.That(d.owner, Is.EqualTo(hero.hero));
            Assert.That(hero.startingWeapon.allowedFor, Does.Contain(hero.hero));

            CardDef ultimate = hero.starterDeck.First(c => c.rarity == CardRarity.Ultimate);
            // Phase 17: 무자비 (Shoichi) no longer exhausts; the other ultimates still do.
            Assert.That(ultimate.keywords.HasFlag(CardKeywords.Exhaust), Is.EqualTo(heroId != "shoichi"));
        }

        [Test]
        public void ShoichiBiyak_IsTimedTokenExhaust()
        {
            GameDatabase db = LoadSample();
            CardDef biyak = db.FindCard("shoichi_biyak");
            Assert.That(biyak.keywords, Is.EqualTo(CardKeywords.Token | CardKeywords.Timed | CardKeywords.Exhaust));
            Assert.That(biyak.timedSeconds, Is.EqualTo(3.0));
            Assert.That(biyak.rarity, Is.EqualTo(CardRarity.Special));
            Assert.That(biyak.cost, Is.EqualTo(0));
            Assert.That(db.FindCard("shoichi_dagger"), Is.Null, "단검 회수 was replaced by 비약");
        }

        // ── CreateMechanic ──

        [TestCase("li_dailin", typeof(BacMechanic))]
        [TestCase("shoichi", typeof(DaggerMechanic))]
        [TestCase("eva", typeof(VfMechanic))]
        public void CreateMechanic_ReturnsHeroMechanic(string heroId, System.Type expected)
        {
            GameDatabase db = LoadSample();
            CharacterMechanic first = db.FindCharacter(heroId).CreateMechanic(db);
            CharacterMechanic second = db.FindCharacter(heroId).CreateMechanic(db);
            Assert.That(first, Is.InstanceOf(expected));
            Assert.That(second, Is.Not.SameAs(first), "one fresh mechanic per combat");
        }

        [Test]
        public void CreateMechanic_ShoichiWithoutDaggerCard_FallsBackToNoMechanic()
        {
            var hero = ScriptableObject.CreateInstance<CharacterDef>();
            created.Add(hero);
            hero.hero = CharacterTag.Shoichi;
            Assert.That(hero.CreateMechanic(null), Is.SameAs(NoMechanic.Instance));

            var dagger = ScriptableObject.CreateInstance<CardDef>();
            created.Add(dagger);
            dagger.id = "custom_dagger";
            dagger.keywords = CardKeywords.Timed | CardKeywords.Token;
            dagger.timedSeconds = 2.0;
            hero.mechanicCard = dagger;
            var mechanic = hero.CreateMechanic(null) as DaggerMechanic;
            Assert.That(mechanic, Is.Not.Null);
            Assert.That(mechanic.TimedSeconds, Is.EqualTo(2.0));
        }

        // ── Combat smoke tests with real content ──

        private static CombatContext StartCombat(GameDatabase db, string heroId, string enemyId,
            out CharacterMechanic mechanic)
        {
            CharacterDef hero = db.FindCharacter(heroId);
            RunState run = hero.CreateRun(7);
            run.BeginChapter(1);
            mechanic = hero.CreateMechanic(db);
            CombatContext combat = run.BeginCombat(new[] { db.FindEnemy(enemyId).CreateCombatant() }, mechanic);
            combat.Start();
            return combat;
        }

        [Test]
        public void Li_DrinkGainsBac_UltimateConsumesIt()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartCombat(db, "li_dailin", "bear", out CharacterMechanic m);
            var bac = (BacMechanic)m;
            c.Energy = 10;

            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("li_drink")), null, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("li_drink")), null, out fail), Is.True, fail.ToString());
            Assert.That(bac.Bac, Is.EqualTo(2));

            EnemyCombatant bear = c.Enemies[0];
            int hp = bear.Hp;
            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("li_ultimate")), bear, out fail), Is.True, fail.ToString());
            Assert.That(bac.Bac, Is.EqualTo(0));
            Assert.That(bear.Hp, Is.LessThan(hp));
        }

        [Test]
        public void Shoichi_PyoriSpawnsQ2ThatDropsBiyak()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartCombat(db, "shoichi", "bear", out CharacterMechanic m);
            var daggers = (DaggerMechanic)m;
            c.Energy = 10;
            EnemyCombatant bear = c.Enemies[0];

            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("shoichi_pyori")), bear, out PlayFail fail), Is.True, fail.ToString());
            CardInstance q2 = c.Hand.Single(card => card.Def.Id == "shoichi_q2");
            Assert.That(c.TryPlay(q2, bear, out fail), Is.True, fail.ToString());
            CardInstance biyak = c.Hand.Single(daggers.IsDagger);
            Assert.That(biyak.Timer, Is.Not.Null);

            int hp = bear.Hp;
            Assert.That(c.TryPlay(biyak, null, out fail), Is.True, fail.ToString());
            Assert.That(hp - bear.Hp, Is.EqualTo(5));
            Assert.That(daggers.PassiveStacks, Is.EqualTo(2), "표리 0 + 단검 분사 1 + 비약 1");
        }

        [Test]
        public void Eva_TriadBuildsVf_UltimateSpendsAllAsMultiHit()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartCombat(db, "eva", "bear", out CharacterMechanic m);
            var vf = (VfMechanic)m;
            c.Energy = 10;
            EnemyCombatant bear = c.Enemies[0];

            Assert.That(c.TryPlay(c.AddToHand(db.FindCard("eva_light_triad")), bear, out PlayFail fail), Is.True, fail.ToString());
            Assert.That(vf.Vf, Is.EqualTo(2));
            CardInstance ultimate = c.AddToHand(db.FindCard("eva_ultimate"));
            Assert.That(c.CanPlay(ultimate, bear), Is.EqualTo(PlayFail.BlockedByMechanic), "needs at least 3 VF");

            vf.GainGauge(c, 3);
            int hp = bear.Hp;
            Assert.That(c.TryPlay(ultimate, bear, out fail), Is.True, fail.ToString());
            Assert.That(vf.Vf, Is.EqualTo(0));
            Assert.That(hp - bear.Hp, Is.EqualTo(5 * 3));
        }
    }
}
