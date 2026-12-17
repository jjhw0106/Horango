using System.Collections.Generic;
using System.IO;
using Horango;
using Horango.Core;
using NUnit.Framework;

namespace Horango.Tests
{
    /// <summary>보드 '데이터' 탭의 수치 덮어쓰기(data_overrides.json)를 원본 위에 얹는 규칙 — asset_board/gamedata.py merge 와 같아야 한다.</summary>
    public class DataOverrideTests
    {
        static string Json => File.ReadAllText("Assets/Game/Resources/Data/game_data.json");

        [Test]
        public void OverridesChangeOnlyTheGivenCells()
        {
            var baseData = GameData.Parse(Json);
            const string ov = @"{ ""version"": 1,
                ""Player"": { ""CritChance"": 0.25 },
                ""Items"": { ""stone_spear"": { ""Damage"": 99 } },
                ""Creatures"": { ""Trex"": { ""Hp"": 500, ""Drops"": [ { ""Item"": ""bone"", ""Min"": 1, ""Max"": 2 } ] } },
                ""Recipes"": { ""wood_wall"": { ""Count"": 5 } },
                ""Nodes"": { ""nope_node"": { ""Hp"": 1 } },
                ""log"": [ { ""at"": ""x"", ""what"": ""y"" } ] }";
            var notes = new List<string>();
            var d = GameData.Parse(GameData.ApplyOverrides(Json, ov, out int cells, notes));

            Assert.AreEqual(5, cells, "없는 줄(nope_node)은 세지 않는다");
            Assert.AreEqual(1, notes.Count, "원본에 없는 줄은 건너뛰고 알린다");
            Assert.AreEqual(0.25f, d.Player.CritChance, 1e-5);
            Assert.AreEqual(99, d.Item("stone_spear").Damage);
            Assert.AreEqual(baseData.Item("stone_spear").Range, d.Item("stone_spear").Range, "안 고친 칸은 그대로");
            Assert.AreEqual(500, d.Creature("Trex").Hp);
            Assert.AreEqual(1, d.Creature("Trex").Drops.Count);
            Assert.AreEqual(5, d.Recipes.Find(r => r.Out == "wood_wall").Count);
            Assert.AreEqual(baseData.Items.Count, d.Items.Count);
            Assert.AreEqual(baseData.Player.MaxHp, d.Player.MaxHp);
            CollectionAssert.IsEmpty(d.Validate());
        }

        [Test]
        public void GameStartReadsOverridesAndFallsBackWhenBad()
        {
            var path = Path.Combine(Path.GetTempPath(), "horango_ov_test.json");
            try
            {
                File.WriteAllText(path, @"{ ""Items"": { ""stone_spear"": { ""Damage"": 77 } } }");
                var d = GameApp.LoadData(true, path);
                Assert.AreEqual(77, d.Item("stone_spear").Damage);
                Assert.AreEqual(1, GameApp.OverrideCells);

                Assert.AreNotEqual(77, GameApp.LoadData(false, path).Item("stone_spear").Damage, "자동 시연(useOverrides=false)은 원본");

                File.WriteAllText(path, @"{ ""Recipes"": { ""wood_wall"": { ""In"": { ""no_such_item"": 1 } } } }");
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                var back = GameApp.LoadData(true, path);
                Assert.AreEqual(0, GameApp.OverrideCells, "검사에 걸리면 원래 값으로 시작");
                Assert.IsTrue(back.Recipes.Find(r => r.Out == "wood_wall").In.ContainsKey("wood"));

                File.WriteAllText(path, "{ 깨진 파일");
                Assert.IsNotNull(GameApp.LoadData(true, path));
                Assert.AreEqual(0, GameApp.OverrideCells);
            }
            finally
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void BrokenOverrideFallsBackToNull()
        {
            var merged = GameData.ApplyOverrides(Json, @"{ ""Items"": { ""stone_spear"": { ""Damage"": ""많이"" } } }", out _);
            Assert.IsNull(GameData.ParseSafe(merged), "숫자 칸에 글자면 읽지 않는다 → 게임은 원래 값으로 시작");
        }
    }
}
