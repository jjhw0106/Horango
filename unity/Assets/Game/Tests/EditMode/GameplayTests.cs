using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    public class GameplayTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState NewGame() => GameState.NewGame(Data, IslandGenerator.Generate());

        static void Give(GameState g, params (string id, int n)[] items)
        {
            foreach (var (id, n) in items) Assert.AreEqual(0, g.Inventory.Add(id, n), id + " 넣기 실패");
        }

        static RecipeDef Recipe(string output) => Data.Recipes.First(r => r.Out == output);

        [Test]
        public void DataTableIsConsistent()
        {
            var errors = Data.Validate();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        /// <summary>처음 맨손에서 시작해 모든 아이템을 얻을 수 있어야 한다 (캐기·사냥·제작으로 닫혀 있는지).</summary>
        [Test]
        public void EveryItemIsObtainableFromBareHands()
        {
            var have = new HashSet<string>();
            int bestAxe = 1, bestPick = 1;
            bool changed = true;
            while (changed)
            {
                changed = false;
                void Add(string id) { if (have.Add(id)) changed = true; }
                foreach (var n in Data.Nodes)
                {
                    int power = n.Tool == ToolType.Axe ? bestAxe : n.Tool == ToolType.Pick ? bestPick : 1;
                    if (power >= n.MinPower) foreach (var d in n.Drops) Add(d.Item);
                }
                // 사냥은 1단계 무기(돌창)를 만들 수 있으면 다 가능하다고 본다 (난이도는 밸런스 문제)
                if (have.Contains("stone_spear") || have.Contains("stone_axe"))
                    foreach (var c in Data.Creatures) foreach (var d in c.Drops) Add(d.Item);
                foreach (var r in Data.Recipes)
                {
                    bool stationOk = r.Station == null || Data.Buildings.Any(b => b.Station == r.Station && have.Contains(b.Id));
                    if (stationOk && r.In.Keys.All(have.Contains)) Add(r.Out);
                }
                foreach (var id in have)
                {
                    var d = Data.Item(id);
                    if (d.Tool == ToolType.Axe) bestAxe = System.Math.Max(bestAxe, d.Power);
                    if (d.Tool == ToolType.Pick) bestPick = System.Math.Max(bestPick, d.Power);
                }
            }
            var missing = Data.Items.Where(i => !have.Contains(i.Id)).Select(i => i.Id).ToList();
            Assert.IsEmpty(missing, "얻을 수 없는 아이템: " + string.Join(", ", missing));
        }

        [Test]
        public void InventoryStacksAndOverflows()
        {
            var inv = new Inventory(Data, 2);
            Assert.AreEqual(0, inv.Add("wood", 70));   // 50 + 20
            Assert.AreEqual(70, inv.Count("wood"));
            Assert.AreEqual(30, inv.Add("wood", 60));  // 남은 칸에 30만 들어감
            Assert.IsTrue(inv.Remove("wood", 75));
            Assert.AreEqual(25, inv.Count("wood"));
            Assert.IsFalse(inv.Remove("wood", 26));
            Assert.AreEqual(1, inv.Add("stone_axe", 2) > 0 ? 1 : 0, "도구는 한 칸에 하나");
        }

        [Test]
        public void GatheringTakesFewerHitsWithBetterTool()
        {
            var g = NewGame();
            var tree = g.Nodes.Values.First(n => n.Def.Kind == "tree_common");
            int hits = 0;
            while (!g.Nodes[tree.Id].Depleted) { Assert.IsTrue(g.Gathering.Gather(tree.Id).Ok); hits++; }
            Assert.AreEqual(tree.Def.Hp, hits, "맨손은 힘 1");
            Assert.GreaterOrEqual(g.Inventory.Count("wood"), 3);
            Assert.AreEqual(0, g.Map.OccupantAt(tree.Spawn.CellX, tree.Spawn.CellZ), "다 벤 자리는 지나갈 수 있음");

            Give(g, ("stone_axe", 1));
            var tree2 = g.Nodes.Values.First(n => n.Def.Kind == "tree_common" && !n.Depleted);
            hits = 0;
            while (!g.Nodes[tree2.Id].Depleted) { g.Gathering.Gather(tree2.Id); hits++; }
            Assert.AreEqual((tree2.Def.Hp + 1) / 2, hits, "돌도끼는 힘 2");

            // 다시 자람
            g.PlayerPos = new Vec2(0.5f, 0.5f);
            g.Clock.Tick((float)tree.Def.Respawn + 1);
            Assert.IsFalse(g.Nodes[tree.Id].Depleted);
            Assert.AreEqual(tree.Id, g.Map.OccupantAt(tree.Spawn.CellX, tree.Spawn.CellZ));
        }

        [Test]
        public void DarkRockNeedsPickaxe()
        {
            var g = NewGame();
            var dark = g.Nodes.Values.FirstOrDefault(n => n.Def.Kind == "rock_dark");
            Assert.IsNotNull(dark, "황무지에 검은 바위가 없음");
            Assert.IsFalse(g.Gathering.Gather(dark.Id).Ok);
            Give(g, ("stone_pickaxe", 1));
            Assert.IsTrue(g.Gathering.Gather(dark.Id).Ok);
        }

        [Test]
        public void CraftingNeedsMaterialsAndStation()
        {
            var g = NewGame();
            Assert.IsFalse(g.Crafting.Craft(Recipe("stone_axe")).Ok, "재료 없음");
            Give(g, ("wood", 20), ("stone", 10), ("fiber", 5), ("flint", 4));
            Assert.IsTrue(g.Crafting.Craft(Recipe("stone_axe")).Ok);
            Assert.AreEqual(1, g.Inventory.Count("stone_axe"));
            Assert.AreEqual(17, g.Inventory.Count("wood"));

            // 돌창은 작업대 옆에서만
            g.PlayerPos = g.Island.Field.Camp + new Vec2(20, 0);
            Assert.IsFalse(g.Crafting.Craft(Recipe("stone_spear")).Ok);
            Assert.IsTrue(g.Crafting.Craft(Recipe("workbench")).Ok);
            var spot = g.Map.NearestFree((int)g.PlayerPos.X + 1, (int)g.PlayerPos.Z);
            Assert.IsTrue(g.Construction.Place("workbench", spot.x, spot.z, 0).Ok);
            Assert.IsTrue(g.Crafting.Craft(Recipe("stone_spear")).Ok);

            // 고기 굽기는 처음 모닥불 옆에서
            Give(g, ("meat_raw", 1));
            g.PlayerPos = g.Island.Field.Camp + new Vec2(1.5f, 0);
            Assert.IsTrue(g.Crafting.Craft(Recipe("meat_cooked")).Ok);
        }

        [Test]
        public void BuildingsBlockAndRefund()
        {
            var g = NewGame();
            Give(g, ("wood_wall", 2));
            var p = g.PlayerPos;
            int x = (int)p.X + 2, z = (int)p.Z;
            var (fx, fz) = g.Map.NearestFree(x, z);
            Assert.IsTrue(g.Construction.Place("wood_wall", fx, fz, 0).Ok);
            Assert.IsTrue(g.Map.IsSolid(fx, fz));
            Assert.IsFalse(g.Construction.Place("wood_wall", fx, fz, 0).Ok, "같은 칸 두 번");
            int px = (int)p.X, pz = (int)p.Z;
            Assert.IsFalse(g.Construction.CanPlace("wood_wall", px, pz, out _), "서 있는 칸");
            var b = g.Construction.BuildingAt(fx, fz);
            Assert.IsTrue(g.Construction.Demolish(b.Id).Ok);
            Assert.AreEqual(2, g.Inventory.Count("wood_wall"));
            Assert.IsFalse(g.Map.IsSolid(fx, fz));
        }

        [Test]
        public void CombatUsesWeaponAndArmor()
        {
            var g = NewGame();
            var raptor = g.Creatures.First(c => c.Def.Species == "Velociraptor");
            Assert.AreEqual(Data.Player.HandDamage, g.Combat.HitCreature(raptor).Damage);
            Give(g, ("stone_spear", 1));
            g.Gear.Equip("stone_spear");
            Assert.AreEqual(12, g.Combat.HitCreature(raptor).Damage);

            float before = g.Hp;
            g.Combat.CreatureHitsPlayer(raptor);
            Assert.AreEqual(before - raptor.Def.Damage, g.Hp, 0.01f, "방어구 없으면 그대로");
            Give(g, ("hide_armor", 1));
            g.Gear.Equip("hide_armor");
            Assert.AreEqual(8, g.Gear.Armor);
            Assert.Less(CombatSystem.ReduceByArmor(raptor.Def.Damage, g.Gear.Armor), raptor.Def.Damage);

            int hits = 0;
            while (!raptor.Dead && hits < 100) { g.Combat.HitCreature(raptor); hits++; }
            Assert.IsTrue(raptor.Dead);
            Assert.GreaterOrEqual(g.Inventory.Count("raptor_fang"), 1, "랩터는 이빨을 준다");
            g.Clock.Tick(raptor.Def.Respawn + 1);
            Assert.IsFalse(raptor.Dead, "다시 나타남");
        }

        [Test]
        public void DyingRevivesAtCampfire()
        {
            var g = NewGame();
            var trex = g.Creatures.First(c => c.Def.Species == "Trex");
            g.PlayerPos = trex.Pos;
            Give(g, ("wood", 7));
            while (!g.Dead) g.Combat.CreatureHitsPlayer(trex);
            g.Combat.Revive();
            Assert.AreEqual(g.MaxHp, g.Hp);
            Assert.Less(Vec2.Distance(g.PlayerPos, g.Island.Field.Camp), 4f, "모닥불 옆에서 일어남");
            Assert.AreEqual(7, g.Inventory.Count("wood"), "가방은 그대로");
        }

        [Test]
        public void SaveAndLoadRestoresEverything()
        {
            var g = NewGame();
            Give(g, ("wood", 33), ("storage_chest", 1), ("stone_spear", 1), ("hide", 2));
            g.Gear.Equip("stone_spear");
            var tree = g.Nodes.Values.First(n => n.Def.Kind == "tree_common");
            while (!g.Nodes[tree.Id].Depleted) g.Gathering.Gather(tree.Id);
            var (cx, cz) = g.Map.NearestFree((int)g.PlayerPos.X + 2, (int)g.PlayerPos.Z);
            Assert.IsTrue(g.Construction.Place("storage_chest", cx, cz, 1).Ok);
            g.Construction.BuildingAt(cx, cz).Storage.Add("hide", 2);
            g.Inventory.Remove("hide", 2);
            var raptor = g.Creatures.First(c => c.Def.Species == "Velociraptor");
            while (!raptor.Dead) g.Combat.HitCreature(raptor);
            g.Clock.Tick(10);

            string json = SaveData.From(g).ToJson();
            var back = SaveData.FromJson(json).Restore(Data, IslandGenerator.Generate());

            Assert.AreEqual(g.Inventory.Count("wood"), back.Inventory.Count("wood"));
            Assert.AreEqual("stone_spear", back.Equipped[EquipSlot.Weapon]);
            Assert.IsTrue(back.Nodes[tree.Id].Depleted);
            Assert.AreEqual(0, back.Map.OccupantAt(tree.Spawn.CellX, tree.Spawn.CellZ));
            var chest = back.Construction.BuildingAt(cx, cz);
            Assert.IsNotNull(chest);
            Assert.AreEqual(1, chest.Rot);
            Assert.AreEqual(2, chest.Storage.Count("hide"));
            Assert.IsTrue(back.Creatures[raptor.Index].Dead);
            Assert.AreEqual(2, back.Buildings.Count, "처음 모닥불 + 상자");
            Assert.AreEqual(g.PlayerPos.X, back.PlayerPos.X, 1e-4f);
        }
    }
}
