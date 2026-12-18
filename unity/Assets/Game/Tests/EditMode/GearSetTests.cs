using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>M7 장비 세트: 원화 31종 세트(3단계 × 9종) 데이터, 방패 칸·두 손 무기, 옛 id 저장 변환, 무기 계열.</summary>
    public class GearSetTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState Bare()
        {
            var g = GameState.NewGame(Data, IslandGenerator.Generate());
            g.Equipped.Clear();
            g.Inventory.Clear();
            return g;
        }

        static readonly string[] Set =
        {
            "stone_axe", "stone_pickaxe", "stone_hammer", "stone_sword", "stone_spear", "wood_bow", "hide_helmet", "hide_armor", "wood_shield",
            "obsidian_axe", "bone_obsidian_pickaxe", "bone_obsidian_hammer", "bone_obsidian_sword", "obsidian_spear", "bone_bow",
            "bone_scale_helmet", "bone_scale_armor", "bone_scale_shield",
            "lava_axe", "lava_pickaxe", "lava_hammer", "lava_sword", "lava_spear", "lava_bow", "lava_helmet", "lava_armor", "lava_shield",
        };

        [Test]
        public void EverySetItemExistsAndCanBeCrafted()
        {
            foreach (var id in Set)
            {
                var d = Data.Item(id);
                Assert.IsNotNull(d, id + " 아이템이 없음");
                Assert.IsTrue(Data.Recipes.Any(r => r.Out == id), id + " 레시피가 없음");
            }
            // 같은 계열은 단계가 오를수록 세진다
            foreach (var fam in new[] { "_hammer", "_sword", "_spear", "_bow", "_shield" })
            {
                var tiers = Set.Where(i => i.EndsWith(fam)).Select(Data.Item).OrderBy(d => d.Tier).ToList();
                for (int i = 1; i < tiers.Count; i++)
                    Assert.Greater(tiers[i].Damage + tiers[i].Armor, tiers[i - 1].Damage + tiers[i - 1].Armor, fam + " 단계별로 세져야 함");
            }
        }

        [Test]
        public void RecipesOnlyUseKnownItems()
        {
            foreach (var r in Data.Recipes)
                foreach (var id in r.In.Keys) Assert.IsNotNull(Data.Item(id), $"{r.Out} 재료 {id} 없음");
            foreach (var c in Data.Creatures)
                foreach (var drop in c.Drops) Assert.IsTrue(drop.Item == GameData.AnySkill || Data.Item(drop.Item) != null, $"{c.Species} 드랍 {drop.Item} 없음");
        }

        [Test]
        public void ShieldGoesToOffhandAndBowNeedsBothHands()
        {
            var g = Bare();
            g.Inventory.Add("wood_shield", 1);
            g.Inventory.Add("stone_sword", 1);
            g.Inventory.Add("wood_bow", 1);
            Assert.IsTrue(g.Gear.Equip("stone_sword").Ok);
            int armor = g.Gear.Armor;
            Assert.IsTrue(g.Gear.Equip("wood_shield").Ok);
            Assert.AreEqual("wood_shield", g.Equipped[EquipSlot.Offhand]);
            Assert.AreEqual(armor + Data.Item("wood_shield").Armor, g.Gear.Armor, "방패 방어가 더해짐");
            Assert.Greater(g.Gear.Score, 0);

            Assert.IsTrue(g.Gear.Equip("wood_bow").Ok, "활을 들면");
            Assert.IsFalse(g.Equipped.ContainsKey(EquipSlot.Offhand), "방패는 내려놓음");
            Assert.AreEqual(1, g.Inventory.Count("wood_shield"));
            Assert.AreEqual(1, g.Inventory.Count("stone_sword"));

            Assert.IsFalse(g.Gear.Equip("wood_shield").Ok, "활을 든 채로는 방패를 못 듦");
            Assert.IsTrue(g.Gear.Equip("stone_sword").Ok);
            Assert.IsTrue(g.Gear.Equip("wood_shield").Ok, "한 손 무기면 다시 들 수 있음");
        }

        [Test]
        public void OldSaveIdsAreRenamed()
        {
            var g = Bare();
            var save = SaveData.From(g);
            save.Inventory.Clear();
            save.Inventory.Add(new SaveData.SlotSave { Slot = 0, Id = "bone_club", Count = 1 });
            save.Inventory.Add(new SaveData.SlotSave { Slot = 1, Id = "raptor_fang", Count = 3 });
            save.Inventory.Add(new SaveData.SlotSave { Slot = 2, Id = "no_such_item", Count = 2 });
            save.Equipped.Clear();
            save.Equipped["Weapon"] = "bone_spear";
            save.Equipped["Body"] = "scale_armor";
            save.Upgrades.Clear();
            save.Upgrades["bone_spear"] = 2;
            save.Quickbar.Clear();
            save.Quickbar.Add("fang_dagger");

            var back = SaveData.FromJson(save.ToJson()).Restore(Data, IslandGenerator.Generate());
            Assert.AreEqual(1, back.Inventory.Count("stone_hammer"), "뼈 몽둥이 → 돌 망치");
            Assert.AreEqual(3, back.Inventory.Count("fang"), "랩터 이빨 → 송곳니");
            Assert.AreEqual(0, back.Inventory.Count("no_such_item"), "없어진 아이템은 버림");
            Assert.AreEqual("obsidian_spear", back.Equipped[EquipSlot.Weapon]);
            Assert.AreEqual("lava_armor", back.Equipped[EquipSlot.Body]);
            Assert.AreEqual(2, back.Upgrade.LevelOf("obsidian_spear"), "강화 단계도 따라감");
            Assert.AreEqual("stone_sword", back.Quickbar[0]);
        }

        [Test]
        public void WeaponFamilies()
        {
            Assert.AreEqual(WeaponFamily.Sword, Data.Item("bone_obsidian_sword").Family);
            Assert.AreEqual(WeaponFamily.Hammer, Data.Item("lava_hammer").Family);
            Assert.AreEqual(WeaponFamily.Spear, Data.Item("obsidian_spear").Family);
            Assert.AreEqual(WeaponFamily.Bow, Data.Item("lava_bow").Family);
            Assert.AreEqual(WeaponFamily.Staff, Data.Item("amber_staff").Family);
            Assert.AreEqual(WeaponFamily.Pick, Data.Item("bone_obsidian_pickaxe").Family);
            Assert.AreEqual(WeaponFamily.Axe, Data.Item("lava_axe").Family);
            Assert.AreEqual(WeaponFamily.Shield, Data.Item("lava_shield").Family);
            Assert.IsTrue(Data.Item("wood_bow").TwoHanded);
            Assert.IsFalse(Data.Item("stone_sword").TwoHanded);
        }
    }
}
