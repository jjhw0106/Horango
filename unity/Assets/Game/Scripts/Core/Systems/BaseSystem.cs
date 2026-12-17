using System;

namespace Horango.Core
{
    /// <summary>
    /// 기지 등급 (M6): 지은 시설 중 가장 높은 것 — 작업대 1 · 돌 화로 2 · 뼈 모루 3 (BuildingDef.BaseLevel).
    /// 등급이 오르면 모닥불 회복이 빨라지고, 기지 안(모닥불 Radius m 안)에서 기력·마나가 빨리 찬다.
    /// 장비 강화 상한도 사실상 기지 등급(+N 은 그 등급 시설에서만 — <see cref="UpgradeSystem"/>).
    /// </summary>
    public sealed class BaseSystem
    {
        readonly GameState s;
        internal BaseSystem(GameState state) => s = state;

        BaseDef D => s.Data.Base;

        public int Level
        {
            get
            {
                if (!s.InVillage) return s.VillageLevel;
                int lv = 0;
                foreach (var b in s.Buildings.Values) lv = Math.Max(lv, s.Data.Building(b.Type)?.BaseLevel ?? 0);
                return lv;
            }
        }

        public int MaxLevel
        {
            get { int m = 0; foreach (var b in s.Data.Buildings) m = Math.Max(m, b.BaseLevel); return m; }
        }

        /// <summary>모닥불에서 Radius 안인지.</summary>
        public bool InBase(Vec2 p) => s.Crafting.NearestStation("campfire", p, D.Radius) != null;

        public float HealMultiplier => 1f + D.HealPerLevel * Level;

        /// <summary>기력·마나 회복 배율 (기지 밖이면 1).</summary>
        public float RegenMultiplierAt(Vec2 p) => InBase(p) ? 1f + D.RegenPerLevel * Level : 1f;

        /// <summary>다음 등급에 필요한 건물 id (최고 등급이면 null).</summary>
        public string NextBuilding
        {
            get
            {
                int next = Level + 1;
                var b = s.Data.Buildings.Find(x => x.BaseLevel == next);
                return b?.Id;
            }
        }

        /// <summary>화면에 띄울 한 줄: "기지 2단계 · 다음: 뼈 모루 짓기".</summary>
        public string Summary
        {
            get
            {
                var next = NextBuilding;
                return next != null ? $"기지 {Level}단계 · 다음: {s.Data.NameOf(next)} 짓기" : $"기지 {Level}단계 (최고)";
            }
        }
    }
}
