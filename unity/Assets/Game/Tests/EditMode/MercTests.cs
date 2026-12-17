using System.IO;
using System.Linq;
using NUnit.Framework;
using Horango.Core;

namespace Horango.Tests
{
    /// <summary>C3 용병: 숙소·고용·동행 인원(기지 등급), 무기·갑옷 등급과 스킬, 같이 싸우기, 적이 용병을 노림, 쓰러짐·복귀, 치유, 저장.</summary>
    public class MercTests
    {
        static GameData data;
        static GameData Data => data ??= GameData.Parse(File.ReadAllText("Assets/Game/Resources/Data/game_data.json"));

        static GameState NewGame() => GameState.NewGame(Data, IslandGenerator.Generate());

        static void Give(GameState g, System.Collections.Generic.IReadOnlyDictionary<string, int> items)
        {
            foreach (var kv in items) Assert.AreEqual(0, g.Inventory.Add(kv.Key, kv.Value), kv.Key);
        }

        /// <summary>모닥불 옆에 건물을 짓고, 그 옆에 선다.</summary>
        static void Build(GameState g, string type, int dx)
        {
            var c = g.Island.Field.Camp;
            var (x, z) = g.Map.NearestFree((int)c.X + dx, (int)c.Z + 2);
            g.Construction.AddBuilding(type, x, z, 0);
            g.PlayerPos = new Vec2(x + 0.5f, z - 1.0f);
        }

        static MercState Hire(GameState g, string id)
        {
            Give(g, Data.Mercs.First(m => m.Id == id).Hire);
            var r = g.Merc.Hire(id);
            Assert.IsTrue(r.Ok, r.Message);
            return g.Merc.Get(id);
        }

        [Test]
        public void HireNeedsLodgeNearbyAndMaterials()
        {
            var g = NewGame();
            Assert.IsFalse(g.Merc.CanHire("warrior", out var why));
            StringAssert.Contains("숙소", why);
            Build(g, "merc_lodge", 3);
            Assert.IsFalse(g.Merc.CanHire("warrior", out why));
            Assert.AreEqual("재료가 모자라요", why);
            var w = Hire(g, "warrior");
            Assert.IsTrue(w.Active, "기지 0단계 = 1명 같이 다님");
            Assert.AreEqual(g.Merc.MaxHp(w), w.Hp);
            var a = Hire(g, "archer");
            Assert.IsFalse(a.Following, "자리가 없으면 숙소에서 기다림");
            Assert.IsFalse(g.Merc.SetFollowing("archer", true).Ok);

            Build(g, "workbench", -3);
            Build(g, "stone_forge", 6);
            Assert.AreEqual(2, g.Base.Level);
            Assert.AreEqual(2, g.Merc.Slots);
            Assert.IsTrue(g.Merc.SetFollowing("archer", true).Ok);
            Assert.AreEqual(2, g.Merc.Active.Count());
        }

        [Test]
        public void WeaponTierNeedsBaseLevelAndUnlocksSkill()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var w = Hire(g, "warrior");
            var taunt = w.Def.Skills.First(s => s.Type == MercSkillType.Taunt);
            Assert.IsFalse(g.Merc.Unlocked(w, taunt));
            Give(g, Data.MercRules.WeaponStep(2).In);
            Assert.IsFalse(g.Merc.CanUpgrade("warrior", true, out var why));
            StringAssert.Contains("기지 2단계", why);

            Build(g, "workbench", -3);
            Build(g, "stone_forge", 6);
            Build(g, "merc_lodge", 9);   // 숙소 옆에 서려고 하나 더
            int before = g.Merc.Damage(w);
            var r = g.Merc.Upgrade("warrior", true);
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("도발", r.Message);
            Assert.IsTrue(g.Merc.Unlocked(w, taunt));
            Assert.Greater(g.Merc.Damage(w), before);

            Give(g, Data.MercRules.ArmorStep(2).In);
            int hp = g.Merc.MaxHp(w);
            Assert.IsTrue(g.Merc.Upgrade("warrior", false).Ok);
            Assert.Greater(g.Merc.MaxHp(w), hp);
            Assert.Greater(g.Merc.Score(w), 0);
        }

        [Test]
        public void MercAttacksPlayersTarget()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var w = Hire(g, "warrior");
            var raptor = g.Creatures.First(c => c.Def.Species == "Velociraptor");
            g.PlayerPos = raptor.Pos + new Vec2(3f, 0);
            w.Pos = raptor.Pos + new Vec2(3f, 1f);
            var b = new MercBrain(w, g);
            int hits = 0;
            for (float t = 0.05f; t < 4f && !raptor.Dead; t += 0.05f)
            {
                b.Update(0.05f, t, g.PlayerPos, raptor);
                hits += b.Events.Count(e => e.Kind == MercBrain.EventKind.Hit && e.Result.Ok);
            }
            Assert.Greater(hits, 0, "내 타겟을 때림");
            Assert.Less(raptor.Hp, raptor.Def.Hp);
            Assert.IsTrue(raptor.Angry);
        }

        [Test]
        public void TauntMakesCreaturesBiteTheWarrior()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var w = Hire(g, "warrior");
            w.WeaponTier = 2;   // 도발 열림
            var raptor = g.Creatures.First(c => c.Def.Species == "Velociraptor");
            raptor.Angry = true;
            w.Pos = raptor.Pos + new Vec2(1.5f, 0);
            g.PlayerPos = raptor.Pos + new Vec2(4f, 0);
            var mb = new MercBrain(w, g);
            for (float t = 0.05f; t < 0.5f && raptor.Focus == null; t += 0.05f) mb.Update(0.05f, t, g.PlayerPos, null);
            Assert.AreEqual(w, raptor.Focus, "도발하면 나를 노림");

            var cb = new CreatureBrain(raptor, g, 1f, 1f) { Radius = 0.6f };
            float hp = g.Hp, mhp = w.Hp;
            for (float t = 0.05f; t < 3f; t += 0.05f) cb.Update(0.05f, t, g.PlayerPos);
            Assert.Less(w.Hp, mhp, "전사가 물림");
            Assert.AreEqual(hp, g.Hp, "주인공은 안 물림");
        }

        [Test]
        public void DownedMercRestsThenRejoins()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var w = Hire(g, "warrior");
            var trex = g.Creatures.First(c => c.Def.Species == "Trex");
            trex.Focus = w;
            for (int i = 0; i < 50 && !w.Down; i++) g.Combat.CreatureHitsMerc(trex, w, 3f);
            Assert.IsTrue(w.Down);
            Assert.IsFalse(w.Active);
            Assert.IsNull(trex.Focus, "쓰러진 용병은 노리지 않음");
            g.Merc.Tick(Data.MercRules.Rest - 1f);
            Assert.IsTrue(w.Down);
            g.Merc.Tick(2f);
            Assert.IsTrue(w.Active, "쉬고 다시 합류");
            Assert.AreEqual(g.Merc.MaxHp(w), w.Hp);
        }

        [Test]
        public void HealerHealsWoundedPlayer()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var h = Hire(g, "healer");
            g.Hp = 40;
            h.Pos = g.PlayerPos + new Vec2(2f, 0);
            var b = new MercBrain(h, g);
            b.Update(0.05f, 0.05f, g.PlayerPos, null);
            var heal = b.Events.FirstOrDefault(e => e.Kind == MercBrain.EventKind.Heal);
            Assert.AreEqual(MercBrain.EventKind.Heal, heal.Kind);
            Assert.IsNull(heal.HealTarget, "주인공 치유");
            Assert.AreEqual(40 + h.Def.Heal, g.Hp, 0.01f);
        }

        [Test]
        public void MercsSurviveSaveAndLoad()
        {
            var g = NewGame();
            Build(g, "merc_lodge", 3);
            var w = Hire(g, "warrior");
            w.WeaponTier = 2;
            w.ArmorTier = 3;
            w.Hp = 50;
            var back = SaveData.FromJson(SaveData.From(g).ToJson()).Restore(Data, IslandGenerator.Generate());
            var w2 = back.Merc.Get("warrior");
            Assert.IsTrue(w2.Hired && w2.Following);
            Assert.AreEqual(2, w2.WeaponTier);
            Assert.AreEqual(3, w2.ArmorTier);
            Assert.AreEqual(50, w2.Hp, 0.01f);
            Assert.IsFalse(back.Merc.Get("archer").Hired);
        }
    }
}
