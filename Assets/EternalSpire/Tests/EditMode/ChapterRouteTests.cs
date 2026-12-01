using System.Linq;
using EternalSpire.Map;
using EternalSpire.Rng;
using NUnit.Framework;

namespace EternalSpire.Tests
{
    public sealed class ChapterRouteTests
    {
        private static string Fingerprint(ChapterRoute route) =>
            string.Join("|", route.Nodes.Select(n => $"{n.Id}:{n.Stop}:{n.Lane}:{n.Kind}>{string.Join(",", n.Exits)}"));

        [Test]
        public void SameSeedGivesSameRoute([Values(1, 2, 3)] int chapter)
        {
            for (int seed = -50; seed < 50; seed++)
            {
                ChapterRoute a = ChapterRouteGenerator.Generate(chapter, seed);
                ChapterRoute b = ChapterRouteGenerator.Generate(chapter, seed);
                Assert.AreEqual(Fingerprint(a), Fingerprint(b), $"chapter {chapter} seed {seed}");
            }
        }

        [Test]
        public void ExplicitStreamIsDeterministic()
        {
            var r1 = new RngStreams(777);
            var r2 = new RngStreams(777);
            r2.Shuffle.Next(); // consuming another stream must not change the map
            r2.Reward.Next();
            ChapterRoute a = ChapterRouteGenerator.Generate(2, r1.Fork(RngStream.Map, 2), 777);
            ChapterRoute b = ChapterRouteGenerator.Generate(2, r2.Fork(RngStream.Map, 2), 777);
            Assert.AreEqual(Fingerprint(a), Fingerprint(b));
        }

        [Test]
        public void DifferentSeedsProduceVariety()
        {
            int distinct = Enumerable.Range(0, 30)
                .Select(seed => Fingerprint(ChapterRouteGenerator.Generate(1, seed)))
                .Distinct().Count();
            Assert.Greater(distinct, 1);
        }

        [Test]
        public void BossReachableAndStructureValid([Values(1, 2, 3)] int chapter)
        {
            for (int seed = 0; seed < 300; seed++)
            {
                ChapterRoute route = ChapterRouteGenerator.Generate(chapter, seed);
                string ctx = $"chapter {chapter} seed {seed}";

                Assert.AreEqual(ChapterRouteGenerator.StopsFor(chapter), route.Stops, ctx);
                Assert.AreEqual(RoomKind.Start, route.Start.Kind, ctx);
                Assert.AreEqual(RoomKind.Boss, route.Boss.Kind, ctx);
                Assert.AreEqual(route.Stops, route.Boss.Stop, ctx);
                Assert.AreEqual(1, route.Nodes.Count(n => n.Kind == RoomKind.Boss), ctx);
                Assert.IsTrue(ChapterRouteGenerator.BossReachable(route), ctx);

                foreach (RouteNode node in route.Nodes)
                {
                    if (node.Kind != RoomKind.Boss)
                        Assert.IsNotEmpty(node.Exits, $"{ctx} node {node.Id} is a dead end");
                    foreach (int next in node.Exits)
                        Assert.AreEqual(node.Stop + 1, route.Nodes[next].Stop, $"{ctx} link {node.Id}->{next}");
                }

                // Every node is reachable from the start (no orphan rooms).
                var reached = new bool[route.Nodes.Count];
                reached[0] = true;
                foreach (RouteNode node in route.Nodes)
                {
                    if (!reached[node.Id]) continue;
                    foreach (int next in node.Exits) reached[next] = true;
                }
                Assert.IsTrue(reached.All(r => r), $"{ctx} has unreachable nodes");
            }
        }

        [Test]
        public void ProgressWalksToBossAndCompletesChapter()
        {
            ChapterRoute route = ChapterRouteGenerator.Generate(1, 42);
            var progress = new ChapterProgress(route);

            Assert.IsEmpty(progress.AvailableExits, "exits locked until room complete");
            Assert.IsFalse(progress.TryEnter(route.Start.Exits[0]));

            int guard = 0;
            while (!progress.ChapterComplete && guard++ < 50)
            {
                Assert.IsTrue(progress.TryCompleteRoom());
                Assert.IsFalse(progress.TryCompleteRoom(), "completing twice is rejected");
                if (progress.ChapterComplete) break;
                int next = progress.AvailableExits[0];
                Assert.IsTrue(progress.TryEnter(next));
                Assert.IsTrue(progress.HasVisited(next));
            }

            Assert.IsTrue(progress.ChapterComplete);
            Assert.AreEqual(RoomKind.Boss, progress.CurrentKind);
            Assert.IsEmpty(progress.AvailableExits);
        }

        [Test]
        public void ProgressRestoreRoundTrips()
        {
            ChapterRoute route = ChapterRouteGenerator.Generate(2, 9);
            var progress = new ChapterProgress(route);
            progress.TryCompleteRoom();
            progress.TryEnter(progress.AvailableExits[0]);

            ChapterProgress restored = ChapterProgress.Restore(
                ChapterRouteGenerator.Generate(2, 9), progress.Current.Id, progress.Visited, progress.RoomComplete);

            Assert.AreEqual(progress.Current.Id, restored.Current.Id);
            CollectionAssert.AreEqual(progress.Visited.ToList(), restored.Visited.ToList());
            Assert.AreEqual(progress.RoomComplete, restored.RoomComplete);
        }
    }
}
