using System.Collections.Generic;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    public class IslandTests
    {
        static Island island;
        static Island Get() => island ??= IslandGenerator.Generate();

        [Test]
        public void SameSeedGivesSameIsland()
        {
            var a = IslandGenerator.Generate(7, 80);
            var b = IslandGenerator.Generate(7, 80);
            Assert.AreEqual(a.Nodes.Count, b.Nodes.Count);
            for (int i = 0; i < a.Nodes.Count; i++)
            {
                Assert.AreEqual(a.Nodes[i].Kind, b.Nodes[i].Kind);
                Assert.AreEqual(a.Nodes[i].X, b.Nodes[i].X);
            }
            CollectionAssert.AreEqual(a.Map.Ground, b.Map.Ground);
        }

        [Test]
        public void SpawnIsOnFreeLandAndCampIsClear()
        {
            var isl = Get();
            var s = isl.PlayerSpawn;
            Assert.IsFalse(isl.Map.IsSolidAt(s.X, s.Z), "시작 위치가 막힌 칸");
            int cx = (int)isl.Field.Camp.X, cz = (int)isl.Field.Camp.Z;
            for (int dz = -5; dz <= 5; dz++)
            for (int dx = -5; dx <= 5; dx++)
                Assert.AreEqual(0, isl.Map.OccupantAt(cx + dx, cz + dz), "야영지 안에 나무·바위가 있음");
        }

        [Test]
        public void IslandHasEveryRegionAndEnoughResources()
        {
            var isl = Get();
            var count = new Dictionary<Ground, int>();
            foreach (var g in isl.Map.Ground) count[g] = count.TryGetValue(g, out var n) ? n + 1 : 1;
            foreach (var g in new[] { Ground.Water, Ground.Sand, Ground.Grass, Ground.Forest, Ground.Rock, Ground.Ash, Ground.Dirt })
                Assert.Greater(count.TryGetValue(g, out var n) ? n : 0, 20, $"{g} 지역이 거의 없음");
            int trees = 0, rocks = 0;
            foreach (var node in isl.Nodes) { if (node.Kind.StartsWith("tree")) trees++; else if (node.Kind.StartsWith("rock")) rocks++; }
            Assert.Greater(trees, 90, $"나무가 너무 적음 ({trees})");
            Assert.Greater(rocks, 40, $"바위가 너무 적음 ({rocks})");
        }

        /// <summary>시작 위치에서 걸어서 모든 지역·짐승에게 갈 수 있어야 한다 (섬이 끊겨 있으면 안 됨).</summary>
        [Test]
        public void EveryRegionAndCreatureIsReachable()
        {
            var isl = Get();
            var map = isl.Map;
            var seen = new bool[map.Width * map.Height];
            var q = new Queue<(int, int)>();
            int sx = (int)isl.PlayerSpawn.X, sz = (int)isl.PlayerSpawn.Z;
            q.Enqueue((sx, sz));
            seen[map.Index(sx, sz)] = true;
            while (q.Count > 0)
            {
                var (x, z) = q.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, nz = z + dz;
                    if (!map.IsFree(nx, nz) || seen[map.Index(nx, nz)]) continue;
                    seen[map.Index(nx, nz)] = true;
                    q.Enqueue((nx, nz));
                }
            }
            foreach (var c in isl.Creatures)
                Assert.IsTrue(seen[map.Index((int)c.X, (int)c.Z)], $"{c.Species}에게 갈 수 없음 ({c.X}, {c.Z})");
            foreach (var (name, p) in new[] { ("숲", isl.Field.Forest), ("바위", isl.Field.Rocks), ("황무지", isl.Field.Badlands) })
            {
                var (fx, fz) = map.NearestFree((int)p.X, (int)p.Z);
                Assert.IsTrue(seen[map.Index(fx, fz)], name + " 지역에 갈 수 없음");
            }
        }

        [Test]
        public void MovementStopsAtWaterAndSlidesAlongWalls()
        {
            var isl = Get();
            var map = isl.Map;
            // 시작 위치에서 남쪽으로 계속 걸으면 바다 앞에서 멈춘다
            var p = isl.PlayerSpawn;
            for (int i = 0; i < 2000; i++) p = Movement.Move(map, p, 0, -0.1f);
            Assert.IsFalse(map.IsSolidAt(p.X, p.Z));
            Assert.AreNotEqual(Ground.Water, map.GroundAt((int)p.X, (int)p.Z));
            Assert.Greater(p.Z, 0);
            // 대각선 입력은 길이 1로 줄어든다
            var d = Movement.NormalizeInput(1, 1);
            Assert.AreEqual(1f, d.Length, 1e-4f);
            Assert.AreEqual(0f, Movement.NormalizeInput(0.05f, 0.05f).Length);
        }
    }
}
