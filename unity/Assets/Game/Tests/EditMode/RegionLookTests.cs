using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;
using Horango.World;
using UnityEngine;

namespace Horango.Tests
{
    /// <summary>지역 화면 값 표(RegionLook): 야외 지역은 모두 표에 있고, 던전은 표를 타지 않는다(전용 분위기는 따로).</summary>
    public class RegionLookTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        [Test]
        public void EveryOutdoorRegionHasALookAndDungeonsHaveNone()
        {
            foreach (var r in Data.Regions)
            {
                if (r.Dungeon) Assert.IsNull(RegionLook.For(r), $"던전 {r.Id} 은 지역 표를 타지 않음");
                else Assert.IsNotNull(RegionLook.For(r), $"야외 지역 {r.Id} 의 화면 값이 표에 없음");
            }
            Assert.IsNull(RegionLook.For(null));
            Assert.IsNull(RegionLook.For(new RegionDef { Id = "no_such_region" }), "표에 없는 지역은 예전 방식 그대로");
        }

        [Test]
        public void OutdoorRegionsLookDifferentFromEachOther()
        {
            var looks = Data.Regions.Where(r => !r.Dungeon).Select(RegionLook.For).ToList();
            for (int i = 0; i < looks.Count; i++)
            for (int k = i + 1; k < looks.Count; k++)
            {
                Assert.AreNotEqual(looks[i].Fog, looks[k].Fog, "안개 색");
                Assert.AreNotEqual(looks[i].Ground.Grass, looks[k].Ground.Grass, "풀밭 색");
                Assert.AreNotEqual(looks[i].Sun, looks[k].Sun, "해 색");
            }
            foreach (var l in looks)
            {
                Assert.Less(l.FogNear, l.FogFar);
                Assert.LessOrEqual(l.Motes.Sum(m => m.Count), 100, "입자는 수십 개 수준 (모바일)");
            }
        }

        [Test]
        public void GlowingVentsKeepTheirColourAndVillageIsUntinted()
        {
            var village = RegionLook.For(Data.Village);
            Assert.AreEqual(Color.white, village.TintOf("environment.grass_common_short"));
            Assert.AreEqual(1f, village.Density("environment.flower_3_group"));
            foreach (var r in Data.Regions.Where(r => !r.Dungeon))
                Assert.AreEqual(Color.white, RegionLook.For(r).TintOf("environment.vent_lava_crack"), r.Id);
        }
    }
}
