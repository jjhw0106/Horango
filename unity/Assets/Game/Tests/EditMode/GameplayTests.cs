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
                    foreach (var c in Data.Creatures) foreach (var d in c.Drops)
                            if (d.Item == GameData.AnySkill) foreach (var k in Data.GearSkills) Add(k.Id); else Add(d.Item);
                // 던전 상자 (사냥이 되면 들어갈 수 있다고 봄) — rune_any 는 룬 전부
                if (have.Contains("stone_spear") || have.Contains("stone_axe"))
                    foreach (var rg in Data.Regions)
                        foreach (var d in rg.Treasure.Concat(rg.BossReward))
                            if (d.Item == GameData.AnyRune) foreach (var rn in Data.Runes) Add(rn.Id);
                            else if (d.Item == GameData.AnySkill) foreach (var k in Data.GearSkills) Add(k.Id);
                            else Add(d.Item);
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
            var missing = Data.Items.Where(i => !have.Contains(i.Id) && i.Id != RegionSystem.Gate && i.Id != RegionSystem.Door).Select(i => i.Id).ToList();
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

        static int HitsToFell(GameState g, NodeState node)
        {
            int hits = 0;
            while (!g.Nodes[node.Id].Depleted && hits < 1000) { Assert.IsTrue(g.Gathering.Gather(node.Id).Ok); hits++; }
            return hits;
        }

        [Test]
        public void GatheringTakesFewerHitsWithBetterTool()
        {
            var g = NewGame();
            var tree = g.Nodes.Values.First(n => n.Def.Kind == "tree_common");
            int hand = Data.Player.HandDamage;
            Assert.AreEqual((tree.Def.Hp + hand - 1) / hand, HitsToFell(g, tree), "맨손은 맨손 피해");
            Assert.GreaterOrEqual(g.Inventory.Count("wood"), 3);
            Assert.AreEqual(0, g.Map.OccupantAt(tree.Spawn.CellX, tree.Spawn.CellZ), "다 벤 자리는 지나갈 수 있음");

            // 도끼가 가방에만 있으면 아직 맨손
            Give(g, ("stone_axe", 1));
            var tree2 = g.Nodes.Values.First(n => n.Def.Kind == "tree_common" && !n.Depleted);
            Assert.AreEqual(hand, g.Gathering.Gather(tree2.Id).Damage, "가방에만 있는 도구는 안 씀");
            // 생산도구 칸에 끼우면 공격력 × 4
            Assert.IsTrue(g.Gear.Use("stone_axe").Ok);
            int axe = (int)System.Math.Round(Data.Item("stone_axe").Damage * Data.Player.ToolBonus);
            var tree3 = g.Nodes.Values.First(n => n.Def.Kind == "tree_twisted" && !n.Depleted);
            var hit = g.Gathering.Gather(tree3.Id);
            Assert.AreEqual(axe, hit.Damage, "도끼 공격력 × 4");
            Assert.IsTrue(hit.Bonus);
            Assert.AreEqual((tree3.Def.Hp + axe - 1) / axe, 1 + HitsToFell(g, tree3));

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
            Assert.IsFalse(g.Gathering.Gather(dark.Id).Ok, "가방에만 있으면 못 캠");
            g.Gear.EquipTool("stone_pickaxe");
            Assert.IsTrue(g.Gathering.Gather(dark.Id).Ok);
        }

        /// <summary>w7: 생산도구 칸 — 종류별 한 칸, 바꿔 끼우면 옛 것은 가방으로, 무기는 채집에 안 씀, 빼면 맨손.</summary>
        [Test]
        public void ToolSlotsSwapAndOnlyMatchingToolGetsBonus()
        {
            var g = NewGame();
            CollectionAssert.AreEqual(new[] { ToolType.Axe, ToolType.Pick, ToolType.Shovel, ToolType.Rod }, Data.ToolSlots.Select(t => t.Tool).ToArray(), "칸 순서: 도끼·곡괭이·삽·낚싯대");
            Give(g, ("stone_axe", 1), ("obsidian_axe", 1), ("stone_spear", 1), ("stone_pickaxe", 1));
            Assert.IsTrue(g.Gear.Equip("stone_spear").Ok);
            var rock = g.Nodes.Values.First(n => n.Def.Kind == "rock");
            Assert.AreEqual(Data.Player.HandDamage, g.Gathering.Gather(rock.Id).Damage, "무기(돌창)는 채집에 안 씀 — 곡괭이 없으면 맨손");

            Assert.IsTrue(g.Gear.Use("stone_axe").Ok);
            Assert.IsTrue(g.Gear.Use("obsidian_axe").Ok);
            Assert.AreEqual("obsidian_axe", g.Tools[ToolType.Axe]);
            Assert.AreEqual(1, g.Inventory.Count("stone_axe"), "바꿔 끼운 돌도끼는 가방으로");
            Assert.AreEqual("stone_spear", g.Equipped[EquipSlot.Weapon], "무기 칸은 그대로");
            Assert.AreEqual(Data.Item("stone_spear").Damage, g.Gear.AttackDamage, "공룡 공격은 무기 그대로");

            var tree = g.Nodes.Values.First(n => n.Def.Kind == "tree_pine");
            Assert.AreEqual(1, HitsToFell(g, tree), "흑요석 도끼는 소나무도 한 번에");

            Assert.IsTrue(g.Gear.UnequipTool(ToolType.Axe).Ok);
            Assert.IsFalse(g.Tools.ContainsKey(ToolType.Axe));
            Assert.AreEqual(1, g.Inventory.Count("obsidian_axe"));
            Assert.IsFalse(g.Gear.UnequipTool(ToolType.Shovel).Ok, "빈 칸");
        }

        /// <summary>w1: 모두 넣기 — 장착 안 한 장비까지 전부, 같은 종류는 상자 칸에 합쳐짐, 넘치면 남음, 끼운 것은 그대로.</summary>
        [Test]
        public void DepositAllMovesEverythingAndMerges()
        {
            var g = NewGame();
            var chest = new Inventory(Data, 12);
            chest.Add("stone", 5);
            Give(g, ("stone", 30), ("wood", 12), ("stone_spear", 1), ("hide_armor", 1), ("stone_hammer", 1), ("stone_axe", 1));
            g.Gear.Equip("stone_hammer");
            g.Gear.EquipTool("stone_axe");
            int moved = g.Inventory.MoveAllTo(chest);
            Assert.AreEqual(30 + 12 + 1 + 1, moved);
            Assert.IsFalse(g.Inventory.All().Any(), "가방이 비었음");
            Assert.AreEqual(35, chest.Count("stone"));
            Assert.AreEqual(1, chest.Slots.Count(s => s != null && s.Id == "stone"), "돌은 상자에 있던 칸에 합쳐짐");
            Assert.AreEqual(1, chest.Count("stone_spear"));
            Assert.AreEqual(1, chest.Count("hide_armor"), "장착 안 한 방어구도 옮김");
            Assert.AreEqual("stone_hammer", g.Equipped[EquipSlot.Weapon], "끼고 있는 무기는 그대로");
            Assert.AreEqual("stone_axe", g.Tools[ToolType.Axe], "생산도구 칸도 그대로");

            // 넘치면 남는다
            var small = new Inventory(Data, 1);
            Give(g, ("wood", 60));
            Assert.AreEqual(50, g.Inventory.MoveAllTo(small));
            Assert.AreEqual(10, g.Inventory.Count("wood"));
        }

        /// <summary>w3: 정렬 — 같은 종류 합치고 장비 → 재료 → 식량 순, 탭은 그 종류만.</summary>
        [Test]
        public void SortGroupsByTabAndTabsFilter()
        {
            var inv = new Inventory(Data, 8);
            inv.Slots[0] = new ItemStack("berry", 3);
            inv.Slots[2] = new ItemStack("wood", 7);
            inv.Slots[3] = new ItemStack("stone_spear", 1);
            inv.Slots[5] = new ItemStack("wood", 9);
            inv.Slots[6] = new ItemStack("hide_armor", 1);
            inv.Slots[7] = new ItemStack("campfire", 1);
            Assert.AreEqual(2, inv.SlotsIn(ItemTab.Gear).Count);
            Assert.AreEqual(new List<int> { 0 }, inv.SlotsIn(ItemTab.Food));
            Assert.AreEqual(8, inv.SlotsIn(ItemTab.All).Count, "전체 탭은 빈 칸까지");
            inv.Sort();
            var order = inv.Slots.Select(s => s?.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "stone_spear", "hide_armor", "wood", "campfire", "berry", null, null, null }, order);
            Assert.AreEqual(16, inv.Slots[2].Count, "나무 두 칸이 합쳐짐");
            Assert.AreEqual(ItemTab.Material, Data.Item("campfire").Tab, "건물은 재료 탭");
            Assert.AreEqual(ItemTab.Gear, Data.Item("stone_axe").Tab, "도구는 장비 탭");
        }

        [Test]
        public void CraftingNeedsMaterialsAndStation()
        {
            var g = NewGame();
            Assert.IsFalse(g.Crafting.Craft(Recipe("stone_axe")).Ok, "재료 없음");
            Give(g, ("wood", 20), ("stone", 10), ("fiber", 5), ("flint", 4));
            Assert.IsTrue(g.Crafting.Craft(Recipe("stone_axe")).Ok);
            Assert.AreEqual("stone_axe", g.Tools[ToolType.Axe], "만든 도구는 빈 생산도구 칸에 바로 끼움");
            Assert.AreEqual(17, g.Inventory.Count("wood"));
            Assert.IsTrue(g.Crafting.Craft(Recipe("stone_axe")).Ok);
            Assert.AreEqual(1, g.Inventory.Count("stone_axe"), "칸이 차 있으면 가방으로");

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
            AssertRolled(Data.Player.HandDamage, g.Combat.HitCreature(raptor));
            Give(g, ("stone_spear", 1));
            g.Gear.Equip("stone_spear");
            AssertRolled(12, g.Combat.HitCreature(raptor));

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
            Assert.GreaterOrEqual(g.Inventory.Count("fang"), 1, "랩터는 이빨을 준다");
            g.Clock.Tick(raptor.Def.Respawn + 1);
            Assert.IsFalse(raptor.Dead, "다시 나타남");
        }

        /// <summary>피해가 무기 공격력 ± 흔들림 범위 안인지 (치명타면 배율까지).</summary>
        static void AssertRolled(int baseDamage, ActionResult r)
        {
            var p = Data.Player;
            double mul = r.Crit ? p.CritMultiplier : 1;
            int lo = System.Math.Max(1, (int)System.Math.Floor(baseDamage * (1 - p.DamageSpread) * mul));
            int hi = (int)System.Math.Ceiling(baseDamage * (1 + p.DamageSpread) * mul);
            Assert.That(r.Damage, Is.InRange(lo, hi), $"피해 {r.Damage} (기본 {baseDamage}, 치명타 {r.Crit})");
        }

        /// <summary>w4: 피해는 ±20% 안에서 흔들리고, 10% 안팎으로 치명타(×1.5)가 터진다.</summary>
        [Test]
        public void AttackDamageVariesAndSometimesCrits()
        {
            var g = NewGame();
            Give(g, ("stone_spear", 1));
            g.Gear.Equip("stone_spear");
            var trex = g.Creatures.First(c => c.Def.Species == "Trex");
            const int n = 2000;
            int crits = 0;
            var normal = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                trex.Hp = 1_000_000;
                var r = g.Combat.HitCreature(trex);
                AssertRolled(12, r);
                if (r.Crit) crits++; else normal.Add(r.Damage);
            }
            Assert.That(crits / (double)n, Is.InRange(0.07, 0.13), "치명타 비율이 약 10%");
            Assert.GreaterOrEqual(normal.Count, 4, "피해가 한 값으로 고정되지 않음 (10~14)");
        }

        /// <summary>w4: 무기마다 사거리 — 창은 길고 단검은 짧다. 맨손은 손 거리.</summary>
        [Test]
        public void WeaponsHaveDifferentReach()
        {
            var g = NewGame();
            Assert.AreEqual(Data.Player.ReachRange, g.Gear.AttackRange, 1e-4f);
            Give(g, ("stone_spear", 1), ("stone_sword", 1));
            g.Gear.Equip("stone_spear");
            float spear = g.Gear.AttackRange;
            g.Gear.Equip("stone_sword");
            float sword = g.Gear.AttackRange;
            Assert.Greater(spear, Data.Player.ReachRange, "창은 손보다 멀리");
            Assert.Less(sword, spear, "검은 창보다 가까이");
        }

        /// <summary>w6: 구르기 — 기력 25, 0.6초 쿨타임, 잠깐 무적(공룡에게 안 맞음), 기력이 모자라면 못 구름, 안 쓰면 1초 뒤부터 참. (달리기는 기력 안 씀)</summary>
        [Test]
        public void RollCostsStaminaAndDodges()
        {
            var g = NewGame();
            var p = Data.Player;
            var trex = g.Creatures.First(c => c.Def.Species == "Trex");
            Assert.AreEqual(p.MaxStamina, g.Stamina.Value);
            Assert.IsTrue(g.Stamina.TryRoll());
            Assert.AreEqual(p.MaxStamina - p.RollCost, g.Stamina.Value, 1e-3f);
            Assert.IsFalse(g.Stamina.TryRoll(), "쿨타임 중");
            float hp = g.Hp;
            int dodged = 0;
            g.PlayerDodged += () => dodged++;
            Assert.AreEqual(0, g.Combat.CreatureHitsPlayer(trex), "구르는 중엔 안 맞음");
            Assert.AreEqual(hp, g.Hp);
            Assert.AreEqual(1, dodged);
            g.Clock.Tick(p.RollInvulnerable + 0.05f);
            Assert.IsFalse(g.Stamina.Invulnerable);
            Assert.Greater(g.Combat.CreatureHitsPlayer(trex), 0, "무적이 끝나면 맞음");

            // 쿨타임이 지나면 다시 구르기, 기력이 모자라면 못 구름
            g.Hp = g.MaxHp;
            g.Clock.Tick(p.RollCooldown);
            g.Stamina.Value = p.RollCost - 1;
            Assert.IsFalse(g.Stamina.TryRoll(), "기력 부족");

            // 다시 차기: 마지막으로 쓴(구른) 뒤 StaminaDelay 가 지나야
            g.Stamina.Value = p.RollCost + 5;
            Assert.IsTrue(g.Stamina.TryRoll());       // 방금 씀
            float before = g.Stamina.Value;
            g.Clock.Tick(p.StaminaDelay * 0.5f);
            Assert.AreEqual(before, g.Stamina.Value, 1e-3f, "쓰고 바로는 안 참");
            g.Clock.Tick(p.StaminaDelay);
            Assert.Greater(g.Stamina.Value, before, "잠깐 쉬면 참");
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
            Give(g, ("wood", 33), ("storage_chest", 1), ("stone_spear", 1), ("hide", 2), ("stone_pickaxe", 1));
            g.Gear.Equip("stone_spear");
            g.Gear.EquipTool("stone_pickaxe");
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
            Assert.AreEqual("stone_pickaxe", back.Tools[ToolType.Pick]);
            Assert.IsTrue(back.Nodes[tree.Id].Depleted);
            Assert.AreEqual(0, back.Map.OccupantAt(tree.Spawn.CellX, tree.Spawn.CellZ));
            var chest = back.Construction.BuildingAt(cx, cz);
            Assert.IsNotNull(chest);
            Assert.AreEqual(1, chest.Rot);
            Assert.AreEqual(2, chest.Storage.Count("hide"));
            Assert.IsTrue(back.Creatures[raptor.Index].Dead);
            Assert.AreEqual(3, back.Buildings.Count, "처음 모닥불 + 출정 문 + 상자");
            Assert.AreEqual(g.PlayerPos.X, back.PlayerPos.X, 1e-4f);
        }

        /// <summary>w5: 활은 한 발에 화살 하나, 화살이 없으면 못 쏨, 쏜 뒤 쿨타임 — 쏜 순간의 공격력으로 맞는다.</summary>
        [Test]
        public void BowUsesArrowsAndCooldown()
        {
            var g = NewGame();
            Give(g, ("wood_bow", 1), ("arrow", 2), ("stone_spear", 1));
            Assert.IsFalse(g.Ranged.Equipped, "맨손은 원거리가 아님");
            g.Gear.Equip("wood_bow");
            var bow = Data.Item("wood_bow");
            Assert.IsTrue(g.Ranged.Equipped);
            Assert.AreEqual(bow.Range, g.Gear.AttackRange, 1e-4f, "사거리 = 활 사거리");
            Assert.AreEqual(2, g.Ranged.AmmoLeft);

            Assert.IsTrue(g.Ranged.TryFire(out var shot));
            Assert.AreEqual(1, g.Inventory.Count("arrow"), "화살 하나 씀");
            Assert.AreEqual(bow.Damage, shot.Damage);
            Assert.IsFalse(shot.Magic);
            Assert.IsFalse(g.Ranged.TryFire(out _), "쿨타임 동안 못 쏨");
            Assert.AreEqual("", g.Ranged.WhyNot(), "쿨타임은 알림 없이 기다림");
            g.Clock.Tick(bow.Cooldown + 0.01f);
            Assert.IsTrue(g.Ranged.TryFire(out _));
            g.Clock.Tick(bow.Cooldown + 0.01f);
            Assert.AreEqual(0, g.Inventory.Count("arrow"));
            Assert.IsFalse(g.Ranged.TryFire(out _), "화살이 없으면 못 쏨");
            StringAssert.Contains("화살", g.Ranged.WhyNot());

            // 날아가는 동안 창으로 바꿔 들어도 쏜 순간의 공격력(8)으로 맞음
            g.Gear.Equip("stone_spear");
            var raptor = g.Creatures.First(c => c.Def.Species == "Velociraptor");
            AssertRolled(bow.Damage, g.Combat.HitCreature(raptor, shot.Damage));
            Assert.IsFalse(g.Ranged.Equipped);
        }

        /// <summary>w5: 마법 지팡이는 마나를 쓰고, 마나가 모자라면 못 쏘고, 마나는 천천히 찬다. 쓰러졌다 일어나면 가득.</summary>
        [Test]
        public void StaffUsesManaThatRegenerates()
        {
            var g = NewGame();
            Give(g, ("amber_staff", 1));
            g.Gear.Equip("amber_staff");
            var staff = Data.Item("amber_staff");
            Assert.AreEqual(Data.Player.MaxMana, g.Ranged.Mana);
            int shots = 0;
            while (shots < 100)
            {
                if (!g.Ranged.TryFire(out var shot)) break;
                Assert.IsTrue(shot.Magic);
                shots++;
                float m = g.Ranged.Mana;
                g.Clock.Tick(staff.Cooldown + 0.01f);   // 쿨타임만 넘기고
                g.Ranged.Mana = m;                       // 그동안 찬 마나는 빼고 셈
            }
            Assert.AreEqual((int)(Data.Player.MaxMana / staff.Mana), shots, "마나 100 / 20 = 5발");
            StringAssert.Contains("마나", g.Ranged.WhyNot());
            float m0 = g.Ranged.Mana;
            g.Clock.Tick(1f);
            Assert.AreEqual(m0 + Data.Player.ManaRegen, g.Ranged.Mana, 1e-3f, "초당 ManaRegen 만큼 참");
            g.Clock.Tick(1000f);
            Assert.AreEqual(Data.Player.MaxMana, g.Ranged.Mana, "가득 차면 멈춤");
            g.Ranged.Mana = 0;
            g.Hp = 1;
            g.Combat.CreatureHitsPlayer(g.Creatures.First(c => c.Def.Species == "Trex"));
            Assert.IsTrue(g.Dead);
            g.Combat.Revive();
            Assert.AreEqual(Data.Player.MaxMana, g.Ranged.Mana, "부활하면 마나 가득");
        }

        /// <summary>
        /// w13: 퀵슬롯 — 칸엔 id 만(바로가기). 먹을 것 = 하나 먹기(0개면 칸은 남고 실패), 무기 = 바꿔 들기(전 무기는 가방으로).
        /// 같은 칸에 먹을 것·무기를 번갈아 넣어도 꼬이지 않고, 아이템 수가 늘거나 줄지 않는다.
        /// </summary>
        [Test]
        public void QuickbarEatsAndSwapsWithoutDuplicating()
        {
            var g = NewGame();
            Give(g, ("berry", 2), ("stone_spear", 1), ("wood_bow", 1), ("wood", 5));
            Assert.IsFalse(g.Quick.Assign(0, "wood").Ok, "재료는 못 넣음");
            Assert.IsTrue(g.Quick.Assign(0, "berry").Ok);
            Assert.IsTrue(g.Quick.Assign(1, "stone_spear").Ok);
            Assert.IsTrue(g.Quick.Assign(2, "wood_bow").Ok);
            Assert.IsTrue(g.Quick.Assign(3, "berry").Ok, "같은 것을 다른 칸에 넣으면");
            Assert.IsNull(g.Quick.IdAt(0), "예전 칸은 비워짐 (한 종류는 한 칸)");

            // 무기 바꿔 들기
            Assert.IsTrue(g.Quick.Use(1).Ok);
            Assert.AreEqual("stone_spear", g.Equipped[EquipSlot.Weapon]);
            Assert.IsTrue(g.Quick.IsHeld(1));
            Assert.AreEqual(1, g.Quick.CountAt(1), "손에 든 것도 1개로 보임");
            Assert.IsFalse(g.Quick.Use(1).Ok, "이미 든 무기는 그대로");
            Assert.IsTrue(g.Quick.Use(2).Ok);
            Assert.AreEqual("wood_bow", g.Equipped[EquipSlot.Weapon]);
            Assert.AreEqual(1, g.Inventory.Count("stone_spear"), "전 무기는 가방으로");
            Assert.AreEqual(0, g.Inventory.Count("wood_bow"));

            // 먹기 — 다 먹으면 칸은 남고 실패만
            g.Hp = 50;
            Assert.IsTrue(g.Quick.Use(3).Ok);
            Assert.AreEqual(50 + Data.Item("berry").Heal, g.Hp, 1e-3f);
            Assert.IsTrue(g.Quick.Use(3).Ok);
            Assert.AreEqual(0, g.Inventory.Count("berry"));
            Assert.IsFalse(g.Quick.Use(3).Ok, "0개면 못 먹음");
            Assert.AreEqual("berry", g.Quick.IdAt(3), "칸은 남음 (다시 따면 바로 씀)");
            Assert.AreEqual(0, g.Quick.CountAt(3));

            // 같은 칸에 무기 ↔ 먹을 것을 번갈아: 그때그때 종류로 판단
            Give(g, ("meat_cooked", 1));
            Assert.IsTrue(g.Quick.Assign(3, "stone_spear").Ok);
            Assert.IsNull(g.Quick.IdAt(1), "창은 3번 칸으로 옮겨감");
            Assert.IsTrue(g.Quick.Use(3).Ok);
            Assert.AreEqual("stone_spear", g.Equipped[EquipSlot.Weapon]);
            Assert.IsTrue(g.Quick.Assign(3, "meat_cooked").Ok);
            Assert.IsTrue(g.Quick.Use(3).Ok);
            Assert.AreEqual(0, g.Inventory.Count("meat_cooked"));
            Assert.AreEqual("stone_spear", g.Equipped[EquipSlot.Weapon], "먹어도 든 무기는 그대로");
            int weapons = g.Inventory.Count("stone_spear") + g.Inventory.Count("wood_bow") + 1;
            Assert.AreEqual(2, weapons, "무기 수는 처음 그대로 (복제·사라짐 없음)");

            // 맞바꾸기·비우기
            g.Quick.Swap(2, 5);
            Assert.AreEqual("wood_bow", g.Quick.IdAt(5));
            g.Quick.Clear(5);
            Assert.IsNull(g.Quick.IdAt(5));
        }

        [Test]
        public void QuickbarIsSaved()
        {
            var g = NewGame();
            Give(g, ("berry", 1), ("stone_spear", 1));
            g.Quick.Assign(0, "berry");
            g.Quick.Assign(7, "stone_spear");
            var back = SaveData.FromJson(SaveData.From(g).ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.AreEqual("berry", back.Quickbar[0]);
            Assert.AreEqual("stone_spear", back.Quickbar[7]);
            Assert.IsNull(back.Quickbar[3]);

            var old = SaveData.From(NewGame());
            old.Quickbar = null;                      // 예전 저장 (퀵슬롯 없음)
            var restored = SaveData.FromJson(old.ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.IsTrue(restored.Quickbar.All(x => x == null));
        }

        /// <summary>예전 저장(Version 1)에서 무기 칸에 끼워 둔 도끼는 생산도구 칸으로 옮겨진다.</summary>
        [Test]
        public void OldSaveMovesToolFromWeaponSlot()
        {
            var g = NewGame();
            var save = SaveData.From(g);
            save.Version = 1;
            save.Tools.Clear();
            save.Equipped["Weapon"] = "stone_axe";
            save.Inventory.Add(new SaveData.SlotSave { Slot = 0, Id = "stone_pickaxe", Count = 1 });
            var back = SaveData.FromJson(save.ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.IsFalse(back.Equipped.ContainsKey(EquipSlot.Weapon));
            Assert.AreEqual("stone_axe", back.Tools[ToolType.Axe]);
            Assert.AreEqual(1, back.Inventory.Count("stone_pickaxe"), "가방에 있던 곡괭이는 가방 그대로");
        }

        /// <summary>
        /// 버리기 (보드 w20): 가방 칸 하나를 통째로 버리고, 마지막에 버린 것 하나는 되돌릴 수 있다.
        /// 다른 것을 버리면 앞의 것은 사라진다. 버려도 든 무기·퀵슬롯 등록은 그대로.
        /// </summary>
        [Test]
        public void DiscardDropsWholeSlotAndCanUndoOnce()
        {
            var g = NewGame();
            Give(g, ("wood", 30), ("stone_spear", 1), ("berry", 4));
            Assert.IsTrue(g.Gear.Equip("stone_spear").Ok);
            Assert.IsTrue(g.Quick.Assign(0, "berry").Ok);
            int woodAt = System.Array.FindIndex(g.Inventory.Slots, x => x != null && x.Id == "wood");
            int berryAt = System.Array.FindIndex(g.Inventory.Slots, x => x != null && x.Id == "berry");

            Assert.IsFalse(g.Gear.Discard(-1).Ok, "없는 칸");
            Assert.IsFalse(g.Gear.Discard(g.Inventory.Slots.Length - 1).Ok, "빈 칸");
            Assert.IsFalse(g.Gear.RestoreTrash().Ok, "버린 것이 없으면 되돌릴 것도 없음");

            Assert.IsTrue(g.Gear.Discard(woodAt).Ok);
            Assert.AreEqual(0, g.Inventory.Count("wood"), "칸을 통째로 버림");
            Assert.AreEqual("wood", g.Trash.Id);
            Assert.AreEqual(30, g.Trash.Count);
            Assert.AreEqual("stone_spear", g.Equipped[EquipSlot.Weapon], "든 무기는 그대로");

            Assert.IsTrue(g.Gear.RestoreTrash().Ok);
            Assert.AreEqual(30, g.Inventory.Count("wood"), "되돌리면 그대로 돌아옴");
            Assert.IsNull(g.Trash);

            // 둘을 잇달아 버리면 마지막 것만 되돌릴 수 있다
            woodAt = System.Array.FindIndex(g.Inventory.Slots, x => x != null && x.Id == "wood");
            Assert.IsTrue(g.Gear.Discard(woodAt).Ok);
            Assert.IsTrue(g.Gear.Discard(berryAt).Ok);
            Assert.AreEqual("berry", g.Trash.Id);
            Assert.AreEqual("berry", g.Quick.IdAt(0), "퀵슬롯 등록은 남음(0개로 흐리게)");
            Assert.IsFalse(g.Quick.Use(0).Ok, "버린 것은 못 먹음");
            Assert.IsTrue(g.Gear.RestoreTrash().Ok);
            Assert.AreEqual(4, g.Inventory.Count("berry"));
            Assert.AreEqual(0, g.Inventory.Count("wood"), "앞에 버린 나무는 사라짐");

            // 가방이 꽉 차 있으면 되돌리지 못하고 버린 것은 그대로 남는다
            Assert.IsTrue(g.Gear.Discard(System.Array.FindIndex(g.Inventory.Slots, x => x != null && x.Id == "berry")).Ok);
            for (int i = 0; i < g.Inventory.Slots.Length; i++) if (g.Inventory.Slots[i] == null) g.Inventory.Slots[i] = new ItemStack("stone", 50);
            Assert.IsFalse(g.Gear.RestoreTrash().Ok, "자리 없음");
            Assert.AreEqual(4, g.Trash.Count, "버린 것은 남아 있음");
        }

        /// <summary>
        /// 배낭 (보드 w20): 만들어서 메면 가방이 늘어난다(24 → 36 → 48). 배낭은 써서 없어지고, 더 작은 배낭은 못 멘다.
        /// 늘어난 칸의 물건·멘 배낭은 저장·불러오기를 거쳐도 그대로다.
        /// </summary>
        [Test]
        public void BackpackGrowsBagAndSurvivesSave()
        {
            var g = NewGame();
            int baseSlots = Data.Player.InventorySlots;
            Assert.AreEqual(baseSlots, g.Inventory.Slots.Length);
            var small = Data.Item("hide_backpack");
            var big = Data.Item("bone_frame_backpack");
            Assert.Greater(small.BagSlots, baseSlots);
            Assert.Greater(big.BagSlots, small.BagSlots);
            Assert.AreEqual(ItemTab.Gear, small.Tab);
            Assert.IsNotNull(Recipe("hide_backpack"));
            Assert.IsNotNull(Recipe("bone_frame_backpack"));

            Give(g, ("hide_backpack", 1), ("wood", 10));
            Assert.IsTrue(g.Gear.Use("hide_backpack").Ok, "가방에서 누르면 멤");
            Assert.AreEqual(small.BagSlots, g.Inventory.Slots.Length);
            Assert.AreEqual(0, g.Inventory.Count("hide_backpack"), "배낭은 써서 없어짐");
            Assert.AreEqual("hide_backpack", g.Bag);
            Assert.AreEqual(10, g.Inventory.Count("wood"), "있던 물건은 그대로");

            Give(g, ("hide_backpack", 1));
            Assert.IsFalse(g.Gear.Use("hide_backpack").Ok, "같은 크기 배낭은 못 멤");
            Assert.AreEqual(1, g.Inventory.Count("hide_backpack"), "못 메면 없어지지 않음");

            Give(g, ("bone_frame_backpack", 1));
            Assert.IsTrue(g.Gear.Use("bone_frame_backpack").Ok);
            Assert.AreEqual(big.BagSlots, g.Inventory.Slots.Length);

            // 맨 끝 칸에 물건을 두고 저장 → 불러오기
            g.Inventory.Slots[big.BagSlots - 1] = new ItemStack("flint", 7);
            var back = SaveData.FromJson(SaveData.From(g).ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.AreEqual("bone_frame_backpack", back.Bag);
            Assert.AreEqual(big.BagSlots, back.Inventory.Slots.Length);
            Assert.AreEqual("flint", back.Inventory.Slots[big.BagSlots - 1]?.Id, "끝 칸 물건이 제자리에");
            Assert.AreEqual(7, back.Inventory.Count("flint"));
            Assert.AreEqual(10, back.Inventory.Count("wood"));

            // 가방을 다 채울 수 있고 정렬해도 줄지 않는다
            for (int i = 0; i < back.Inventory.Slots.Length; i++) if (back.Inventory.Slots[i] == null) back.Inventory.Slots[i] = new ItemStack("stone", 1);
            back.Inventory.Sort();
            Assert.AreEqual(big.BagSlots, back.Inventory.Slots.Length);
            Assert.AreEqual(7, back.Inventory.Count("flint"));

            // 배낭이 데이터에서 빠진 저장(없는 id): 기본 가방으로 돌아가되 뒤 칸 물건은 빈 자리에 넣는다
            var save = SaveData.From(g);
            save.Bag = "no_such_backpack";
            var plain = SaveData.FromJson(save.ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.IsNull(plain.Bag);
            Assert.AreEqual(baseSlots, plain.Inventory.Slots.Length);
            Assert.AreEqual(7, plain.Inventory.Count("flint"), "칸이 없어져도 물건은 남김");
        }
    }
}
