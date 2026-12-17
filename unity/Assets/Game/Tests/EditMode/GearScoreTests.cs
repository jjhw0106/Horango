using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>장비 점수 (레벨 대신 강함): 무기 공격×속도×10 + 방어구 방어×10, 강화 반영, 바꿔 끼기 비교, 공룡 권장 점수.</summary>
    public class GearScoreTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState Bare()
        {
            var g = GameState.NewGame(Data, IslandGenerator.Generate());
            g.Equipped.Clear();
            g.Upgrades.Clear();
            return g;
        }

        [Test]
        public void ScoreSumsWeaponAndArmor()
        {
            var g = Bare();
            Assert.AreEqual(0, g.Gear.Score, "맨몸은 0점");
            g.Equipped[EquipSlot.Weapon] = "stone_spear";   // 12 × 1.0 × 10
            g.Equipped[EquipSlot.Head] = "hide_helmet";     // 4 × 10
            g.Equipped[EquipSlot.Body] = "hide_armor";      // 8 × 10
            Assert.AreEqual(120 + 40 + 80, g.Gear.Score);
            Assert.AreEqual(Ex("lava_hammer"), g.Gear.ScoreOf(Data.Item("lava_hammer")), "속도가 곱해짐 (48 × 0.8 × 10)");
            Assert.AreEqual(0, g.Gear.ScoreOf(Data.Item("stone_axe")), "생산도구는 점수에 안 들어감");
        }

        static int Ex(string id)
        {
            var d = Data.Item(id);
            return (int)System.Math.Round(d.Damage * d.Speed * 10);
        }

        [Test]
        public void UpgradeRaisesScore()
        {
            var g = Bare();
            g.Equipped[EquipSlot.Weapon] = "obsidian_spear";
            int before = g.Gear.Score;
            g.Upgrades["obsidian_spear"] = 2;
            Assert.AreEqual(g.Upgrade.DamageOf(Data.Item("obsidian_spear")) * 10, g.Gear.Score, "강화된 공격력으로 계산");
            Assert.Greater(g.Gear.Score, before);
            Assert.AreEqual(g.Gear.Score, g.Gear.ScoreAt(Data.Item("obsidian_spear"), 2));
        }

        [Test]
        public void ScoreChangeComparesSameSlot()
        {
            var g = Bare();
            g.Equipped[EquipSlot.Body] = "hide_armor";
            var bone = Data.Item("bone_scale_armor");
            Assert.AreEqual(g.Gear.ScoreOf(bone) - g.Gear.ScoreOf(Data.Item("hide_armor")), g.Gear.ScoreChangeIfEquipped(bone));
            Assert.AreEqual(0, g.Gear.ScoreChangeIfEquipped(Data.Item("hide_armor")), "이미 낀 것은 0");
            Assert.Less(g.Gear.ScoreChangeIfEquipped(Data.Item("wood_bow")), g.Gear.ScoreOf(Data.Item("wood_bow")) + 1, "빈 무기 칸이면 그 장비 점수만큼");
        }

        [Test]
        public void HostileCreaturesHaveRisingRecommendedScore()
        {
            foreach (var c in Data.Creatures.Where(c => c.Damage > 0))
                Assert.Greater(c.Recommended, 0, c.Name + " 권장 점수 없음");
            var t1 = Data.Creatures.Where(c => c.Damage > 0 && c.Tier == 2).Max(c => c.Recommended);
            var t3 = Data.Creatures.Where(c => c.Tier == 3).Min(c => c.Recommended);
            Assert.Greater(t3, t1, "높은 단계 공룡일수록 권장 점수가 높다");
        }
    }
}
