using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Rng;

// Ported from DreamRogue2 Routes/ChapterRoute.cs. Flare-elite plumbing removed; the RNG is passed in explicitly.
namespace EternalSpire.Map
{
    public enum RoomKind
    {
        Start, Combat, Elite, Rest, Shop, Event, Boss
    }

    public sealed class RouteNode
    {
        public int Id { get; }
        public int Stop { get; }
        public int Lane { get; }
        public RoomKind Kind { get; }
        public IReadOnlyList<int> Exits { get; }

        internal RouteNode(int id, int stop, int lane, RoomKind kind, List<int> exits)
        {
            Id = id;
            Stop = stop;
            Lane = lane;
            Kind = kind;
            Exits = exits.AsReadOnly();
        }
    }

    public sealed class ChapterRoute
    {
        public int Chapter { get; }
        public int Seed { get; }
        public int Stops { get; }
        public IReadOnlyList<RouteNode> Nodes { get; }
        public RouteNode Start => Nodes[0];
        public RouteNode Boss => Nodes[Nodes.Count - 1];

        internal ChapterRoute(int chapter, int seed, int stops, RouteNode[] nodes)
        {
            Chapter = chapter;
            Seed = seed;
            Stops = stops;
            Nodes = Array.AsReadOnly(nodes);
        }
    }

    public static class ChapterRouteGenerator
    {
        public const int MinChapter = 1;
        public const int MaxChapter = 3;
        private const int MaxAttempts = 4096;

        public static int StopsFor(int chapter) => chapter == 1 ? 7 : 9;

        /// <summary>Same chapter + seed always gives the same route.</summary>
        public static ChapterRoute Generate(int chapter, int seed)
        {
            return Generate(chapter, new SeededRandom((ulong)(uint)seed), seed);
        }

        /// <summary>Generates from an explicit stream (e.g. RngStreams.Fork(RngStream.Map, chapter)).</summary>
        public static ChapterRoute Generate(int chapter, Random random, int seedLabel)
        {
            if (chapter < MinChapter || chapter > MaxChapter)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            int stops = StopsFor(chapter);
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                ChapterRoute route = TryBuild(chapter, seedLabel, stops, random);
                if (route != null)
                    return route;
            }

            throw new InvalidOperationException($"Could not generate a route for chapter {chapter}, seed {seedLabel}.");
        }

        private static ChapterRoute TryBuild(int chapter, int seed, int stops, Random random)
        {
            var rows = new int[stops][];
            int nodeCount = 0;
            for (int row = 0; row < stops; row++)
            {
                int width = row == 0 || row == stops - 1 ? 1 : random.Next(2, 4);
                rows[row] = Enumerable.Range(nodeCount, width).ToArray();
                nodeCount += width;
            }

            var exits = new List<int>[nodeCount];
            for (int node = 0; node < nodeCount; node++)
                exits[node] = new List<int>();
            for (int row = 1; row < stops; row++)
                Connect(rows[row - 1], rows[row], exits, random);

            var rooms = Enumerable.Repeat(RoomKind.Combat, nodeCount).ToArray();
            rooms[0] = RoomKind.Start;
            rooms[nodeCount - 1] = RoomKind.Boss;
            rooms[Pick(rows[random.Next(stops - 3, stops - 1)], random)] = RoomKind.Elite;

            int[] middleRestCandidates = rows[random.Next(3, 5)]
                .Where(id => rooms[id] == RoomKind.Combat).ToArray();
            if (middleRestCandidates.Length == 0)
                return null;
            int middleRest = Pick(middleRestCandidates, random);
            rooms[middleRest] = RoomKind.Rest;

            if (chapter > 1)
            {
                int[] lateRestCandidates = rows[random.Next(6, 8)]
                    .Where(id => rooms[id] == RoomKind.Combat).ToArray();
                if (lateRestCandidates.Length == 0)
                    return null;
                int lateRest = Pick(lateRestCandidates, random);
                rooms[lateRest] = RoomKind.Rest;
                if (!CanReach(exits, middleRest, lateRest, _ => false))
                    return null;
            }

            int[] shopCandidates = rows.Skip(2).Take(stops - 3).SelectMany(row => row)
                .Where(id => rooms[id] == RoomKind.Combat).ToArray();
            if (shopCandidates.Length == 0)
                return null;
            rooms[Pick(shopCandidates, random)] = RoomKind.Shop;

            int[] eventCandidates = rows[2].Concat(rows[3])
                .Where(id => rooms[id] == RoomKind.Combat)
                .ToArray();
            if (eventCandidates.Length == 0)
                return null;
            int eventId = Pick(eventCandidates, random);
            rooms[eventId] = RoomKind.Event;

            int boss = nodeCount - 1;
            // Shop/event and the elite must each be avoidable, and no node may force the player into a rest.
            if (!CanReach(exits, 0, boss, id => rooms[id] == RoomKind.Shop || id == eventId) ||
                !CanReach(exits, 0, boss, id => rooms[id] == RoomKind.Elite) ||
                exits.Any(links => links.Count == 1 && rooms[links[0]] == RoomKind.Rest))
                return null;

            // Later chapters: every path must pass at least one node that offers an optional rest.
            if (chapter > 1 && CanReach(exits, 0, boss, id => OffersRest(exits[id], rooms)))
                return null;

            var nodes = new RouteNode[nodeCount];
            for (int row = 0; row < rows.Length; row++)
            {
                for (int lane = 0; lane < rows[row].Length; lane++)
                {
                    int id = rows[row][lane];
                    nodes[id] = new RouteNode(id, row + 1, lane, rooms[id], exits[id]);
                }
            }

            return new ChapterRoute(chapter, seed, stops, nodes);
        }

        private static void Connect(int[] from, int[] to, List<int>[] exits, Random random)
        {
            // Walk through the lanes in order so every node connects and no two links cross.
            int source = 0;
            int target = 0;
            while (true)
            {
                exits[from[source]].Add(to[target]);
                bool canAdvanceSource = source + 1 < from.Length;
                bool canAdvanceTarget = target + 1 < to.Length;
                if (!canAdvanceSource && !canAdvanceTarget)
                    return;

                if (!canAdvanceTarget)
                {
                    source++;
                    continue;
                }

                if (!canAdvanceSource)
                {
                    target++;
                    continue;
                }

                int step = random.Next(3);
                if (step != 1)
                    source++;
                if (step != 0)
                    target++;
            }
        }

        private static int Pick(int[] candidates, Random random)
        {
            return candidates[random.Next(candidates.Length)];
        }

        private static bool OffersRest(List<int> exits, RoomKind[] rooms)
        {
            return exits.Any(id => rooms[id] == RoomKind.Rest) &&
                exits.Any(id => rooms[id] != RoomKind.Rest);
        }

        /// <summary>Ids only grow along links, so one backward sweep finds reachability.</summary>
        private static bool CanReach(IReadOnlyList<IReadOnlyList<int>> exits, int start, int destination, Func<int, bool> skip)
        {
            var reachable = new bool[exits.Count];
            for (int id = destination; id >= start; id--)
            {
                if (skip(id))
                    continue;
                reachable[id] = id == destination || exits[id].Any(next => reachable[next]);
            }

            return reachable[start];
        }

        private static bool CanReach(List<int>[] exits, int start, int destination, Func<int, bool> skip)
        {
            return CanReach(exits.Select(e => (IReadOnlyList<int>)e).ToArray(), start, destination, skip);
        }

        /// <summary>True when the boss can be reached from the start by following exits.</summary>
        public static bool BossReachable(ChapterRoute route)
        {
            if (route == null)
                throw new ArgumentNullException(nameof(route));
            IReadOnlyList<int>[] exits = route.Nodes.Select(n => n.Exits).ToArray();
            return CanReach(exits, route.Start.Id, route.Boss.Id, _ => false);
        }
    }
}
