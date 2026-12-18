using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>장비 스킬 (M11a): 스킬석을 룬 제단에서 낀 무기·방패에 새김(칸 수는 장비 단계), Q·R·G 로 쓰기 — 기력·쿨타임·모양별 판정·강화·점수·저장.</summary>
    public class SkillTests
    {
        static GameData Flat()
        {
            var d = GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));
            d.Player.DamageSpread = 0;
            d.Player.CritChance = 0;
            return d;
        }

        /// <summary>weapon 을 끼고 룬 제단 옆에 선 게임 (짐승은 멀리 치움).</summary>
        static GameState Ready(GameData d, string weapon = "stone_sword", string shield = null)
        {
            var g = GameState.NewGame(d, IslandGenerator.Generate());
            g.Inventory.Add(weapon, 1);
            Assert.IsTrue(g.Gear.Equip(weapon).Ok);
            if (shield != null) { g.Inventory.Add(shield, 1); Assert.IsTrue(g.Gear.Equip(shield).Ok); }
            var (x, z) = g.Map.NearestFree((int)g.PlayerPos.X + 2, (int)g.PlayerPos.Z);
            g.Construction.AddBuilding(RuneSystem.Altar, x, z, 0);
            g.PlayerPos = new Vec2(x + 0.5f, z - 1.2f);
            int n = 0;
            foreach (var c in g.Creatures) c.Pos = new Vec2(6 + 0.5f * n++, 6);
            return g;
        }

        static CreatureState Put(GameState g, int i, float dx, float dz)
        {
            var c = g.Creatures.Where(x => x.Def.Species == "Parasaurolophus" || x.Def.Species == "Velociraptor").ElementAt(i);
            c.Pos = g.PlayerPos + new Vec2(dx, dz);
            c.Hp = 9999;
            return c;
        }

        [Test]
        public void EverySkillHasAStoneAndAFamily()
        {
            var d = Flat();
            Assert.GreaterOrEqual(d.GearSkills.Count, 10);
            foreach (var k in d.GearSkills)
            {
                Assert.AreEqual(ItemKind.SkillStone, d.Item(k.Id)?.Kind, k.Id);
                Assert.IsNotEmpty(k.Families, k.Id);
                Assert.IsTrue(k.Shape == SkillShape.Buff ? k.Value > 0 && k.Duration > 0 : k.Damage > 0, k.Id);
                Assert.Greater(k.Cooldown, 0, k.Id);
            }
            // 무기 계열마다 새길 수 있는 스킬이 둘 이상 (칸이 둘이니까)
            foreach (var f in new[] { WeaponFamily.Sword, WeaponFamily.Spear, WeaponFamily.Hammer, WeaponFamily.Bow, WeaponFamily.Staff, WeaponFamily.Shield })
                Assert.GreaterOrEqual(d.GearSkills.Count(k => k.Families.Contains(f)), 2, f.ToString());
            Assert.IsEmpty(d.Validate(), string.Join("\n", d.Validate()));
        }

        [Test]
        public void SlotsFollowGearTier()
        {
            var d = Flat();
            Assert.AreEqual(1, GearSkillSystem.SlotsOf(d.Item("stone_sword")));
            Assert.AreEqual(2, GearSkillSystem.SlotsOf(d.Item("bone_obsidian_sword")));
            Assert.AreEqual(1, GearSkillSystem.SlotsOf(d.Item("wood_shield")));
            Assert.AreEqual(1, GearSkillSystem.SlotsOf(d.Item("lava_shield")));
            Assert.AreEqual(0, GearSkillSystem.SlotsOf(d.Item("hide_armor")));
            Assert.AreEqual(0, GearSkillSystem.SlotsOf(d.Item("stone_axe")), "생산도구는 스킬 칸 없음");
        }

        [Test]
        public void EngraveNeedsAltarAndMatchingFamily()
        {
            var g = Ready(Flat());
            g.Inventory.Add("skill_crescent", 1);
            g.Inventory.Add("skill_volley", 1);
            int score0 = g.Gear.Score;
            Assert.IsFalse(g.Gear.Use("skill_volley").Ok, "활 스킬은 검에 못 새김");
            Assert.AreEqual(1, g.Inventory.Count("skill_volley"));
            var near = g.PlayerPos;
            g.PlayerPos = near + new Vec2(30, 30);
            Assert.IsFalse(g.Gear.Use("skill_crescent").Ok, "제단에서 멀면 안 됨");
            g.PlayerPos = near;
            var r = g.Gear.Use("skill_crescent");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(0, g.Inventory.Count("skill_crescent"), "스킬석을 씀");
            Assert.AreEqual("skill_crescent", g.Skill.At(0)?.Id);
            Assert.IsNull(g.Skill.At(1), "1단계 무기는 한 칸");
            Assert.AreEqual(score0 + g.Data.GearSkill("skill_crescent").Score, g.Gear.Score, "새긴 스킬만큼 장비 점수");
            g.Inventory.Add("skill_crescent", 1);
            Assert.IsFalse(g.Gear.Use("skill_crescent").Ok, "같은 스킬은 두 번 못 새김");
        }

        [Test]
        public void FullWeaponPushesOutOldestAndShieldHasItsOwnSlot()
        {
            var g = Ready(Flat(), "bone_obsidian_sword", "wood_shield");
            foreach (var id in new[] { "skill_crescent", "skill_whirl", "skill_pierce", "skill_shield_bash" }) g.Inventory.Add(id, 1);
            Assert.IsTrue(g.Gear.Use("skill_crescent").Ok);
            Assert.IsTrue(g.Gear.Use("skill_whirl").Ok);
            Assert.AreEqual("skill_crescent", g.Skill.At(0).Id);
            Assert.AreEqual("skill_whirl", g.Skill.At(1).Id);
            Assert.IsTrue(g.Gear.Use("skill_pierce").Ok, "꽉 차면 가장 오래된 것을 밀어냄");
            CollectionAssert.AreEqual(new[] { "skill_whirl", "skill_pierce" }, g.Skill.On("bone_obsidian_sword").ToArray());
            Assert.IsTrue(g.Gear.Use("skill_shield_bash").Ok);
            Assert.AreEqual("skill_shield_bash", g.Skill.At(2).Id, "방패 스킬은 셋째 칸");
            // 무기를 바꾸면 그 무기의 스킬로 바뀜 (스킬은 장비에 남음)
            g.Inventory.Add("stone_spear", 1);
            Assert.IsTrue(g.Gear.Equip("stone_spear").Ok);
            Assert.IsNull(g.Skill.At(0));
            Assert.IsTrue(g.Gear.Equip("bone_obsidian_sword").Ok);
            Assert.AreEqual("skill_whirl", g.Skill.At(0).Id);
        }

        [Test]
        public void UseSpendsStaminaAndStartsCooldown()
        {
            var g = Ready(Flat());
            g.Inventory.Add("skill_crescent", 1);
            Assert.IsNotNull(g.Skill.WhyNot(0), "안 새겼으면 못 씀");
            Assert.IsTrue(g.Gear.Use("skill_crescent").Ok);
            var k = g.Skill.At(0);
            float st0 = g.Stamina.Value;
            Assert.IsNull(g.Skill.WhyNot(0));
            Assert.AreSame(k, g.Skill.Begin(0));
            Assert.AreEqual(st0 - k.Stamina, g.Stamina.Value, 0.01f);
            Assert.Greater(g.Skill.CooldownLeft(k), k.Cooldown - 0.1f);
            Assert.IsNull(g.Skill.Begin(0), "쿨타임 중엔 못 씀");
            g.Time += k.Cooldown + 0.1f;
            Assert.AreEqual(0, g.Skill.CooldownLeft(k), 0.001f);
            Assert.IsNotNull(g.Skill.Begin(0));
        }

        [Test]
        public void ArcHitsFrontOnlyAndCircleHitsAllAround()
        {
            var g = Ready(Flat(), "bone_obsidian_sword");
            var front = Put(g, 0, 0, 2f);
            var side = Put(g, 1, 1.4f, 1.4f);
            var back = Put(g, 2, 0, -2f);
            int hp = back.Hp;
            var arc = g.Data.GearSkill("skill_crescent");
            var hits = g.Skill.Resolve(arc, g.PlayerPos, new Vec2(0, 1));
            CollectionAssert.AreEquivalent(new[] { front, side }, hits.Select(h => h.Creature).ToArray(), "부채꼴은 앞쪽만");
            Assert.AreEqual(hp, back.Hp);
            Assert.Greater(hits[0].Result.Damage, g.Gear.AttackDamage, "공격력의 1.6배");
            Assert.Greater(front.BleedLeft, 0, "반월 베기는 반드시 피를 흘리게 함");
            var ring = g.Data.GearSkill("skill_whirl");
            var all = g.Skill.Resolve(ring, g.PlayerPos, new Vec2(0, 1));
            Assert.AreEqual(3, all.Count, "회전 베기는 둘레 모두");
        }

        [Test]
        public void LineBlastAndVolleyPickTheRightFoes()
        {
            var g = Ready(Flat(), "bone_obsidian_sword");
            var a = Put(g, 0, 0, 2f);
            var b = Put(g, 1, 0.2f, 4.2f);
            var off = Put(g, 2, 3f, 3f);
            var line = g.Data.GearSkill("skill_pierce");
            var hits = g.Skill.Resolve(line, g.PlayerPos, new Vec2(0, 1));
            CollectionAssert.AreEquivalent(new[] { a, b }, hits.Select(h => h.Creature).ToArray(), "꿰뚫기는 한 줄");
            // 폭발: 겨눈 적 둘레만
            var far = Put(g, 3, 0, 8.8f);
            var blast = g.Data.GearSkill("skill_fire_burst");
            var burned = g.Skill.Resolve(blast, g.PlayerPos, new Vec2(0, 1), far);
            CollectionAssert.AreEquivalent(new[] { far }, burned.Select(h => h.Creature).ToArray());
            Assert.Greater(far.BurnLeft, 0);
            // 여러 적 쏘기: 가까운 셋까지
            var volley = g.Data.GearSkill("skill_volley");
            var shot = g.Skill.Resolve(volley, g.PlayerPos, new Vec2(0, 1));
            Assert.AreEqual(volley.Count, shot.Count);
            Assert.IsFalse(shot.Any(h => h.Creature == far), "가장 먼 적은 빠짐");
            Assert.IsNotNull(off);
        }

        [Test]
        public void BuffsRaiseAttackAndCutDamageForAWhile()
        {
            var g = Ready(Flat(), "stone_sword", "wood_shield");
            g.Inventory.Add("skill_war_cry", 1);
            g.Inventory.Add("skill_iron_wall", 1);
            Assert.IsTrue(g.Gear.Use("skill_war_cry").Ok);
            Assert.IsTrue(g.Gear.Use("skill_iron_wall").Ok);
            int dmg0 = g.Gear.AttackDamage;
            var cry = g.Skill.Begin(0);
            Assert.AreEqual(SkillBuff.Attack, cry.Buff);
            Assert.Greater(g.Gear.AttackDamage, dmg0, "전투 함성 동안 공격력이 오름");
            Assert.AreEqual(0, g.Skill.GuardBuff, 0.001f);
            var wall = g.Skill.Begin(2);
            Assert.AreEqual(wall.Value, g.Skill.GuardBuff, 0.001f);
            g.Time += cry.Duration + 0.2f;
            Assert.AreEqual(dmg0, g.Gear.AttackDamage, "끝나면 원래대로");
            Assert.AreEqual(0, g.Skill.GuardBuff, 0.001f);
        }

        [Test]
        public void SkillAnyDropsARealStoneAndSkillsSurviveSave()
        {
            var g = Ready(Flat(), "bone_obsidian_sword");
            for (int i = 0; i < 20; i++)
            {
                var id = g.Resolve(GameData.AnySkill);
                Assert.AreEqual(ItemKind.SkillStone, g.Data.Item(id)?.Kind, id);
            }
            g.Inventory.Add("skill_whirl", 1);
            g.Inventory.Add("skill_pierce", 1);
            Assert.IsTrue(g.Gear.Use("skill_whirl").Ok);
            Assert.IsTrue(g.Gear.Use("skill_pierce").Ok);
            var back = SaveData.FromJson(SaveData.From(g).ToJson()).Restore(g.Data, IslandGenerator.Generate());
            CollectionAssert.AreEqual(new[] { "skill_whirl", "skill_pierce" }, back.Skill.On("bone_obsidian_sword").ToArray());
            Assert.AreEqual(g.Gear.Score, back.Gear.Score);
        }
    }
}
