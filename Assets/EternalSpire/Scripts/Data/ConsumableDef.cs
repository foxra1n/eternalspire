using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Data
{
    [CreateAssetMenu(menuName = "EternalSpire/Consumable")]
    public sealed class ConsumableDef : ScriptableObject, IConsumableData
    {
        public string id;
        public string nameKey;
        public string descriptionKey;
        public Sprite icon;
        public ConsumableKind kind = ConsumableKind.Potion;
        [Tooltip("Ignored for food (always out of combat).")]
        public UseWindow window = UseWindow.InCombatPlayerTurn;
        [Tooltip("HP restored when used out of combat.")]
        public int heal;
        [SerializeReference] public List<IEffect> effects = new List<IEffect>();

        public string Id => id;
        public string NameKey => nameKey;
        public ConsumableKind Kind => kind;
        public UseWindow Window => window;
        public int Heal => heal;
        public IReadOnlyList<IEffect> Effects => effects;
    }
}
