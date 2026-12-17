using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>룬 (M10b): 12종, 룬 제단에서 룬석으로 새김, 효과(힘·수호·활력·가시·흡혈·서리·불꽃), 점수, 저장.</summary>
    public class RuneTests
    {
        static GameData Flat()
        {
            var d = GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));
            d.Player.DamageSpread = 0;
            d.Player.CritChance = 0;
            return d;
        }

        /// <summary>칼·가죽 갑옷을 끼고 룬 제단 옆에 선 게임.</summary>
        static GameState Ready(GameData d)
        {
            var g = GameState.NewGame(d, IslandGenerator.Generate());
            g.Inventory.Add("stone_sword", 1);
            g.Inventory.Add("hide_armor", 1);
            Assert.IsTrue(g.Gear.Equip("stone_sword").Ok);
            Assert.IsTrue(g.Gear.Equip("hide_armor").Ok);
            var (x, z) = g.Map.NearestFree((int)g.PlayerPos.X + 2, (int)g.PlayerPos.Z);
            g.Construction.AddBuilding(RuneSystem.Altar, x, z, 0);
            g.PlayerPos = new Vec2(x + 0.5f, z - 1.2f);
            g.Inventory.Add("rune_stone", 10);
            return g;
        }

        [Test]
        public void TwelveRunesSixEach()
        {
            var d = Flat();
            Assert.AreEqual(12, d.Runes.Count);
            Assert.AreEqual(6, d.Runes.Count(r => r.Slot == RuneSlot.Weapon));
            Assert.AreEqual(6, d.Runes.Count(r => r.Slot == RuneSlot.Armor));
            Assert.AreEqual(12, d.Runes.Select(r => r.Effect).Distinct().Count());
            Assert.IsNotNull(d.Building(RuneSystem.Altar));
            Assert.IsTrue(d.Recipes.Any(r => r.Out == RuneSystem.Altar));
        }

        [Test]
        public void InscribeNeedsAltarStoneAndRightSlot()
        {
            var g = Ready(Flat());
            g.Inventory.Add("rune_might", 1);
            g.Inventory.Add("rune_ward", 1);
            int score0 = g.Gear.Score;
            int dmg0 = g.Gear.AttackDamage;
            Assert.IsFalse(g.Rune.Inscribe("rune_might", "hide_armor").Ok, "무기 룬은 방어구에 못 새김");
            var far = g.PlayerPos;
            g.PlayerPos = far + new Vec2(30, 30);
            Assert.IsFalse(g.Rune.InscribeAuto("rune_might").Ok, "제단에서 멀면 안 됨");
            g.PlayerPos = far;
            var r = g.Gear.Use("rune_might");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("rune_might", g.Runes["stone_sword"]);
            Assert.AreEqual(0, g.Inventory.Count("rune_might"));
            Assert.AreEqual(9, g.Inventory.Count("rune_stone"));
            Assert.AreEqual(score0 + 30, g.Gear.Score, "룬 점수");
            Assert.Greater(g.Gear.AttackDamage, dmg0, "힘 룬 공격 +");
            StringAssert.Contains("[힘]", g.Upgrade.DisplayName("stone_sword"));
            int armor0 = g.Gear.Armor;
            Assert.IsTrue(g.Gear.Use("rune_ward").Ok);
            Assert.AreEqual(armor0 + 4, g.Gear.Armor, "수호 룬 방어 +4");
            // 바꿔 새기기: 옛 룬은 사라짐
            g.Inventory.Add("rune_flame", 1);
            Assert.IsTrue(g.Gear.Use("rune_flame").Ok);
            Assert.AreEqual("rune_flame", g.Runes["stone_sword"]);
            Assert.AreEqual(dmg0, g.Gear.AttackDamage);
            // 장비를 벗으면 효과도 빠짐
            Assert.IsTrue(g.Gear.Unequip(EquipSlot.Body).Ok);
            Assert.AreEqual(0f, g.Rune.Sum(RuneEffect.Ward));
        }

        [Test]
        public void VigorThornsLeechWork()
        {
            var g = Ready(Flat());
            g.Inventory.Add("rune_vigor", 1);
            int max0 = g.MaxHp;
            Assert.IsTrue(g.Gear.Use("rune_vigor").Ok);
            Assert.AreEqual(max0 + 25, g.MaxHp);
            g.Inventory.Add("rune_thorns", 1);
            g.Runes["hide_armor"] = "rune_thorns";
            var foe = g.Creatures.First(c => c.Def.Damage > 0 && !c.Dead);
            int hp0 = foe.Hp;
            int took = g.Combat.CreatureHitsPlayer(foe);
            Assert.Greater(took, 0);
            Assert.Less(foe.Hp, hp0, "가시 룬이 되돌림");
            g.Runes["stone_sword"] = "rune_leech";
            g.Hp = 50;
            g.Combat.HitCreature(foe, 40, g.Combat.HitInfoFor(g.Data.Item("stone_sword"), 0));
            Assert.Greater(g.Hp, 50f, "흡혈");
            float hpMerc = g.Hp;
            g.Combat.HitCreature(foe, 40);
            Assert.AreEqual(hpMerc, g.Hp, "주인공이 친 게 아니면 흡혈 없음");
        }

        [Test]
        public void FrostSlowsAndFlameBurns()
        {
            var d = Flat();
            d.Runes.First(r => r.Id == "rune_frost").Value = 1f;
            var g = Ready(d);
            g.Runes["stone_sword"] = "rune_frost";
            var foe = g.Creatures.First(c => c.Def.Species == "Stegosaurus");
            var info = g.Combat.HitInfoFor(g.Data.Item("stone_sword"), 0);
            Assert.AreEqual(StatusEffect.Slow, info.RuneStatus);
            g.Combat.HitCreature(foe, 5, info);
            Assert.Greater(foe.SlowLeft, 0f, "서리 = 둔화");
            g.Clock.Tick(3f);
            Assert.AreEqual(0f, foe.SlowLeft);
            d.Runes.First(r => r.Id == "rune_flame").Value = 1f;
            g.Runes["stone_sword"] = "rune_flame";
            g.Combat.HitCreature(foe, 20, g.Combat.HitInfoFor(g.Data.Item("stone_sword"), 0));
            Assert.Greater(foe.BurnLeft, 0f, "불꽃 = 화상");
        }

        [Test]
        public void RunesSaveAndDungeonGivesThem()
        {
            var g = Ready(Flat());
            g.Runes["stone_sword"] = "rune_blood";
            var back = SaveData.FromJson(SaveData.From(g).ToJson()).Restore(g.Data, IslandGenerator.Generate());
            Assert.AreEqual("rune_blood", back.Runes["stone_sword"]);
            var d = Flat();
            var dg = GameState.NewGame(d, IslandGenerator.Generate(d, "barrow", 3));
            var king = dg.Creatures.First(c => c.Def.Species == "GraveKing");
            while (!king.Dead) dg.Combat.HitCreature(king, 9999);
            dg.Clock.Tick(0.1f);
            var chest = dg.Buildings.Values.First(b => b.Storage != null && dg.Regions.Layout.Rooms.Last().Contains(b.Center, 1));
            Assert.IsTrue(d.Runes.Any(r => chest.Storage.Count(r.Id) > 0), "무덤왕 보상에 룬 1개 이상 확정");
        }
    }
}
