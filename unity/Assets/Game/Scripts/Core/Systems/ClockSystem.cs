using System;

namespace Horango.Core
{
    /// <summary>시간: 매 프레임 진행 — 체력 회복(모닥불 근처는 빠름, 기지 등급이 높을수록 더), 다 캔 자원·쓰러진 공룡 다시 나타남.</summary>
    public sealed class ClockSystem
    {
        readonly GameState s;
        internal ClockSystem(GameState state) => s = state;

        public float HealRateAt(Vec2 p)
        {
            float rate = s.Data.Player.Regen;
            foreach (var b in s.Buildings.Values)
            {
                var def = s.Data.Building(b.Type);
                if (def == null || def.Heal <= 0) continue;
                if (Vec2.Distance(p, b.Center) <= 5f) rate = Math.Max(rate, def.Heal * s.Base.HealMultiplier);
            }
            return rate;
        }

        public void Tick(float dt)
        {
            s.Time += dt;
            s.Stamina.Tick(dt);
            s.Ranged.Tick(dt);
            s.Merc.Tick(dt);
            s.Combat.TickStatus(dt);
            s.Rune.Tick(dt);
            s.Regions.TickDungeon();
            if (!s.Dead && s.Hp < s.MaxHp) s.Hp = Math.Min(s.MaxHp, s.Hp + HealRateAt(s.PlayerPos) * dt);

            foreach (var n in s.Nodes.Values)
            {
                if (!n.Depleted || s.Time < n.RespawnAt) continue;
                int cx = n.Spawn.CellX, cz = n.Spawn.CellZ;
                bool playerThere = Movement.CellTouchesBox(cx, cz, s.PlayerPos, Movement.PlayerRadius + 0.2f);
                if (s.Map.OccupantAt(cx, cz) != 0 || playerThere) { n.RespawnAt = s.Time + 10; continue; }
                n.Depleted = false;
                n.Hp = n.Def.Hp;
                s.Map.Occupy(cx, cz, n.Id);
                s.RaiseNodeChanged(n);
            }
            foreach (var c in s.Creatures)
            {
                if (!c.Dead || s.Time < c.RespawnAt) continue;
                c.Dead = false;
                c.Hp = c.Def.Hp;
                c.Angry = false;
                c.Pos = new Vec2(c.Spawn.X, c.Spawn.Z);
                s.RaiseCreatureChanged(c);
            }
        }
    }
}
