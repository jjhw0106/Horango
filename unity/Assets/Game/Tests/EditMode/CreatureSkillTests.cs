using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>C2: 몬스터 변종(정예·우두머리)과 행동 패턴 — 땅 찍기·돌진·포효·격노, 구르기로 피하기.</summary>
    public class CreatureSkillTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState NewGame() => GameState.NewGame(Data, IslandGenerator.Generate());

        static CreatureBrain Brain(GameState g, CreatureState c) => new CreatureBrain(c, g, 1f, 1f) { Radius = 1f };

        /// <summary>동쪽으로 20m 곧게 트인 자리 (돌진 시험용).</summary>
        static Vec2 OpenLane(GameState g)
        {
            var m = g.Map;
            int size = g.Island.Field.Size;
            for (int z = 4; z < size - 4; z++)
            for (int x = 4; x < size - 26; x++)
            {
                bool ok = true;
                for (float t = -1f; t <= 21f && ok; t += 0.5f)
                for (int dz = -2; dz <= 2 && ok; dz++)
                    ok = !m.IsSolidAt(x + t, z + 0.5f + dz);
                if (ok) return new Vec2(x + 0.5f, z + 0.5f);
            }
            Assert.Fail("트인 자리가 없음");
            return default;
        }

        [Test]
        public void VariantsBorrowModelsAndHaveRanks()
        {
            Assert.IsEmpty(Data.Validate());
            var alpha = Data.Creature("AlphaRaptor");
            Assert.AreEqual("Velociraptor", alpha.ModelSpecies);
            Assert.AreEqual(CreatureRank.Elite, alpha.Rank);
            Assert.Greater(alpha.Scale, 1f);
            var boss = Data.Creature("TyrantKing");
            Assert.AreEqual(CreatureRank.Boss, boss.Rank);
            Assert.GreaterOrEqual(boss.Skills.Select(s => s.Type).Distinct().Count(), 3, "우두머리는 패턴 여러 개");
            Assert.AreEqual("Trex", Data.Creature("Trex").ModelSpecies, "변종이 아니면 자기 모델");
            var g = NewGame();
            foreach (var sp in new[] { "AlphaRaptor", "VolcanicTrike", "TyrantKing" })
                Assert.IsTrue(g.Creatures.Any(c => c.Def.Species == sp), sp + " 가 섬에 없음");
            Assert.Greater(Data.Creature("TyrantKing").Recommended, Data.Creature("Trex").Recommended);
        }

        /// <summary>보드 w19: 싸우는 동안에는 체력이 안 차고, 싸움이 끝나 한가해지면 조금 뒤부터 차서 끝까지 찬다. 다시 맞으면 멈춘다.</summary>
        [Test]
        public void CreatureRegensOnlyWhenOutOfCombat()
        {
            var g = NewGame();
            var c = g.Creatures.First(x => x.Def.Species == "Stegosaurus");
            var b = Brain(g, c);
            var rule = Data.Combat;
            Assert.Greater(rule.CreatureRegenRate, 0f);
            int half = c.Def.Hp / 2;
            c.Hp = half;
            b.OnHit(0f, c.Pos + new Vec2(2f, 0));
            float t = 0.05f;
            // 붙어서 싸우는 4초: 안 참
            for (; t < 4f; t += 0.05f)
            {
                g.Hp = g.MaxHp;
                b.Update(0.05f, t, c.Pos + new Vec2(2f, 0));
                Assert.AreEqual(CreatureBrain.Mode.Wander != b.Current, true, "싸우는 중");
                Assert.LessOrEqual(c.Hp, half, "싸우는 동안에는 안 참");
            }
            // 멀리 달아남: 쫓기를 그만둘 때까지 안 참 → 그만두고 Delay 초 뒤부터 참
            float calmAt = -1;
            for (; t < 40f && c.Hp < c.Def.Hp; t += 0.05f)
            {
                g.Hp = g.MaxHp;
                b.Update(0.05f, t, c.Pos + new Vec2(60f, 0));
                if (b.Current == CreatureBrain.Mode.Wander && calmAt < 0) calmAt = t;
                if (calmAt < 0 || t < calmAt + rule.CreatureRegenDelay - 0.2f) Assert.AreEqual(half, c.Hp, $"아직 찰 때가 아님 (t {t:0.00})");
            }
            Assert.Greater(calmAt, 0f, "쫓기를 그만두지 않음");
            Assert.AreEqual(c.Def.Hp, c.Hp, "끝까지 참");
            float took = t - calmAt;
            Assert.That(took, Is.InRange(rule.CreatureRegenDelay + 0.4f / rule.CreatureRegenRate, rule.CreatureRegenDelay + 0.6f / rule.CreatureRegenRate + 0.5f), "절반 → 가득 걸린 시간");
            Assert.IsFalse(b.Enraged, "다 나으면 격노도 풀림");
            // 다 찬 뒤에는 넘치지 않음
            for (float end = t + 3f; t < end; t += 0.05f) b.Update(0.05f, t, c.Pos + new Vec2(60f, 0));
            Assert.AreEqual(c.Def.Hp, c.Hp);
            // 차는 도중에 또 맞으면 멈춤
            c.Hp = half;
            for (float end = t + rule.CreatureRegenDelay + 1f; t < end; t += 0.05f) b.Update(0.05f, t, c.Pos + new Vec2(60f, 0));
            Assert.Greater(c.Hp, half, "다시 차는 중");
            c.Hp -= 5;
            int after = c.Hp;
            b.OnHit(t, c.Pos + new Vec2(2f, 0));
            for (float end = t + 1f; t < end; t += 0.05f) { g.Hp = g.MaxHp; b.Update(0.05f, t, c.Pos + new Vec2(2f, 0)); }
            Assert.LessOrEqual(c.Hp, after, "맞으면 회복이 멈춤");
        }

        /// <summary>스테고 꼬리치기(땅 찍기): 준비가 끝나는 순간 반경 안이면 피해 ×1.3, 그때 구르고 있으면 피함.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void SlamHitsInsideRadiusUnlessRolling(bool roll)
        {
            var g = NewGame();
            var c = g.Creatures.First(x => x.Def.Species == "Stegosaurus");
            var b = Brain(g, c);
            var player = c.Pos + new Vec2(2f, 0);
            b.OnHit(0f, player);
            int expect = CombatSystem.ReduceByArmor((int)System.Math.Round(c.Def.Damage * 1.3f), g.Gear.Armor);
            bool cast = false, landed = false;
            for (float t = 0.05f; t < 4f && !landed; t += 0.05f)
            {
                player = c.Pos + new Vec2(2f, 0);   // 붙어 있음
                if (b.Casting?.Type == SkillType.Slam)
                {
                    cast = true;
                    if (roll && t + 0.05f >= b.CastHitAt) g.Stamina.TryRoll();
                    float hp = g.Hp;
                    bool hitFrame = t >= b.CastHitAt;
                    int dealt = b.Update(0.05f, t, player);
                    if (hitFrame)
                    {
                        landed = true;
                        Assert.AreEqual(roll ? 0 : expect, dealt, roll ? "구르면 피함" : "땅 찍기 피해");
                        Assert.IsTrue(b.TakeEvent(out var e) && e == "slam");
                    }
                    continue;
                }
                b.Update(0.05f, t, player);
            }
            Assert.IsTrue(cast, "땅 찍기를 안 씀");
            Assert.IsTrue(landed, "땅 찍기가 안 끝남");
            Assert.IsNull(b.Casting);
        }

        /// <summary>트리케라톱스 돌진: 준비할 때 정한 방향으로 곧게 달린다 — 그 길에 서 있으면 맞고, 옆으로 비키면 안 맞는다.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ChargeFollowsLockedLane(bool sidestep)
        {
            var g = NewGame();
            var c = g.Creatures.First(x => x.Def.Species == "Triceratops");
            c.Pos = OpenLane(g);
            c.Spawn.X = c.Pos.X;   // 집도 옮김 (집에서 22m 넘게 멀어지면 쫓기를 그만둠)
            c.Spawn.Z = c.Pos.Z;
            var b = Brain(g, c);
            var player = c.Pos + new Vec2(7f, 0);
            b.OnHit(0f, player);
            int hits = 0;
            bool started = false, dashed = false;
            for (float t = 0.05f; t < 6f; t += 0.05f)
            {
                if (!started) player = c.Pos + new Vec2(7f, 0);   // 준비 전엔 거리를 유지(뒤로 물러남)
                if (b.Casting?.Type == SkillType.Charge && !started)
                {
                    started = true;
                    Assert.AreEqual(1f, b.CastDir.X, 0.01f, "나를 향해 방향을 정함");
                    if (sidestep) player += new Vec2(0, 5f);   // 경고를 보고 옆으로 비킴
                }
                if (started && b.Casting != null && !b.Winding) dashed = true;
                int d = b.Update(0.05f, t, player);
                if (started && d > 0) hits++;
                if (started && b.Casting == null) break;
            }
            Assert.IsTrue(started && dashed, "돌진을 안 함");
            Assert.AreEqual(sidestep ? 0 : 1, hits, sidestep ? "비키면 안 맞음" : "길에 있으면 한 번 맞음");
        }

        /// <summary>우두머리 랩터 포효: 싸움이 시작되면 주변 랩터를 불러 같이 덤비게 한다.</summary>
        [Test]
        public void RoarCallsNearbyAllies()
        {
            var g = NewGame();
            var alpha = g.Creatures.First(x => x.Def.Species == "AlphaRaptor");
            var pack = g.Creatures.Where(x => x.Def.Species == "Velociraptor" && Vec2.Distance(x.Pos, alpha.Pos) < 14f).ToList();
            Assert.IsNotEmpty(pack, "근처에 랩터 무리가 있어야 함");
            var b = Brain(g, alpha);
            var player = alpha.Pos + new Vec2(1.5f, 0);
            var events = new List<string>();
            for (float t = 0.05f; t < 3f; t += 0.05f)
            {
                b.Update(0.05f, t, player);
                if (b.TakeEvent(out var e)) events.Add(e);
            }
            CollectionAssert.Contains(events, "roar");
            Assert.IsTrue(pack.All(r => r.Angry), "무리가 모두 화남");
            var other = Brain(g, pack[0]);
            other.Update(0.05f, 3f, alpha.Pos + new Vec2(30f, 0));   // 멀리 있어도 부름을 들으면 쫓아옴
            Assert.AreEqual(CreatureBrain.Mode.Chase, other.Current);
        }

        /// <summary>화산 트리케라톱스 격노: 체력 40% 아래에서 한 번.</summary>
        [Test]
        public void EnrageBelowHpThreshold()
        {
            var g = NewGame();
            var c = g.Creatures.First(x => x.Def.Species == "VolcanicTrike");
            var b = Brain(g, c);
            b.Update(0.05f, 0.05f, c.Pos + new Vec2(40, 0));
            Assert.IsFalse(b.Enraged);
            c.Hp = (int)(c.Def.Hp * 0.3f);
            b.Update(0.05f, 0.1f, c.Pos + new Vec2(40, 0));
            Assert.IsTrue(b.Enraged);
            Assert.IsTrue(b.TakeEvent(out var e) && e == "enrage");
            b.Update(0.05f, 0.15f, c.Pos + new Vec2(40, 0));
            Assert.IsFalse(b.TakeEvent(out _), "격노는 한 번만");
        }
    }
}
