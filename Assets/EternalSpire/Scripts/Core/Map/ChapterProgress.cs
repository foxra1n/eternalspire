using System;
using System.Collections.Generic;
using System.Linq;

// Ported from DreamRogue2 Routes/ChapterProgress.cs. Gadget points, kiosk, cooking pot and flare removed.
namespace EternalSpire.Map
{
    public sealed class ChapterProgress
    {
        private static readonly IReadOnlyList<int> NoExits = Array.AsReadOnly(new int[0]);
        private readonly HashSet<int> visited = new HashSet<int>();

        public ChapterRoute Route { get; }
        public RouteNode Current { get; private set; }
        public RoomKind CurrentKind => Current.Kind;
        public bool RoomComplete { get; private set; }
        public bool ChapterComplete => CurrentKind == RoomKind.Boss && RoomComplete;
        public IReadOnlyList<int> AvailableExits => RoomComplete && !ChapterComplete ? Current.Exits : NoExits;
        public IEnumerable<int> Visited => visited.OrderBy(id => id);

        public ChapterProgress(ChapterRoute route)
        {
            Route = route ?? throw new ArgumentNullException(nameof(route));
            Current = route.Nodes[0];
            visited.Add(Current.Id);
        }

        public bool HasVisited(int id) => visited.Contains(id);

        /// <summary>Call once after victory or after the room's choice resolves.</summary>
        public bool TryCompleteRoom()
        {
            if (RoomComplete)
                return false;
            RoomComplete = true;
            return true;
        }

        public bool TryEnter(int destinationId)
        {
            if (!AvailableExits.Contains(destinationId))
                return false;

            Current = Route.Nodes[destinationId];
            visited.Add(Current.Id);
            RoomComplete = false;
            return true;
        }

        /// <summary>Rebuild progress from a save (the route itself regenerates from its seed).</summary>
        public static ChapterProgress Restore(ChapterRoute route, int currentId, IEnumerable<int> visitedIds, bool roomComplete)
        {
            var progress = new ChapterProgress(route);
            if (currentId < 0 || currentId >= route.Nodes.Count)
                throw new ArgumentOutOfRangeException(nameof(currentId));
            progress.Current = route.Nodes[currentId];
            if (visitedIds != null)
            {
                foreach (int id in visitedIds)
                    progress.visited.Add(id);
            }
            progress.visited.Add(currentId);
            progress.RoomComplete = roomComplete;
            return progress;
        }
    }
}
