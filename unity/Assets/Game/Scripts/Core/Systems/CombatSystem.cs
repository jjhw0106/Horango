using System;

namespace Horango.Core
{
    /// <summary>전투: 공룡 때리기·물리기, 방어력 공식, 쓰러진 뒤 부활.</summary>
    public sealed class CombatSystem
    {
        readonly GameState s;
        internal CombatSystem(GameState state) => s = state;

        public CreatureState NearestCreature(Vec2 p, float range, bool aliveOnly = true)
        {
            CreatureState best = null;
            float bestD = range;
            foreach (var c in s.Creatures)
            {
                if (aliveOnly && c.Dead) continue;
                float d = Vec2.Distance(p, c.Pos);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        public ActionResult HitCreature(CreatureState c)
        {
            if (s.Dead || c == null || c.Dead) return ActionResult.Fail("");
            int dmg = s.Gear.AttackDamage;
            c.Hp -= dmg;
            c.Angry = true;
            var r = new ActionResult { Ok = true, Damage = dmg };
            if (c.Hp <= 0)
            {
                c.Hp = 0;
                c.Dead = true;
                c.RespawnAt = s.Time + c.Def.Respawn;
                r.Finished = true;
                r.Gained = s.Grant(c.Def.Drops);
            }
            s.RaiseCreatureChanged(c);
            return r;
        }

        /// <summary>짐승이 나를 문다. 방어력이 피해를 줄인다: 피해 × 25/(25+방어력).</summary>
        public int CreatureHitsPlayer(CreatureState c)
        {
            if (s.Dead || c.Dead) return 0;
            int dmg = ReduceByArmor(c.Def.Damage, s.Gear.Armor);
            if (dmg <= 0) return 0;
            s.Hp -= dmg;
            s.RaisePlayerHurt(dmg);
            if (s.Hp <= 0)
            {
                s.Hp = 0;
                s.Dead = true;
                s.RaisePlayerDied();
            }
            return dmg;
        }

        public static int ReduceByArmor(int damage, int armor) => damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(damage * 25.0 / (25.0 + armor)));

        /// <summary>쓰러진 뒤 가장 가까운 모닥불 옆에서 다시 일어난다 (가방은 그대로).</summary>
        public void Revive()
        {
            var fire = s.Crafting.NearestStation("campfire", s.PlayerPos, float.MaxValue);
            var at = fire != null ? fire.Center + new Vec2(1.2f, -1.2f) : s.Island.PlayerSpawn;
            var (fx, fz) = s.Map.NearestFree((int)Math.Floor(at.X), (int)Math.Floor(at.Z));
            s.PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
            s.Hp = s.MaxHp;
            s.Dead = false;
            foreach (var c in s.Creatures) c.Angry = false;
        }
    }
}
