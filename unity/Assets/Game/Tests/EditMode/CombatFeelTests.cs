using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>전투 손맛 (M9): 계열별 마무리 일격, 상태 이상(출혈·기절·화상), 밀쳐내기, 방패 막기·받아치기.</summary>
    public class CombatFeelTests
    {
        /// <summary>피해 흔들림·치명타를 끈 데이터 (비교가 흔들리지 않게).</summary>
        static GameData Flat()
        {
            var d = GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));
            d.Player.DamageSpread = 0;
            d.Player.CritChance = 0;
            return d;
        }

        static GameState Game(GameData d) => GameState.NewGame(d, IslandGenerator.Generate());

        static CreatureState Foe(GameState g, string species = "Stegosaurus")
        {
            var c = g.Creatures.First(x => x.Def.Species == species);
            g.PlayerPos = c.Pos + new Vec2(0, -2f);
            g.PlayerFacing = new Vec2(0, 1);
            return c;
        }

        [Test]
        public void LastHitOfComboIsFinisher()
        {
            var g = Game(Flat());
            var sword = g.Data.Item("stone_sword");
            Assert.IsFalse(g.Combat.HitInfoFor(sword, 0).Finisher);
            Assert.IsFalse(g.Combat.HitInfoFor(sword, 1).Finisher);
            var f = g.Combat.HitInfoFor(sword, 2);
            Assert.IsTrue(f.Finisher, "검 3타째");
            Assert.Greater(f.Mult, 1.2f);
            Assert.IsTrue(g.Combat.HitInfoFor(sword, 5).Finisher, "6타째도 (3타 반복)");
            var hammer = g.Combat.HitInfoFor(g.Data.Item("stone_hammer"), 1);
            Assert.IsTrue(hammer.Finisher);
            Assert.AreEqual(StatusEffect.Stun, hammer.Status);
            Assert.AreEqual(StatusEffect.Burn, g.Combat.HitInfoFor(g.Data.Item("lava_spear"), 0).Status, "용암 무기는 화상");
            Assert.IsFalse(g.Combat.HitInfoFor(null, 3).Finisher, "맨손은 마무리 없음");
        }

        [Test]
        public void HammerFinisherHitsHarderStunsAndKnocksBack()
        {
            var g = Game(Flat());
            var c = Foe(g);
            int hp0 = c.Hp;
            var plain = g.Combat.HitCreature(c, 20);
            var pos0 = c.Pos;
            var fin = g.Combat.HitCreature(c, 20, g.Combat.HitInfoFor(g.Data.Item("stone_hammer"), 1));
            Assert.IsTrue(fin.Finisher);
            Assert.AreEqual(20, plain.Damage);
            Assert.AreEqual(34, fin.Damage, "×1.7");
            Assert.AreEqual(StatusEffect.Stun, fin.Status);
            Assert.Greater(c.StunLeft, 1f);
            Assert.Greater(Vec2.Distance(c.Pos, g.PlayerPos), Vec2.Distance(pos0, g.PlayerPos) + 0.5f, "밀려남");
            g.Clock.Tick(2f);
            Assert.IsFalse(c.Stunned, "기절은 풀림");
        }

        [Test]
        public void StunnedCreatureDoesNotAttack()
        {
            var g = Game(Flat());
            var c = Foe(g, "Velociraptor");
            g.PlayerPos = c.Pos + new Vec2(0, 1.2f);
            var brain = new CreatureBrain(c, g, 2f, 1f);
            c.StunLeft = 5f;
            int dealt = 0;
            for (int i = 0; i < 120; i++) dealt += brain.Update(1 / 30f, i / 30f, g.PlayerPos);
            Assert.AreEqual(0, dealt, "기절한 동안은 물지 않음");
        }

        [Test]
        public void BleedTicksAndCanKill()
        {
            var g = Game(Flat());
            var c = Foe(g, "Parasaurolophus");
            g.Combat.Apply(c, StatusEffect.Bleed, 20);   // 20 × 0.45 = 9 피해를 4초 동안
            int hp0 = c.Hp;
            int ticks = 0;
            var seen = StatusEffect.None;
            g.CreatureDot += (_, n, e) => { ticks += n; seen = e; };
            for (int i = 0; i < 50; i++) g.Clock.Tick(0.1f);
            Assert.AreEqual(9, hp0 - c.Hp, "출혈 합계");
            Assert.AreEqual(9, ticks);
            Assert.AreEqual(StatusEffect.Bleed, seen);
            c.Hp = 2;
            int meat0 = g.Inventory.Count("meat_raw");
            g.Combat.Apply(c, StatusEffect.Burn, 40);
            for (int i = 0; i < 40 && !c.Dead; i++) g.Clock.Tick(0.1f);
            Assert.IsTrue(c.Dead, "화상으로 쓰러짐");
            Assert.Greater(g.Inventory.Count("meat_raw"), meat0, "지속 피해로 잡아도 전리품");
        }

        [Test]
        public void ShieldBlocksFromFrontAndCostsStamina()
        {
            var g = Game(Flat());
            g.Inventory.Add("wood_shield", 1);
            Assert.IsFalse(g.Combat.CanBlock, "방패 없으면 못 막음");
            Assert.IsTrue(g.Gear.Equip("wood_shield").Ok);
            var c = Foe(g);
            g.Hp = g.MaxHp;
            int open = g.Combat.CreatureHitsPlayer(c);
            g.Hp = g.MaxHp;
            g.Combat.SetBlocking(true);
            g.Time += 1.0;   // 받아치기 시간 지남
            float st0 = g.Stamina.Value;
            int blocked = g.Combat.CreatureHitsPlayer(c);
            Assert.Less(blocked, open * 0.5f, $"막으면 크게 줄어듦 ({open} → {blocked})");
            Assert.Less(g.Stamina.Value, st0, "기력 씀");
            g.PlayerFacing = new Vec2(0, -1);   // 등 뒤에서 맞음
            Assert.AreEqual(open, g.Combat.CreatureHitsPlayer(c), "뒤에서 오면 못 막음");
            g.PlayerFacing = new Vec2(0, 1);
            g.Stamina.Value = 0;
            Assert.AreEqual(open, g.Combat.CreatureHitsPlayer(c), "기력이 없으면 밀림");
            Assert.IsFalse(g.Blocking);
        }

        [Test]
        public void EarlyBlockParriesAndCounterHitsHarder()
        {
            var g = Game(Flat());
            g.Inventory.Add("wood_shield", 1);
            g.Gear.Equip("wood_shield");
            var c = Foe(g);
            bool parried = false;
            g.Parried += _ => parried = true;
            g.Combat.SetBlocking(true);
            Assert.AreEqual(0, g.Combat.CreatureHitsPlayer(c), "막 들어 올린 방패 = 받아치기");
            Assert.IsTrue(parried);
            Assert.Greater(c.StunLeft, 1f, "상대 기절");
            var r = g.Combat.HitCreature(c, 20);
            Assert.IsTrue(r.Counter);
            Assert.AreEqual(36, r.Damage, "받아치기 뒤 한 방 ×1.8");
            Assert.IsFalse(g.Combat.HitCreature(c, 20).Counter, "한 번만");
        }

        [Test]
        public void BowPutsShieldAwaySoNoBlock()
        {
            var g = Game(Flat());
            g.Inventory.Add("wood_shield", 1);
            g.Inventory.Add("wood_bow", 1);
            g.Gear.Equip("wood_shield");
            Assert.IsTrue(g.Combat.CanBlock);
            g.Gear.Equip("wood_bow");
            Assert.IsFalse(g.Combat.CanBlock, "활(두 손)이면 방패는 가방");
            g.Combat.SetBlocking(true);
            Assert.IsFalse(g.Blocking);
        }

        [Test]
        public void BossIsNotKnockedAndStunsBriefly()
        {
            var g = Game(Flat());
            var c = Foe(g, "TyrantKing");
            var pos0 = c.Pos;
            g.Combat.HitCreature(c, 20, g.Combat.HitInfoFor(g.Data.Item("stone_hammer"), 1));
            Assert.Less(Vec2.Distance(pos0, c.Pos), 0.01f, "우두머리는 안 밀림");
            Assert.Less(c.StunLeft, 0.6f, "우두머리 기절은 짧게");
            Assert.Greater(c.StunLeft, 0f);
        }
    }
}
