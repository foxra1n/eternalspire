using System;
using System.Collections.Generic;

namespace EternalSpire.Map
{
    /// <summary>One enemy group, by EnemyDef id. Order is the on-screen order.</summary>
    public sealed class Encounter
    {
        public string Id { get; }
        public IReadOnlyList<string> EnemyIds { get; }

        public Encounter(string id, params string[] enemyIds)
        {
            Id = id;
            EnemyIds = enemyIds;
        }

        public int Count => EnemyIds.Count;

        public override string ToString() => $"{Id} [{string.Join(", ", EnemyIds)}]";
    }

    /// <summary>
    /// Which enemy groups each room can spawn, per chapter. Pure data + a seeded pick, so the same
    /// RNG state always yields the same group. Rules: normal fights have at most 3 enemies (박쥐 / 멧돼지 at most 2), the only
    /// 4-enemy group is the elite 변이 닭 x4, and 곰 / 변이 곰 never appear before chapter 2 outside
    /// boss rooms. Phase 15 ER bosses: chapter 1 변이 곰, chapter 2 알파 + 오메가, chapter 3 위클라인.
    /// </summary>
    public static class EncounterCatalog
    {
        public const string Chicken = "chicken";
        public const string EliteChicken = "elite_chicken";
        public const string WildDog = "wild_dog";
        public const string MutantDog = "mutant_dog";
        public const string Wolf = "wolf";
        public const string Bat = "bat";
        public const string Boar = "boar";
        public const string Bear = "bear";
        public const string MutantBear = "mutant_bear";
        public const string Alpha = "alpha";
        public const string Omega = "omega";
        public const string Wickeline = "wickeline";

        /// <summary>Chapter at which bears join normal and elite pools.</summary>
        public const int BearMinChapter = 2;

        private static Encounter Pack(string enemyId, int count)
        {
            var ids = new string[count];
            for (int i = 0; i < count; i++)
                ids[i] = enemyId;
            return new Encounter($"{enemyId}_x{count}", ids);
        }

        private static readonly Encounter[] NormalBase =
        {
            Pack(Chicken, 3), Pack(WildDog, 3), Pack(MutantDog, 3),
            Pack(Chicken, 2), Pack(Wolf, 2), Pack(WildDog, 2), Pack(MutantDog, 2),
            Pack(Bat, 1), Pack(Bat, 2), Pack(Boar, 1), Pack(Boar, 2)
        };

        private static readonly Encounter[] NormalBears = { Pack(Bear, 2), Pack(MutantBear, 2) };

        private static readonly Encounter[] EliteBase = { Pack(EliteChicken, 4), Pack(MutantDog, 3), Pack(Wolf, 2) };

        private static readonly Encounter[] EliteBears = { Pack(MutantBear, 2) };

        private static readonly Encounter BossChapter1 = new Encounter("boss_mutant_bear", MutantBear);

        private static readonly Encounter BossChapter2 = new Encounter("boss_alpha_omega", Alpha, Omega);

        private static readonly Encounter BossChapter3 = new Encounter("boss_wickeline", Wickeline);

        /// <summary>The single boss group of a chapter (chapters past 3 reuse 위클라인).</summary>
        public static Encounter Boss(int chapter) =>
            chapter <= 1 ? BossChapter1 : chapter == 2 ? BossChapter2 : BossChapter3;

        /// <summary>Every group the room may roll. Empty for rooms without combat.</summary>
        public static IReadOnlyList<Encounter> Pool(RoomKind kind, int chapter)
        {
            bool bears = chapter >= BearMinChapter;
            switch (kind)
            {
                case RoomKind.Combat:
                    return bears ? Concat(NormalBase, NormalBears) : NormalBase;
                case RoomKind.Elite:
                    return bears ? Concat(EliteBase, EliteBears) : EliteBase;
                case RoomKind.Boss:
                    return new[] { Boss(chapter) };
                default:
                    return Array.Empty<Encounter>();
            }
        }

        /// <summary>Seeded uniform pick from <see cref="Pool"/>; null for rooms without combat.</summary>
        public static Encounter Pick(RoomKind kind, int chapter, Random rng)
        {
            if (rng == null)
                throw new ArgumentNullException(nameof(rng));
            IReadOnlyList<Encounter> pool = Pool(kind, chapter);
            return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
        }

        /// <summary>Every enemy id any pool references (for content validation).</summary>
        public static IReadOnlyCollection<string> AllEnemyIds()
        {
            var ids = new HashSet<string>();
            foreach (RoomKind kind in new[] { RoomKind.Combat, RoomKind.Elite, RoomKind.Boss })
                for (int chapter = 1; chapter <= 3; chapter++)
                    foreach (Encounter e in Pool(kind, chapter))
                        ids.UnionWith(e.EnemyIds);
            return ids;
        }

        private static Encounter[] Concat(Encounter[] a, Encounter[] b)
        {
            var all = new Encounter[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }
    }
}
