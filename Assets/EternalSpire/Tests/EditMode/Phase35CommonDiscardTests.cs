using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 35: Slay the Spire-style draw+discard (DiscardFromHandEffect) and the new shared Common pool.</summary>
    public sealed class Phase35CommonDiscardTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static EnemyCombatant Passive(int hp = 500) => CombatFactory.Dummy(hp, Intent.Defend(0));

        private static FakeCard DrawDiscard(string id, int draw, int discard, int cost = 0)
        {
            var card = new FakeCard(id) { Cost = cost, Keywords = CardKeywords.Innate };
            if (draw > 0)
                card.With(new DrawCardsEffect(draw));
            return card.With(new DiscardFromHandEffect(discard));
        }

        private static CombatContext Build(IEnumerable<ICardData> deck, params EnemyCombatant[] enemies)
        {
            if (enemies.Length == 0)
                enemies = new[] { Passive() };
            CombatContext c = CombatFactory.Build(deck, enemies);
            c.Start();
            return c;
        }

        private static CardInstance InHand(CombatContext c, string id) => c.Hand.First(card => card.Def.Id == id);

        // ── Core mechanic ──

        [Test]
        public void DiscardFromHandEffect_DefaultsToOne()
        {
            Assert.AreEqual(1, new DiscardFromHandEffect().Count);
            Assert.AreEqual(2, new DiscardFromHandEffect(2).Count);
        }

        [Test]
        public void DrawThenDiscard_SetsPendingAndBlocksPlayAndEndTurn()
        {
            var deck = new List<ICardData> { DrawDiscard("acro", 2, 1) };
            deck.AddRange(CombatFactory.Starter(5, 5));
            CombatContext c = Build(deck);
            Assert.AreEqual(0, c.PendingDiscardCount);
            Assert.IsFalse(c.IsAwaitingDiscard);

            int handBefore = c.Hand.Count;
            Assert.IsTrue(c.TryPlay(InHand(c, "acro"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(handBefore - 1 + 2, c.Hand.Count, "draw resolves before the discard prompt");
            Assert.AreEqual(1, c.PendingDiscardCount);
            Assert.IsTrue(c.IsAwaitingDiscard);

            CardInstance other = c.Hand.First();
            Assert.IsFalse(c.TryPlay(other, c.Enemies[0], out fail));
            Assert.AreEqual(PlayFail.AwaitingDiscard, fail);
            Assert.AreEqual(PlayFail.AwaitingDiscard, c.CanPlay(other, c.Enemies[0]));
            Assert.IsFalse(c.EndTurn(), "End Turn waits for the discard");
            Assert.AreEqual(1, c.Turn);
        }

        [Test]
        public void TryDiscardFromHand_MovesCardToDiscardAndClearsPending()
        {
            var deck = new List<ICardData> { DrawDiscard("acro", 2, 1) };
            deck.AddRange(CombatFactory.Starter(5, 5));
            CombatContext c = Build(deck);
            Assert.IsTrue(c.TryPlay(InHand(c, "acro"), null, out _));

            CardInstance victim = c.Hand.First(card => card.Def.Id == "strike");
            CardInstance discarded = null;
            c.CardDiscarded += card => discarded = card;
            int handBefore = c.Hand.Count;

            Assert.IsTrue(c.TryDiscardFromHand(victim));
            Assert.AreSame(victim, discarded);
            Assert.IsFalse(c.Hand.Contains(victim));
            Assert.IsTrue(c.DiscardPile.Contains(victim));
            Assert.AreEqual(handBefore - 1, c.Hand.Count);
            Assert.AreEqual(0, c.PendingDiscardCount);
            Assert.IsFalse(c.IsAwaitingDiscard);

            Assert.IsFalse(c.TryDiscardFromHand(c.Hand.First()), "nothing pending any more");
            Assert.IsTrue(c.TryPlay(c.Hand.First(card => card.Def.Id == "defend"), null, out PlayFail fail), fail.ToString());
            Assert.IsTrue(c.EndTurn());
        }

        [Test]
        public void TryDiscardFromHand_RejectsCardsNotInHand()
        {
            var deck = new List<ICardData> { DrawDiscard("acro", 1, 1) };
            deck.AddRange(CombatFactory.Starter(5, 5));
            CombatContext c = Build(deck);
            CardInstance acro = InHand(c, "acro");
            Assert.IsFalse(c.TryDiscardFromHand(c.Hand.First()), "no discard pending yet");

            Assert.IsTrue(c.TryPlay(acro, null, out _));
            Assert.IsFalse(c.TryDiscardFromHand(null));
            Assert.IsFalse(c.TryDiscardFromHand(acro), "the resolved card is no longer in hand");
            Assert.IsFalse(c.TryDiscardFromHand(c.DrawPile.First()));
            Assert.AreEqual(1, c.PendingDiscardCount);
        }

        [Test]
        public void MultipleDiscards_NeedEachOne()
        {
            var deck = new List<ICardData> { DrawDiscard("prep_plus", 2, 2) };
            deck.AddRange(CombatFactory.Starter(5, 5));
            CombatContext c = Build(deck);
            Assert.IsTrue(c.TryPlay(InHand(c, "prep_plus"), null, out _));
            Assert.AreEqual(2, c.PendingDiscardCount);

            Assert.IsTrue(c.TryDiscardFromHand(c.Hand[0]));
            Assert.AreEqual(1, c.PendingDiscardCount);
            Assert.IsFalse(c.EndTurn());
            Assert.IsTrue(c.TryDiscardFromHand(c.Hand[0]));
            Assert.AreEqual(0, c.PendingDiscardCount);
            Assert.IsTrue(c.EndTurn());
        }

        [Test]
        public void EmptyHand_NeverSoftlocks()
        {
            // The only card in the deck: after it leaves the hand there is nothing to discard.
            CombatContext c = Build(new List<ICardData> { DrawDiscard("solo", 0, 1) });
            Assert.AreEqual(1, c.Hand.Count);
            Assert.IsTrue(c.TryPlay(InHand(c, "solo"), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(0, c.Hand.Count);
            Assert.AreEqual(0, c.PendingDiscardCount);
            Assert.IsFalse(c.IsAwaitingDiscard);
            Assert.IsTrue(c.EndTurn());
        }

        [Test]
        public void PendingIsCappedByHandSize()
        {
            // Hand: the discard card + 1 strike. Asks for 3 discards but only 1 card is left.
            var deck = new List<ICardData> { DrawDiscard("greedy", 0, 3), TestCards.Strike() };
            CombatContext c = Build(deck);
            Assert.AreEqual(2, c.Hand.Count);
            Assert.IsTrue(c.TryPlay(InHand(c, "greedy"), null, out _));
            Assert.AreEqual(1, c.PendingDiscardCount);
            Assert.IsTrue(c.TryDiscardFromHand(c.Hand.Single()));
            Assert.AreEqual(0, c.PendingDiscardCount);
        }

        [Test]
        public void ExpiringTimedCard_ShrinksPendingSoNoSoftlock()
        {
            var deck = new List<ICardData> { DrawDiscard("solo", 0, 1) };
            CombatContext c = Build(deck);
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));
            Assert.IsTrue(c.TryPlay(InHand(c, "solo"), null, out _));
            Assert.AreEqual(1, c.PendingDiscardCount, "the dagger is the only discard target");

            c.Tick(3.0);
            c.ProcessExpiries();
            Assert.IsFalse(c.Hand.Contains(dagger));
            Assert.AreEqual(0, c.PendingDiscardCount);
            Assert.IsTrue(c.EndTurn());
        }

        [Test]
        public void DiscardingTimedToken_ExhaustsIt()
        {
            var deck = new List<ICardData> { DrawDiscard("solo", 0, 1) };
            CombatContext c = Build(deck);
            CardInstance dagger = c.AddToHand(TestCards.Dagger(3.0));
            Assert.IsTrue(c.TryPlay(InHand(c, "solo"), null, out _));
            Assert.IsTrue(c.TryDiscardFromHand(dagger));
            Assert.IsTrue(c.ExhaustPile.Contains(dagger));
            Assert.IsFalse(c.DiscardPile.Contains(dagger));
        }

        [Test]
        public void PendingResetsWhenCombatEnds()
        {
            var killer = new FakeCard("kill") { Type = CardType.Attack, Target = TargetMode.Enemy, Cost = 0, Keywords = CardKeywords.Innate }
                .With(new DiscardFromHandEffect(1)).With(new DealDamageEffect(999));
            var deck = new List<ICardData> { killer };
            deck.AddRange(CombatFactory.Starter(5, 5));
            CombatContext c = Build(deck, Passive(10));
            Assert.IsTrue(c.TryPlay(InHand(c, "kill"), c.Enemies[0], out _));
            Assert.AreEqual(CombatPhase.Victory, c.Phase);
            Assert.AreEqual(0, c.PendingDiscardCount);
        }

        // ── Content ──

        [TestCase("common_bash", "강타", CardType.Attack, TargetMode.Enemy, 2, 2)]
        [TestCase("common_twin_strike", "연속 베기", CardType.Attack, TargetMode.Enemy, 1, 1)]
        [TestCase("common_cleave", "회전 베기", CardType.Attack, TargetMode.AllEnemies, 1, 1)]
        [TestCase("common_dagger_throw", "단검 투척", CardType.Attack, TargetMode.Enemy, 1, 1)]
        [TestCase("common_acrobatics", "곡예", CardType.Skill, TargetMode.Self, 1, 1)]
        [TestCase("common_prepared", "사전 준비", CardType.Skill, TargetMode.Self, 0, 0)]
        public void NewCommon_Shape(string id, string name, CardType type, TargetMode target, int cost, int plusCost)
        {
            GameDatabase db = LoadSample();
            CardDef card = db.FindCard(id);
            Assert.IsNotNull(card, id);
            Assert.AreEqual(name, db.T(card.nameKey));
            Assert.AreEqual(name + "+", db.T(card.upgraded.nameKey));
            Assert.AreEqual(type, card.type);
            Assert.AreEqual(CardRarity.Common, card.rarity);
            Assert.AreEqual(CharacterTag.Common, card.owner);
            Assert.AreEqual(target, card.target);
            Assert.AreEqual(cost, card.cost);
            Assert.AreEqual(plusCost, card.upgraded.cost);
            Assert.IsTrue(db.cards.Contains(card.upgraded));
            Assert.IsFalse(card.effects.Concat(card.upgraded.effects).Any(e => e.GetType().Name.Contains("Heal")),
                "no healing commons");
        }

        [Test]
        public void NewCommon_Numbers()
        {
            GameDatabase db = LoadSample();
            int Dmg(CardDef c) => c.effects.OfType<DealDamageEffect>().Single().Amount;
            int Hits(CardDef c) => c.effects.OfType<DealDamageEffect>().Single().Hits;
            int Draw(CardDef c) => c.effects.OfType<DrawCardsEffect>().Single().Count;
            int Discard(CardDef c) => c.effects.OfType<DiscardFromHandEffect>().Single().Count;
            int Vuln(CardDef c) => c.effects.OfType<ApplyStatusEffect>().Single(e => e.StatusId == StatusIds.Vulnerable).Duration;

            CardDef bash = db.FindCard("common_bash");
            Assert.AreEqual((10, 2), (Dmg(bash), Vuln(bash)));
            Assert.AreEqual((13, 3), (Dmg(bash.upgraded), Vuln(bash.upgraded)));

            CardDef twin = db.FindCard("common_twin_strike");
            Assert.AreEqual((4, 2), (Dmg(twin), Hits(twin)));
            Assert.AreEqual((5, 2), (Dmg(twin.upgraded), Hits(twin.upgraded)));

            CardDef cleave = db.FindCard("common_cleave");
            Assert.AreEqual(7, Dmg(cleave));
            Assert.AreEqual(10, Dmg(cleave.upgraded));
            Assert.AreEqual(TargetMode.AllEnemies, cleave.effects.OfType<DealDamageEffect>().Single().Target);

            CardDef thrown = db.FindCard("common_dagger_throw");
            Assert.AreEqual((7, 1, 1), (Dmg(thrown), Draw(thrown), Discard(thrown)));
            Assert.AreEqual((10, 1, 1), (Dmg(thrown.upgraded), Draw(thrown.upgraded), Discard(thrown.upgraded)));

            CardDef acro = db.FindCard("common_acrobatics");
            Assert.AreEqual((2, 1), (Draw(acro), Discard(acro)));
            Assert.AreEqual((3, 1), (Draw(acro.upgraded), Discard(acro.upgraded)));

            CardDef prepared = db.FindCard("common_prepared");
            Assert.AreEqual((1, 1), (Draw(prepared), Discard(prepared)));
            Assert.AreEqual((2, 2), (Draw(prepared.upgraded), Discard(prepared.upgraded)));
        }

        [Test]
        public void KeptCommons_StillExist_GuardDrawRemoved()
        {
            GameDatabase db = LoadSample();
            foreach (string id in new[] { "common_kihap", "common_battle_focus", "common_reserve", "common_tactical_draw", "common_quick_search" })
                Assert.IsNotNull(db.FindCard(id), id);
            Assert.IsNull(db.FindCard("common_guard_draw"));
            Assert.IsNull(db.FindCard("common_guard_draw_plus"));
        }

        [TestCase("li_dailin")]
        [TestCase("shoichi")]
        [TestCase("eva")]
        public void StarterDecks_HaveNoAllies_AlliesStaySharedCommons(string heroId)
        {
            GameDatabase db = LoadSample();
            CharacterDef hero = db.FindCharacter(heroId);
            var deck = hero.starterDeck;
            Assert.AreEqual(4, deck.Count(c => c.id == "strike"));
            Assert.AreEqual(4, deck.Count(c => c.id == "defend"));
            Assert.IsTrue(deck.Where(c => c.id != "strike" && c.id != "defend").All(c => c.owner == hero.hero),
                "only 4 타격 + 4 수비 + hero-exclusive cards");

            foreach (string ally in new[] { "ally_estelle_shield", "ally_johan_blessing", "ally_mai_couture" })
            {
                CardDef card = db.FindCard(ally);
                Assert.IsNotNull(card, ally);
                Assert.AreEqual(CardRarity.Common, card.rarity);
                Assert.AreEqual(CharacterTag.Ally, card.owner);
                Assert.IsFalse(deck.Contains(card), ally);
            }
        }

        // ── Real content in combat ──

        private static CombatContext StartLi(GameDatabase db, params string[] enemyIds)
        {
            if (enemyIds.Length == 0)
                enemyIds = new[] { "bear" };
            CharacterDef hero = db.FindCharacter("li_dailin");
            RunState run = hero.CreateRun(7);
            run.BeginChapter(1);
            CombatContext combat = run.BeginCombat(enemyIds.Select(id => db.FindEnemy(id).CreateCombatant()).ToList(),
                hero.CreateMechanic(db));
            combat.Start();
            combat.Energy = 10;
            return combat;
        }

        [Test]
        public void Combat_DaggerThrow_DamagesDrawsThenWaitsForDiscard()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartLi(db);
            EnemyCombatant bear = c.Enemies[0];
            int hp = bear.Hp, hand = c.Hand.Count, pile = c.DrawPile.Count;

            Assert.IsTrue(c.TryPlay(c.AddToHand(db.FindCard("common_dagger_throw")), bear, out PlayFail fail), fail.ToString());
            Assert.AreEqual(7, hp - bear.Hp);
            Assert.AreEqual(hand + 1, c.Hand.Count, "+1 added, -1 played, +1 drawn");
            Assert.AreEqual(pile - 1, c.DrawPile.Count);
            Assert.AreEqual(1, c.PendingDiscardCount);
            Assert.IsTrue(c.TryDiscardFromHand(c.Hand[0]));
            Assert.IsFalse(c.IsAwaitingDiscard);
        }

        [Test]
        public void Combat_Bash_AppliesVulnerable()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartLi(db);
            EnemyCombatant bear = c.Enemies[0];
            int hp = bear.Hp;
            Assert.IsTrue(c.TryPlay(c.AddToHand(db.FindCard("common_bash")), bear, out PlayFail fail), fail.ToString());
            Assert.AreEqual(10, hp - bear.Hp);
            Assert.IsTrue(bear.HasStatus(StatusIds.Vulnerable));
        }

        [Test]
        public void Combat_Cleave_HitsAllEnemies()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartLi(db, "bear", "wolf");
            int[] before = c.Enemies.Select(e => e.Hp).ToArray();
            Assert.IsTrue(c.TryPlay(c.AddToHand(db.FindCard("common_cleave")), null, out PlayFail fail), fail.ToString());
            for (int i = 0; i < c.Enemies.Count; i++)
                Assert.AreEqual(7, before[i] - c.Enemies[i].Hp, c.Enemies[i].Id);
        }

        [Test]
        public void Combat_TwinStrike_HitsTwice()
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartLi(db);
            EnemyCombatant bear = c.Enemies[0];
            int hp = bear.Hp;
            Assert.IsTrue(c.TryPlay(c.AddToHand(db.FindCard("common_twin_strike")), bear, out PlayFail fail), fail.ToString());
            Assert.AreEqual(8, hp - bear.Hp);
        }

        [TestCase("common_acrobatics", 2, 1)]
        [TestCase("common_acrobatics_plus", 3, 1)]
        [TestCase("common_prepared", 1, 1)]
        [TestCase("common_prepared_plus", 2, 2)]
        public void Combat_DrawDiscardSkills(string id, int draws, int discards)
        {
            GameDatabase db = LoadSample();
            CombatContext c = StartLi(db);
            int hand = c.Hand.Count;
            Assert.IsTrue(c.TryPlay(c.AddToHand(db.FindCard(id)), null, out PlayFail fail), fail.ToString());
            Assert.AreEqual(hand + draws, c.Hand.Count);
            Assert.AreEqual(discards, c.PendingDiscardCount);
            for (int i = 0; i < discards; i++)
                Assert.IsTrue(c.TryDiscardFromHand(c.Hand[0]));
            Assert.AreEqual(hand + draws - discards, c.Hand.Count);
            Assert.IsTrue(c.EndTurn());
        }
    }
}
