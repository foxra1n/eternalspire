using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Effects;
using EternalSpire.Run;
using NUnit.Framework;

namespace EternalSpire.Tests
{
    public sealed class ConsumableSlotsTests
    {
        [Test]
        public void FoodHardCapIsTwo()
        {
            var slots = new ConsumableSlots();
            Assert.IsTrue(slots.TryAdd(FakeConsumable.Food("bread", 10)));
            Assert.IsTrue(slots.TryAdd(FakeConsumable.Food("ramen", 15)));

            Assert.IsFalse(slots.CanAdd(FakeConsumable.Food("steak", 20)));
            Assert.IsFalse(slots.TryAdd(FakeConsumable.Food("steak", 20), out ConsumableFail fail));
            Assert.AreEqual(ConsumableFail.Full, fail);
            Assert.AreEqual(2, slots.Food.Count);
            Assert.AreEqual(ConsumableSlots.FoodCap, 2);
        }

        [Test]
        public void FoodCapIsIndependentOfPotions()
        {
            var slots = new ConsumableSlots();
            slots.TryAdd(FakeConsumable.Food("a", 1));
            slots.TryAdd(FakeConsumable.Food("b", 1));
            Assert.IsTrue(slots.TryAdd(FakeConsumable.Potion("p1")));
            Assert.IsTrue(slots.TryAdd(FakeConsumable.Potion("p2")));
            Assert.IsTrue(slots.TryAdd(FakeConsumable.Potion("p3")));
            Assert.IsFalse(slots.TryAdd(FakeConsumable.Potion("p4")));
            Assert.AreEqual(2, slots.Food.Count);
            Assert.AreEqual(3, slots.Potions.Count);
        }

        [Test]
        public void CannotEatInCombat()
        {
            var run = new RunState(1, CharacterTag.Li, 50);
            run.SetHp(20);
            run.Consumables.TryAdd(FakeConsumable.Food("bread", 10));
            run.Phase = RunPhase.InCombat;

            Assert.IsFalse(run.Consumables.TryEat(0, run, out ConsumableFail fail));
            Assert.AreEqual(ConsumableFail.WrongPhase, fail);
            Assert.AreEqual(20, run.Hp);
            Assert.AreEqual(1, run.Consumables.Food.Count, "food is kept when the use is rejected");
            Assert.IsFalse(ConsumableSlots.CanUseIn(run.Consumables.Food[0], RunPhase.InCombat));
        }

        [Test]
        public void FoodWindowBothStillForbiddenInCombat()
        {
            var food = FakeConsumable.Food("bread", 10);
            food.Window = UseWindow.Both;
            Assert.IsFalse(ConsumableSlots.CanUseIn(food, RunPhase.InCombat));
            Assert.IsTrue(ConsumableSlots.CanUseIn(food, RunPhase.Rest));
        }

        [TestCase(RunPhase.Map)]
        [TestCase(RunPhase.Prep)]
        [TestCase(RunPhase.Rest)]
        [TestCase(RunPhase.Shop)]
        [TestCase(RunPhase.Reward)]
        public void EatOutOfCombatHealsAndFreesSlot(RunPhase phase)
        {
            var run = new RunState(1, CharacterTag.Eva, 50) { Phase = phase };
            run.SetHp(20);
            run.Consumables.TryAdd(FakeConsumable.Food("bread", 10));
            run.Consumables.TryAdd(FakeConsumable.Food("ramen", 100));

            Assert.IsTrue(run.Consumables.TryEat(0, run, out _));
            Assert.AreEqual(30, run.Hp);
            Assert.IsTrue(run.Consumables.TryEat(0, run, out _));
            Assert.AreEqual(50, run.Hp, "heal clamps to max HP");
            Assert.AreEqual(0, run.Consumables.Food.Count);
            Assert.IsTrue(run.Consumables.TryAdd(FakeConsumable.Food("again", 5)), "slot freed after eating");
        }

        [Test]
        public void CannotEatAtFullHp()
        {
            var run = new RunState(1, CharacterTag.Li, 50) { Phase = RunPhase.Map };
            run.Consumables.TryAdd(FakeConsumable.Food("bread", 10));
            Assert.IsFalse(run.Consumables.TryEat(0, run, out ConsumableFail fail));
            Assert.AreEqual(ConsumableFail.FullHp, fail);
            Assert.AreEqual(1, run.Consumables.Food.Count);
        }

        [Test]
        public void PotionUsedInCombatRunsThroughQueue()
        {
            var run = new RunState(5, CharacterTag.Shoichi, 60);
            run.AddCard(TestCards.Defend());
            var potion = FakeConsumable.Potion("block_potion");
            potion.EffectList.Add(new GainBlockEffect(12));
            run.Consumables.TryAdd(potion);

            CombatContext combat = run.BeginCombat(new[] { CombatFactory.Dummy() });
            combat.Start();
            Assert.AreEqual(RunPhase.InCombat, run.Phase);

            Assert.IsTrue(run.Consumables.TryUsePotion(0, run, combat, null, out _));
            Assert.AreEqual(12, combat.Player.Block);
            Assert.AreEqual(0, run.Consumables.Potions.Count);
        }
    }
}
