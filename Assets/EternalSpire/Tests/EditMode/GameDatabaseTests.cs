using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Tests
{
    public sealed class GameDatabaseTests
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

        private T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        private GameDatabase InMemoryDatabase()
        {
            CardDef strike = Make<CardDef>();
            strike.id = "strike";
            strike.nameKey = "card.strike.name";
            strike.effects.Add(new DealDamageEffect(6));

            StringTable text = Make<StringTable>();
            text.entries.Add(new TextEntry("card.strike.name", "타격"));

            CharacterDef hero = Make<CharacterDef>();
            hero.id = "li_dailin";
            hero.hero = CharacterTag.Li;
            hero.starterDeck.Add(strike);

            GameDatabase db = Make<GameDatabase>();
            db.cards.Add(strike);
            db.roster.Add(hero);
            db.text = text;
            return db;
        }

        [Test]
        public void Lookup_FindsByIdAndReturnsNullForUnknown()
        {
            GameDatabase db = InMemoryDatabase();
            Assert.That(db.FindCard("strike"), Is.Not.Null);
            Assert.That(db.FindCharacter("li_dailin").hero, Is.EqualTo(CharacterTag.Li));
            Assert.That(db.FindCard("nope"), Is.Null);
            Assert.That(db.FindCharacter(null), Is.Null);
        }

        [Test]
        public void T_TranslatesKnownKeysAndFallsBackToKey()
        {
            GameDatabase db = InMemoryDatabase();
            Assert.That(db.T("card.strike.name"), Is.EqualTo("타격"));
            Assert.That(db.T("missing.key"), Is.EqualTo("missing.key"));
            db.text = null;
            Assert.That(db.T("card.strike.name"), Is.EqualTo("card.strike.name"));
        }

        [Test]
        public void CardDef_ImplementsICardData()
        {
            ICardData card = InMemoryDatabase().FindCard("strike");
            Assert.That(card.Id, Is.EqualTo("strike"));
            Assert.That(card.Effects.Count, Is.EqualTo(1));
            Assert.That(card.Effects[0], Is.InstanceOf<DealDamageEffect>());
        }

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        [TestCase("li_dailin", CharacterTag.Li, "리다이린")]
        [TestCase("shoichi", CharacterTag.Shoichi, "쇼이치")]
        [TestCase("eva", CharacterTag.Eva, "이바")]
        public void SampleCharacter_BuildsRunState(string id, CharacterTag tag, string koreanName)
        {
            GameDatabase db = LoadSample();
            CharacterDef def = db.FindCharacter(id);
            Assert.That(def, Is.Not.Null);
            Assert.That(db.T(def.nameKey), Is.EqualTo(koreanName));
            Assert.That(def.signaturePreviewCards.Count, Is.EqualTo(3));

            RunState run = def.CreateRun(42);

            Assert.That(run.CharacterId, Is.EqualTo(id));
            Assert.That(run.Hero, Is.EqualTo(tag));
            Assert.That(run.BaseMaxHp, Is.EqualTo(def.maxHp));
            Assert.That(run.MaxHp, Is.EqualTo(def.maxHp + run.Loadout.TotalMaxHpBonus));
            Assert.That(run.Hp, Is.EqualTo(run.MaxHp));
            Assert.That(run.Wallet.Credits, Is.EqualTo(def.startingCredits));
            Assert.That(run.Deck.Count, Is.EqualTo(def.starterDeck.Count));
            Assert.That(run.Deck.Select(c => c.Uid).Distinct().Count(), Is.EqualTo(run.Deck.Count));
            Assert.That(run.Loadout.Weapon, Is.SameAs(def.startingWeapon));
            Assert.That(run.Loadout.Weapon.WeaponSkillCard, Is.Not.Null);

            run.BeginChapter(1);
            var combat = run.BeginCombat(new[] { db.FindEnemy("chicken").CreateCombatant() });
            Assert.That(combat, Is.Not.Null);
            Assert.That(run.InCombat, Is.True);
        }
    }
}
