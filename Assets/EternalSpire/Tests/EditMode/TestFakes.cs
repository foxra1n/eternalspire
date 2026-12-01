using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Effects;
using EternalSpire.Rng;
using EternalSpire.Run;

namespace EternalSpire.Tests
{
    internal sealed class FakeCard : ICardData
    {
        public string Id { get; set; }
        public string NameKey { get; set; }
        public CardType Type { get; set; } = CardType.Skill;
        public CardRarity Rarity { get; set; } = CardRarity.Starter;
        public CharacterTag Owner { get; set; } = CharacterTag.Common;
        public int Cost { get; set; } = 1;
        public TargetMode Target { get; set; } = TargetMode.Self;
        public CardKeywords Keywords { get; set; }
        public int CooldownTurns { get; set; }
        public double TimedSeconds { get; set; }
        public List<IEffect> EffectList { get; } = new List<IEffect>();
        public IReadOnlyList<IEffect> Effects => EffectList;

        public FakeCard(string id) { Id = id; NameKey = id; }

        public FakeCard With(IEffect effect)
        {
            EffectList.Add(effect);
            return this;
        }
    }

    internal sealed class FakeConsumable : IConsumableData
    {
        public string Id { get; set; }
        public string NameKey { get; set; }
        public ConsumableKind Kind { get; set; }
        public UseWindow Window { get; set; } = UseWindow.Both;
        public int Heal { get; set; }
        public List<IEffect> EffectList { get; } = new List<IEffect>();
        public IReadOnlyList<IEffect> Effects => EffectList;

        public static FakeConsumable Food(string id, int heal) =>
            new FakeConsumable { Id = id, NameKey = id, Kind = ConsumableKind.Food, Heal = heal, Window = UseWindow.Both };

        public static FakeConsumable Potion(string id) =>
            new FakeConsumable { Id = id, NameKey = id, Kind = ConsumableKind.Potion, Window = UseWindow.InCombatPlayerTurn };
    }

    internal static class TestCards
    {
        /// <summary>타격: 1 energy, 6 damage.</summary>
        public static FakeCard Strike() => new FakeCard("strike")
        {
            NameKey = "타격", Type = CardType.Attack, Cost = 1, Target = TargetMode.Enemy
        }.With(new DealDamageEffect(6));

        /// <summary>수비: 1 energy, 5 block.</summary>
        public static FakeCard Defend() => new FakeCard("defend")
        {
            NameKey = "수비", Type = CardType.Skill, Cost = 1, Target = TargetMode.Self
        }.With(new GainBlockEffect(5));

        /// <summary>Shoichi 단검 회수: Timed 3s token, 0 cost, 4 damage.</summary>
        public static FakeCard Dagger(double seconds = 3.0) => new FakeCard("dagger")
        {
            Type = CardType.Attack, Cost = 0, Target = TargetMode.Enemy,
            Keywords = CardKeywords.Timed | CardKeywords.Token, TimedSeconds = seconds
        }.With(new DealDamageEffect(4));
    }

    internal static class CombatFactory
    {
        public static CombatContext Build(IEnumerable<ICardData> deck, params EnemyCombatant[] enemies)
        {
            return Build(deck, null, null, enemies);
        }

        public static CombatContext Build(IEnumerable<ICardData> deck, CharacterMechanic mechanic, CombatConfig config,
            params EnemyCombatant[] enemies)
        {
            var cards = new List<CardInstance>();
            int uid = 1;
            foreach (ICardData def in deck)
                cards.Add(new CardInstance(uid++, def));
            var player = new Combatant("player", 80);
            return new CombatContext(player, enemies, cards, new RngStreams(1234), mechanic, config);
        }

        public static EnemyCombatant Dummy(int hp = 40, params Intent[] pattern)
        {
            if (pattern == null || pattern.Length == 0)
                pattern = new[] { Intent.Attack(8) };
            return new EnemyCombatant("dummy", hp, new CyclingIntentSource(pattern));
        }

        public static List<ICardData> Starter(int strikes = 5, int defends = 5)
        {
            var deck = new List<ICardData>();
            for (int i = 0; i < strikes; i++) deck.Add(TestCards.Strike());
            for (int i = 0; i < defends; i++) deck.Add(TestCards.Defend());
            return deck;
        }
    }
}
