using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using EternalSpire.Combat;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 17 (updated by Phase 18): ultimate costs, 무자비, 비약 sources, 만년 수프.</summary>
    public sealed class Phase17RulesTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static CardDef Card(GameDatabase db, string id)
        {
            CardDef card = db.FindCard(id);
            Assert.That(card, Is.Not.Null, id);
            return card;
        }

        private static int DaggerDrops(CardDef card) =>
            card.effects.OfType<DropDaggerEffect>().Sum(e => e.Count);

        [TestCase("li_ultimate")]
        [TestCase("shoichi_ultimate")]
        public void Ultimate_CostsThree_IncludingPlus(string id)
        {
            GameDatabase db = LoadSample();
            CardDef card = Card(db, id);
            Assert.That(card.cost, Is.EqualTo(3), id);
            Assert.That(card.upgraded, Is.Not.Null, id + " upgraded");
            Assert.That(card.upgraded.cost, Is.EqualTo(3), id + "_plus");
            Assert.That(Card(db, id + "_plus").cost, Is.EqualTo(3));
        }

        [Test]
        public void EvaUltimate_Unchanged()
        {
            GameDatabase db = LoadSample();
            CardDef eva = Card(db, "eva_ultimate");
            Assert.That(eva.cost, Is.EqualTo(1));
            Assert.That(eva.upgraded.cost, Is.EqualTo(1));
            Assert.That(eva.keywords & CardKeywords.Exhaust, Is.EqualTo(CardKeywords.Exhaust));
            Assert.That(eva.effects.OfType<VfBarrageEffect>().Any(), Is.True);
        }

        [Test]
        public void Mujabi_NoExhaust_SingleTarget_DropsFourBiyak()
        {
            GameDatabase db = LoadSample();
            CardDef card = Card(db, "shoichi_ultimate");
            Assert.That(db.T(card.nameKey), Is.EqualTo("무자비"));

            foreach (CardDef c in new[] { card, card.upgraded })
            {
                Assert.That(c.keywords, Is.EqualTo(CardKeywords.None), c.id);
                Assert.That(c.target, Is.EqualTo(TargetMode.Enemy), c.id);
                Assert.That(DaggerDrops(c), Is.EqualTo(4), c.id);
                Assert.That(c.effects.OfType<DealDamageEffect>().Single().Target, Is.EqualTo(TargetMode.Enemy), c.id);
            }

            Assert.That(card.effects.OfType<DealDamageEffect>().Single().Amount, Is.EqualTo(5));
            Assert.That(card.upgraded.effects.OfType<DealDamageEffect>().Single().Amount, Is.EqualTo(7));
        }

        [Test]
        public void BiyakDrops_OnlyFromQ2NegotiationAndUltimate()
        {
            GameDatabase db = LoadSample();
            var droppers = db.cards.Where(c => DaggerDrops(c) > 0).Select(c => c.id).OrderBy(id => id).ToList();
            Assert.That(droppers, Is.EqualTo(new[]
            {
                "shoichi_negotiation", "shoichi_negotiation_plus", "shoichi_q2", "shoichi_q2_plus",
                "shoichi_ultimate", "shoichi_ultimate_plus"
            }));
            foreach (CardDef weapon in db.cards.Where(c => c.weaponSkillSlot && c.owner == CharacterTag.Shoichi))
            {
                Assert.That(weapon.effects.OfType<GainPassiveStackEffect>().Sum(e => e.Count), Is.GreaterThan(0), weapon.id);
                Assert.That(weapon.effects.OfType<DrawCardsEffect>().Sum(e => e.Count), Is.GreaterThan(0), weapon.id);
            }
        }

        [Test]
        public void Food_IsManyeonSoup()
        {
            GameDatabase db = LoadSample();
            ConsumableDef food = db.FindConsumable("food_baked_potato");
            Assert.That(food, Is.Not.Null);
            Assert.That(db.T(food.nameKey), Is.EqualTo("만년 수프"));
            Assert.That(food.kind, Is.EqualTo(ConsumableKind.Food));
        }
    }
}
