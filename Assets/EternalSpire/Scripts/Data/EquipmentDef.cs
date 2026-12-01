using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Data
{
    [CreateAssetMenu(menuName = "EternalSpire/Equipment")]
    public sealed class EquipmentDef : ScriptableObject, IEquipmentData
    {
        public string id;
        public string nameKey;
        public Sprite icon;
        public EquipSlot slot = EquipSlot.Weapon;
        public EquipmentGrade grade = EquipmentGrade.Rare;
        [Tooltip("Weapon only: the card the D slot resolves to.")]
        public CardDef weaponSkillCard;
        [Tooltip("Heroes allowed to equip it; empty = everyone.")]
        public List<CharacterTag> allowedFor = new List<CharacterTag>();
        [Header("Stats")]
        [Tooltip("Added to the run's max HP while equipped.")]
        public int maxHpBonus;
        [Tooltip("Flat bonus added to every player attack hit.")]
        public int damageBonus;
        [Tooltip("Extra energy at the start of every player turn.")]
        public int energyBonus;

        public string Id => id;
        public string NameKey => nameKey;
        public EquipSlot Slot => slot;
        public EquipmentGrade Grade => grade;
        public ICardData WeaponSkillCard => weaponSkillCard != null ? weaponSkillCard : null;
        public IReadOnlyList<CharacterTag> AllowedFor => allowedFor;
        public int MaxHpBonus => maxHpBonus;
        public int DamageBonus => damageBonus;
        public int EnergyBonus => energyBonus;
    }
}
