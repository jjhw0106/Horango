using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>지역 (M8): 지역별 맵·짐승 표, 출정 문, 우두머리로 열기, 마을 ↔ 사냥터 왕복(가방·건물 유지), 사냥터에서 저장.</summary>
    public class RegionTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState Village() => GameState.NewGame(Data, IslandGenerator.Generate(Data));

        static Building GateOf(GameState g) => g.Buildings.Values.First(b => b.Type == RegionSystem.Gate);

        static void Kill(GameState g, string species)
        {
            var c = g.Creatures.First(x => x.Def.Species == species);
            while (!c.Dead) g.Combat.HitCreature(c, 9999);
        }

        [Test]
        public void RegionsHaveTheirOwnMapsAndHerds()
        {
            Assert.AreEqual(GameData.VillageId, Data.Regions[0].Id, "첫 줄이 마을");
            Assert.IsEmpty(Data.Validate());
            var v = IslandGenerator.Generate(Data);
            Assert.IsTrue(v.Region.IsVillage);
            Assert.IsFalse(v.Creatures.Any(c => c.Species == "Trex"), "마을엔 티라노가 없음");
            Assert.IsFalse(v.Nodes.Any(n => n.Kind == "rock_dark"), "마을엔 흑요석 바위가 없음 (사냥터에서)");
            foreach (var r in Data.Regions.Skip(1).Where(r => !r.Dungeon))
            {
                var isl = IslandGenerator.Generate(Data, r.Id);
                Assert.AreEqual(r.Size, isl.Field.Size, r.Id);
                foreach (var h in r.Herds) Assert.IsTrue(isl.Creatures.Any(c => c.Species == h.Species), $"{r.Id}: {h.Species}");
                Assert.Greater(isl.Nodes.Count(n => n.Kind == "rock_dark"), 3, $"{r.Id}: 흑요석 바위");
                Assert.Greater(isl.Nodes.Count(n => n.Kind.StartsWith("tree")), 20, $"{r.Id}: 나무");
                Assert.Greater(r.Score, 0, "사냥터엔 권장 점수");
            }
            Assert.IsTrue(IslandGenerator.Generate(Data, "emberpeak").Creatures.Any(c => c.Species == "TyrantKing"));
            Assert.AreEqual(IslandGenerator.Generate(Data, "bonevale").Nodes.Count, IslandGenerator.Generate(Data, "bonevale").Nodes.Count, "시드 고정 — 늘 같은 맵");
        }

        [Test]
        public void GateStandsInVillageAndStays()
        {
            var g = Village();
            var gate = GateOf(g);
            Assert.Less(Vec2.Distance(gate.Center, g.Island.Field.Camp), 9f, "모닥불 곁");
            Assert.IsFalse(g.Construction.Demolish(gate.Id).Ok, "출정 문은 못 옮김");
            g.PlayerPos = g.Island.Field.Camp + new Vec2(20, 20);
            Assert.IsFalse(g.Regions.AtDeparture);
            g.PlayerPos = gate.Center + new Vec2(0, -1.5f);
            Assert.IsTrue(g.Regions.AtDeparture);
        }

        [Test]
        public void BossKillUnlocksNextRegion()
        {
            var g = Village();
            g.PlayerPos = GateOf(g).Center + new Vec2(0, -1.5f);
            Assert.IsFalse(g.Regions.CanTravel("bonevale", out var why));
            StringAssert.Contains("잡으면", why);
            Assert.IsFalse(g.Regions.CanTravel(GameData.VillageId, out _), "지금 여기");
            Kill(g, "AlphaRaptor");
            Assert.IsTrue(g.Bosses.Contains("AlphaRaptor"));
            Assert.IsTrue(g.Regions.CanTravel("bonevale", out why), why);
            Assert.IsFalse(g.Regions.CanTravel("emberpeak", out _), "잿불 산은 화산 트리케라톱스를 잡아야");
            g.PlayerPos = g.Island.Field.Camp + new Vec2(20, 20);
            Assert.IsFalse(g.Regions.CanTravel("bonevale", out why), "출정 문 앞에서만");
        }

        [Test]
        public void RoundTripKeepsBagAndVillage()
        {
            var g = Village();
            var c = g.Island.Field.Camp;
            g.Inventory.Add("workbench", 1);
            var (bx, bz) = g.Map.NearestFree((int)c.X - 3, (int)c.Z - 3);
            g.PlayerPos = new Vec2(bx + 0.5f, bz + 2.2f);
            var placed = g.Construction.Place("workbench", bx, bz, 0);
            Assert.IsTrue(placed.Ok, placed.Message);
            Assert.AreEqual(1, g.Base.Level);
            g.Inventory.Add("stone", 7);
            g.Bosses.Add("AlphaRaptor");
            g.Merc.Get(Data.Mercs[0].Id).Hired = true;
            g.Merc.Get(Data.Mercs[0].Id).Following = true;
            var gate = GateOf(g);
            g.PlayerPos = gate.Center + new Vec2(0, -1.5f);

            SaveData village = null;
            var r = Expedition.Move(g, IslandGenerator.Generate(Data, "bonevale"), ref village);
            Assert.AreEqual("bonevale", r.Region.Id);
            Assert.IsNotNull(village, "마을은 저장 형태로 들고 다님");
            Assert.AreEqual(7, r.Inventory.Count("stone"), "가방은 그대로");
            Assert.IsTrue(r.Bosses.Contains("AlphaRaptor"));
            Assert.AreEqual(1, r.Base.Level, "사냥터에서도 마을 등급");
            Assert.IsTrue(r.Merc.Get(Data.Mercs[0].Id).Following, "용병도 따라옴");
            Assert.IsFalse(r.Buildings.Values.Any(b => b.Type == "workbench"), "마을 건물은 사냥터에 없음");
            Assert.IsTrue(r.Buildings.Values.Any(b => b.Type == "campfire"), "사냥터 화톳불");
            r.Inventory.Add("wood_wall", 1);
            Assert.IsFalse(r.Construction.CanPlace("wood_wall", (int)r.PlayerPos.X + 2, (int)r.PlayerPos.Z, out var why));
            StringAssert.Contains("마을", why);
            Assert.IsTrue(r.Regions.AtDeparture, "도착하면 화톳불 곁");
            r.Inventory.Add("obsidian", 3);

            // 사냥터에서 저장 → 파일은 마을 저장 (다시 켜면 마을)
            var file = SaveData.FromJson(SaveData.From(r).WithWorld(village).ToJson());
            var reload = file.Restore(Data, IslandGenerator.Generate(Data));
            Assert.IsTrue(reload.InVillage);
            Assert.AreEqual(3, reload.Inventory.Count("obsidian"));
            Assert.IsTrue(reload.Buildings.Values.Any(b => b.Type == "workbench"));
            Assert.AreEqual(1, reload.Buildings.Values.Count(b => b.Type == RegionSystem.Gate), "출정 문은 하나");

            Assert.IsTrue(r.Regions.CanTravel(GameData.VillageId, out why), why);
            Assert.IsFalse(r.Regions.CanTravel("emberpeak", out _), "사냥터끼리는 마을을 거쳐서");
            var back = Expedition.Move(r, IslandGenerator.Generate(Data), ref village);
            Assert.IsTrue(back.InVillage);
            Assert.IsNull(village);
            Assert.AreEqual(3, back.Inventory.Count("obsidian"), "주워 온 재료");
            Assert.IsTrue(back.Buildings.Values.Any(b => b.Type == "workbench"), "마을 건물 그대로");
            Assert.Less(Vec2.Distance(back.PlayerPos, gate.Center), 3f, "출정 문 앞으로 돌아옴");
            Assert.AreEqual(1, back.Base.Level);
        }

        [Test]
        public void OldSaveGetsGateAndDropsCreatureTimers()
        {
            var g = Village();
            var s = SaveData.From(g);
            s.Version = 2;
            s.Buildings.RemoveAll(b => b.Type == RegionSystem.Gate);
            s.DeadCreatures.Add(new SaveData.TimerSave { Id = 0, Left = 100 });
            var back = SaveData.FromJson(s.ToJson()).Restore(Data, IslandGenerator.Generate(Data));
            Assert.AreEqual(1, back.Buildings.Values.Count(b => b.Type == RegionSystem.Gate), "옛 저장에도 출정 문");
            Assert.IsFalse(back.Creatures[0].Dead, "M8 전 짐승 번호는 버림");
        }
    }
}
