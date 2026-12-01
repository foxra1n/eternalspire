using System;
using System.Collections.Generic;
using EternalSpire.Combat;
using UnityEngine;

namespace EternalSpire.Data
{
    /// <summary>Serializable form of a Core Intent.</summary>
    [Serializable]
    public sealed class IntentEntry
    {
        public IntentKind kind = IntentKind.Attack;
        public int damage;
        public int hits = 1;
        public int block;
        public string statusId;
        public int statusStacks;
        public int statusDuration = -1;
        [Tooltip("무리: extra damage per hit for each other living enemy.")]
        public int packBonus;

        public Intent ToIntent() => new Intent(kind, damage, hits, block, statusId, statusStacks, statusDuration, packBonus);

        public static IntentEntry Attack(int damage, int hits = 1) =>
            new IntentEntry { kind = IntentKind.Attack, damage = damage, hits = hits };

        public static IntentEntry Defend(int block) => new IntentEntry { kind = IntentKind.Defend, block = block };

        public static IntentEntry AttackDefend(int damage, int block) =>
            new IntentEntry { kind = IntentKind.AttackDefend, damage = damage, block = block };

        public static IntentEntry Buff(string statusId, int stacks, int duration = -1) =>
            new IntentEntry { kind = IntentKind.Buff, statusId = statusId, statusStacks = stacks, statusDuration = duration };

        public static IntentEntry Debuff(string statusId, int stacks, int duration) =>
            new IntentEntry { kind = IntentKind.Debuff, statusId = statusId, statusStacks = stacks, statusDuration = duration };

        /// <summary>강타 준비 중: telegraphs next turn's HeavyStunAttack; interrupted only by Stun / cancel.</summary>
        public static IntentEntry Charge(int block = 0) => new IntentEntry { kind = IntentKind.Charge, block = block };

        /// <summary>Charged slam: high damage, then Stun on the player.</summary>
        public static IntentEntry HeavyStunAttack(int damage, int stunStacks = 1) =>
            new IntentEntry
            {
                kind = IntentKind.HeavyStunAttack, damage = damage, statusId = StatusIds.Stun, statusStacks = stunStacks
            };

        /// <summary>무리: every living enemy gains the status.</summary>
        public static IntentEntry PackBuff(string statusId, int stacks) =>
            new IntentEntry { kind = IntentKind.PackBuff, statusId = statusId, statusStacks = stacks };

        /// <summary>무리 attack: +packBonus per hit per other living enemy, optionally inflicting a status (Bleed).</summary>
        public static IntentEntry PackAttack(int damage, int hits, int packBonus, string statusId = null, int stacks = 0) =>
            new IntentEntry
            {
                kind = IntentKind.Attack, damage = damage, hits = hits, packBonus = packBonus,
                statusId = statusId, statusStacks = stacks
            };
    }

    [CreateAssetMenu(menuName = "EternalSpire/Enemy")]
    public sealed class EnemyDef : ScriptableObject
    {
        public string id;
        public string nameKey;
        public Sprite sprite;
        [Tooltip("Multiplied over the sprite; mutant variants reuse a base sprite with a purple-crimson tint.")]
        public Color tint = Color.white;
        public int maxHp = 20;
        [Tooltip("Bosses: Li's hard cancel is ignored.")]
        public bool cancelImmune;
        [Tooltip("Phase 15: HP damage taken during a Charge turn that interrupts it (0 = only Stun / cancel).")]
        public int chargeBreakDamage;
        [Tooltip("Intents played in order, looping.")]
        public List<IntentEntry> intentPattern = new List<IntentEntry>();

        /// <summary>Creates a fresh combat instance with a cycling intent source.</summary>
        public EnemyCombatant CreateCombatant()
        {
            var pattern = new List<Intent>();
            foreach (IntentEntry entry in intentPattern)
                if (entry != null)
                    pattern.Add(entry.ToIntent());
            if (pattern.Count == 0)
                pattern.Add(new Intent(IntentKind.Unknown));
            return new EnemyCombatant(id, maxHp, new CyclingIntentSource(pattern.ToArray()))
            {
                CancelImmune = cancelImmune,
                ChargeBreakDamage = Math.Max(0, chargeBreakDamage)
            };
        }
    }
}
