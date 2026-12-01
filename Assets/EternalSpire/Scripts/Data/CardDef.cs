using System.Collections.Generic;
using EternalSpire.Cards;
using UnityEngine;

namespace EternalSpire.Data
{
    [CreateAssetMenu(menuName = "EternalSpire/Card")]
    public sealed class CardDef : ScriptableObject, ICardData
    {
        public string id;
        public string nameKey;
        public string descriptionKey;
        public Sprite art;
        public CardType type = CardType.Attack;
        public CardRarity rarity = CardRarity.Common;
        public CharacterTag owner = CharacterTag.Common;
        public TargetMode target = TargetMode.Enemy;
        public int cost = 1;
        [Tooltip("Player turns the card stays unplayable after being played (ultimates).")]
        public int cooldownTurns;
        [Tooltip("Lifetime in seconds for Timed cards.")]
        public double timedSeconds;
        public CardKeywords keywords;
        [SerializeReference] public List<IEffect> effects = new List<IEffect>();
        [Tooltip("Upgraded version of this card, if any.")]
        public CardDef upgraded;
        [Tooltip("Ally cards: id of the ally this card belongs to.")]
        public string allyId;
        [Tooltip("True for the card that sits in the D (weapon skill) slot.")]
        public bool weaponSkillSlot;

        public string Id => id;
        public string NameKey => nameKey;
        public string DescriptionKey => descriptionKey;
        public CardType Type => type;
        public CardRarity Rarity => rarity;
        public CharacterTag Owner => owner;
        public int Cost => cost;
        public TargetMode Target => target;
        public CardKeywords Keywords => keywords;
        public int CooldownTurns => cooldownTurns;
        public double TimedSeconds => timedSeconds;
        public IReadOnlyList<IEffect> Effects => effects;
    }
}
