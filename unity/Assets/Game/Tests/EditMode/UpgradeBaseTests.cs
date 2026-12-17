using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>M6: 장비 강화(+1~+3, 시설별) · 기지 등급(작업대 1·화로 2·모루 3)과 그 효과 · 저장.</summary>
    public class UpgradeBaseTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState NewGame() => GameState.NewGame(Data, IslandGenerator.Generate());

        static void Give(GameState g, params (string id, int n)[] items)
        {
            foreach (var (id, n) in items) Assert.AreEqual(0, g.Inventory.Add(id, n), id + " 넣기 실패");
        }

        /// <summary>모닥불 옆(기지 안)에 건물을 하나 짓는다.</summary>
        static void BuildNearCamp(GameState g, string type, int dx)
        {
            var c = g.Island.Field.Camp;
            var (x, z) = g.Map.NearestFree((int)c.X + dx, (int)c.Z + 2);
            g.Construction.AddBuilding(type, x, z, 0);
            g.PlayerPos = new Vec2(x + 0.5f, z - 1.0f);
        }

        static void GiveUpgradeCost(GameState g, int level)
        {
            foreach (var kv in Data.Upgrade.Step(level).In) Give(g, (kv.Key, kv.Value));
        }

        [Test]
        public void BaseLevelFollowsHighestStation()
        {
            var g = NewGame();
            Assert.AreEqual(0, g.Base.Level, "처음엔 모닥불만 → 0단계");
            Assert.AreEqual("workbench", g.Base.NextBuilding);
            BuildNearCamp(g, "workbench", 2);
            Assert.AreEqual(1, g.Base.Level);
            BuildNearCamp(g, "bone_anvil", -2);
            Assert.AreEqual(3, g.Base.Level, "가장 높은 시설 기준");
            Assert.IsNull(g.Base.NextBuilding);
            Assert.AreEqual(3, g.Base.MaxLevel);
        }

        [Test]
        public void BaseLevelSpeedsUpCampfireHealAndRegen()
        {
            var g = NewGame();
            var camp = g.Island.Field.Camp + new Vec2(1.5f, 0);
            float heal0 = g.Clock.HealRateAt(camp);
            Assert.AreEqual(1f, g.Base.RegenMultiplierAt(camp), 1e-4);
            BuildNearCamp(g, "stone_forge", 2);
            Assert.AreEqual(2, g.Base.Level);
            Assert.AreEqual(heal0 * (1 + 2 * Data.Base.HealPerLevel), g.Clock.HealRateAt(camp), 1e-3, "모닥불 회복 × (1 + 0.5 × 2)");
            Assert.AreEqual(1 + 2 * Data.Base.RegenPerLevel, g.Base.RegenMultiplierAt(camp), 1e-4, "기지 안 기력·마나");
            var far = g.Island.Field.Camp + new Vec2(Data.Base.Radius + 6, 0);
            Assert.AreEqual(1f, g.Base.RegenMultiplierAt(far), 1e-4, "기지 밖은 그대로");

            // 기력이 기지 안에서 더 빨리 참
            g.PlayerPos = camp;
            g.Stamina.Value = 0;
            g.Clock.Tick(Data.Player.StaminaDelay + 0.01f);
            float start = g.Stamina.Value;
            g.Clock.Tick(0.5f);
            float gain = g.Stamina.Value - start;
            Assert.AreEqual(Data.Player.StaminaRegen * 0.5f * (1 + 2 * Data.Base.RegenPerLevel), gain, 0.5f);
        }

        [Test]
        public void UpgradeNeedsStationOfThatLevelAndMaterials()
        {
            var g = NewGame();
            Give(g, ("stone_spear", 1));
            Assert.IsTrue(g.Gear.Equip("stone_spear").Ok);
            int baseDmg = g.Gear.AttackDamage;

            GiveUpgradeCost(g, 1);
            g.PlayerPos = g.Island.Field.Camp + new Vec2(20, 0);
            Assert.IsFalse(g.Upgrade.Upgrade("stone_spear").Ok, "+1 은 작업대 옆에서만");
            BuildNearCamp(g, "workbench", 2);
            var r = g.Upgrade.Upgrade("stone_spear");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(1, g.Upgrade.LevelOf("stone_spear"));
            Assert.Greater(g.Gear.AttackDamage, baseDmg, "강화하면 공격력이 오름");
            Assert.AreEqual("돌창 +1", g.Upgrade.DisplayName("stone_spear"));
            foreach (var kv in Data.Upgrade.Step(1).In) Assert.AreEqual(0, g.Inventory.Count(kv.Key), "재료를 씀");

            GiveUpgradeCost(g, 2);
            Assert.IsFalse(g.Upgrade.CanUpgrade("stone_spear", out var why), "+2 는 돌 화로가 있어야");
            StringAssert.Contains(Data.NameOf("stone_forge"), why);
            BuildNearCamp(g, "stone_forge", -2);
            Assert.IsTrue(g.Upgrade.Upgrade("stone_spear").Ok);
            Assert.AreEqual(2, g.Upgrade.LevelOf("stone_spear"));

            GiveUpgradeCost(g, 3);
            BuildNearCamp(g, "bone_anvil", 4);
            Assert.IsTrue(g.Upgrade.Upgrade("stone_spear").Ok);
            Give(g, ("stone", 50), ("bone", 50), ("obsidian", 50), ("amber", 50), ("hard_scale", 50));
            Assert.IsFalse(g.Upgrade.Upgrade("stone_spear").Ok, "+3 이 최고");
        }

        [Test]
        public void UpgradeBoostsArmorToolsAndRanged()
        {
            var g = NewGame();
            Give(g, ("hide_armor", 1), ("stone_axe", 1), ("wood_bow", 1), ("arrow", 5));
            g.Gear.Equip("hide_armor");
            g.Gear.EquipTool("stone_axe");
            int armor0 = g.Gear.Armor, tool0 = g.Gear.ToolDamage(Data.Item("stone_axe"));
            BuildNearCamp(g, "workbench", 2);
            GiveUpgradeCost(g, 1); Assert.IsTrue(g.Upgrade.Upgrade("hide_armor").Ok);
            GiveUpgradeCost(g, 1); Assert.IsTrue(g.Upgrade.Upgrade("stone_axe").Ok);
            Assert.Greater(g.Gear.Armor, armor0);
            Assert.Greater(g.Gear.ToolDamage(Data.Item("stone_axe")), tool0, "도구 강화는 채집 피해도 올림");

            g.Gear.Equip("wood_bow");
            int bow0 = g.Gear.AttackDamage;
            GiveUpgradeCost(g, 1); Assert.IsTrue(g.Upgrade.Upgrade("wood_bow").Ok);
            Assert.Greater(g.Gear.AttackDamage, bow0, "활도 강화됨");

            Assert.IsFalse(g.Upgrade.Upgrade("wood").Ok, "재료는 강화 못 함");
            Assert.IsFalse(g.Upgrade.Upgrade("obsidian_spear").Ok, "없는 장비는 강화 못 함");
            Assert.AreEqual(new[] { "무기", "머리", "몸", "방패", "도끼", "곡괭이" }, g.Upgrade.Targets().Select(t => t.label).ToArray());
        }

        [Test]
        public void BoostAlwaysAddsAtLeastOnePerLevel()
        {
            var g = NewGame();
            Assert.AreEqual(4 + 1, g.Upgrade.Boost(4, 1), "작은 값도 +1");
            Assert.AreEqual(20 + 3, g.Upgrade.Boost(20, 1), "20 × 0.15 = 3");
            Assert.AreEqual(20 + 9, g.Upgrade.Boost(20, 3));
            Assert.AreEqual(0, g.Upgrade.Boost(0, 3), "공격력 없는 건 그대로");
        }

        [Test]
        public void UpgradesSurviveSaveAndLoad()
        {
            var g = NewGame();
            Give(g, ("stone_spear", 1));
            g.Gear.Equip("stone_spear");
            BuildNearCamp(g, "workbench", 2);
            GiveUpgradeCost(g, 1);
            Assert.IsTrue(g.Upgrade.Upgrade("stone_spear").Ok);
            int dmg = g.Gear.AttackDamage;
            var json = SaveData.From(g).ToJson();
            var back = SaveData.FromJson(json).Restore(Data, IslandGenerator.Generate());
            Assert.AreEqual(1, back.Upgrade.LevelOf("stone_spear"));
            Assert.AreEqual(dmg, back.Gear.AttackDamage);
            Assert.AreEqual(1, back.Base.Level, "작업대도 되살아나 기지 1단계");

            // 예전 저장(Upgrades 없음)도 열림
            var old = SaveData.FromJson(json.Replace("\"Upgrades\"", "\"Unused\""));
            Assert.AreEqual(0, old.Restore(Data, IslandGenerator.Generate()).Upgrade.LevelOf("stone_spear"));
        }
    }
}
