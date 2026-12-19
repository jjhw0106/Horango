using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>던전 (M10): 들어갈 때마다 다른 방 배치, 방 종류, 전투방 문, 보스 처치 보상, 다시 안 나오는 적, 강화 +4·+5.</summary>
    public class DungeonTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState Enter(int seed) => GameState.NewGame(Data, IslandGenerator.Generate(Data, "barrow", seed));

        [Test]
        public void LayoutChangesBySeedAndHasAllRoomKinds()
        {
            var a = IslandGenerator.Generate(Data, "barrow", 1);
            var b = IslandGenerator.Generate(Data, "barrow", 2);
            Assert.IsNotNull(a.Dungeon);
            Assert.AreEqual(Data.Region("barrow").Rooms + 2, a.Dungeon.Rooms.Count);
            Assert.AreEqual(RoomKind.Entrance, a.Dungeon.Rooms[0].Kind);
            Assert.AreEqual(RoomKind.Boss, a.Dungeon.Rooms.Last().Kind);
            Assert.IsTrue(a.Dungeon.Rooms.Any(r => r.Kind == RoomKind.Treasure));
            Assert.IsTrue(a.Dungeon.Rooms.Any(r => r.Kind == RoomKind.Rest));
            Assert.IsTrue(a.Dungeon.Rooms.Zip(b.Dungeon.Rooms, (x, y) => Vec2.Distance(x.Center, y.Center) > 0.5f).Any(d => d), "시드가 다르면 모양이 다름");
            Assert.AreEqual(1, a.Creatures.Count(c => c.Species == "GraveKing"));
            Assert.IsTrue(a.Creatures.Where(c => c.Species != "GraveKing").All(c => a.Dungeon.Rooms[c.Room].Kind == RoomKind.Battle), "적은 전투방에만");
            Assert.IsEmpty(a.Nodes, "던전엔 캘 것 없음");
            // 방에서 방으로 걸어갈 수 있게 바닥이 이어짐 (방 가운데·통로는 물이 아님)
            foreach (var r in a.Dungeon.Rooms) Assert.AreNotEqual(Ground.Water, a.Map.GroundAt((int)r.Center.X, (int)r.Center.Z));
            Assert.AreEqual(Ground.Water, a.Map.GroundAt(2, 2), "바닥 밖은 어둠");
        }

        [Test]
        public void DoorsOpenWhenRoomCleared()
        {
            var g = Enter(11);
            var L = g.Regions.Layout;
            var battle = L.Rooms.First(r => r.Kind == RoomKind.Battle);
            var doors = g.Buildings.Values.Where(b => b.Type == RegionSystem.Door && b.X == battle.DoorX).ToList();
            Assert.IsNotEmpty(doors, "전투방 출구에 문");
            Assert.IsTrue(doors.All(d => g.Map.OccupantAt(d.X, d.Z) != 0), "문이 길을 막음");
            Assert.IsFalse(g.Construction.Demolish(doors[0].Id).Ok, "던전 문은 못 부숨");
            foreach (var c in g.Creatures.Where(c => c.Spawn.Room == battle.Index)) while (!c.Dead) g.Combat.HitCreature(c, 9999);
            g.Clock.Tick(0.1f);
            Assert.IsFalse(g.Buildings.Values.Any(b => b.Type == RegionSystem.Door && b.X == battle.DoorX), "다 잡으면 열림");
            g.Clock.Tick(500f);
            Assert.IsTrue(g.Creatures.Where(c => c.Spawn.Room == battle.Index).All(c => c.Dead), "던전 적은 다시 안 나옴");
        }

        [Test]
        public void TreasureRestAndBossReward()
        {
            var g = Enter(5);
            var L = g.Regions.Layout;
            var treasure = L.Rooms.First(r => r.Kind == RoomKind.Treasure);
            var chest = g.Buildings.Values.First(b => b.Storage != null && treasure.Contains(b.Center, 1));
            Assert.Greater(chest.Storage.Count("grave_silver") + chest.Storage.Count("rune_stone"), 0, "보물 상자에 던전 재료");
            Assert.IsTrue(g.Buildings.Values.Any(b => b.Type == "campfire" && L.Rooms.First(r => r.Kind == RoomKind.Rest).Contains(b.Center, 1)), "쉼터 화톳불");
            Assert.IsFalse(g.Regions.DungeonCleared);
            var boss = g.Creatures.First(c => c.Def.Species == "GraveKing");
            while (!boss.Dead) g.Combat.HitCreature(boss, 9999);
            Assert.IsTrue(g.Bosses.Contains("GraveKing"));
            g.Clock.Tick(0.1f);
            Assert.IsTrue(g.Regions.DungeonCleared);
            var last = L.Rooms.Last();
            var reward = g.Buildings.Values.First(b => b.Storage != null && last.Contains(b.Center, 1));
            Assert.Greater(reward.Storage.Count("rune_stone"), 2, "보스 보상 룬석");
            g.PlayerPos = g.Buildings.Values.First(b => b.Type == "campfire" && last.Contains(b.Center, 2)).Center + new Vec2(1, 0);
            Assert.IsTrue(g.Regions.CanTravel(GameData.VillageId, out var why), why);
        }

        /// <summary>던전 꾸밈(벽·벽감·횃불)은 화면용 — 걸을 수 있는 칸을 그대로 두고 그 바깥에만 선다.</summary>
        [Test]
        public void DungeonDressingKeepsWalkableCells()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var island = IslandGenerator.Generate(Data, "barrow", seed);
                var plan = Horango.World.DungeonPlan.For(island);
                Assert.IsNotNull(plan);
                var map = island.Map;
                for (int z = 0; z < map.Height; z++)
                for (int x = 0; x < map.Width; x++)
                {
                    bool walk = map.GroundAt(x, z) != Ground.Water;
                    Assert.AreEqual(walk, plan.Walk(x, z), $"시드 {seed} ({x},{z}) 걷는 칸은 규칙 그대로");
                    if (!walk) continue;
                    Assert.IsTrue(plan.Floor(x, z));
                    // 걷는 칸은 가장자리까지 평평한 바닥 (벼랑에 발이 빠지지 않음)
                    foreach (var (fx, fz) in new[] { (0f, 0f), (0.5f, 0.5f), (1f, 1f), (0f, 1f), (1f, 0f) })
                        Assert.AreEqual(Horango.World.DungeonPlan.FloorY, plan.HeightAt(x + fx, z + fz), 1e-4f, $"시드 {seed} ({x},{z}) 바닥 높이");
                }
                Assert.IsNotEmpty(plan.Alcoves, $"시드 {seed} 벽감");
                foreach (var a in plan.Alcoves)
                    for (int i = 0; i < a.Len; i++)
                    {
                        Assert.AreEqual(Ground.Water, map.GroundAt(a.X + i, a.Z), $"시드 {seed} 벽감은 걸을 수 없는 칸에");
                        Assert.IsTrue(plan.Floor(a.X + i, a.Z) && plan.Walk(a.X + i, a.Z - 1), $"시드 {seed} 벽감은 방 북쪽 벽에 붙음");
                    }
                Assert.IsNotEmpty(plan.Torches, $"시드 {seed} 횃불");
                foreach (var t in plan.Torches)
                    Assert.IsTrue(!plan.Floor((int)System.Math.Floor(t.Pos.x - 0.01f), (int)t.Pos.z) && plan.Walk((int)System.Math.Floor(t.Pos.x - 0.01f), (int)t.Pos.z - 1),
                        $"시드 {seed} 횃불은 북쪽 벽면에 ({t.Pos.x},{t.Pos.z})");
                Assert.AreEqual(Horango.World.DungeonPlan.VoidY, plan.HeightAt(2.5f, 2.5f), 1e-4f, "바닥 밖은 어둠");
            }
        }

        [Test]
        public void UpgradeFourAndFiveNeedDungeonStones()
        {
            Assert.AreEqual(5, Data.Upgrade.MaxLevel);
            Assert.IsTrue(Data.Upgrade.Levels[3].In.ContainsKey("rune_stone"));
            Assert.IsTrue(Data.Upgrade.Levels[4].In.ContainsKey("rune_stone"));
            Assert.IsTrue(Data.Creatures.Where(c => c.Drops.Any(d => d.Item == "rune_stone")).All(c => c.Species.Contains("Draugr") || c.Species == "GraveKing"), "룬석은 던전 적만");
        }
    }
}
