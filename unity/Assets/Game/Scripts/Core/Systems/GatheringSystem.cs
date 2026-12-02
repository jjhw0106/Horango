namespace Horango.Core
{
    /// <summary>채집: 나무·바위·덤불 캐기 (도구 힘·필요 힘·드랍).</summary>
    public sealed class GatheringSystem
    {
        readonly GameState s;
        internal GatheringSystem(GameState state) => s = state;

        public NodeState NearestNode(Vec2 p, float range)
        {
            NodeState best = null;
            float bestD = range;
            foreach (var n in s.Nodes.Values)
            {
                if (n.Depleted) continue;
                float d = Vec2.Distance(p, new Vec2(n.Spawn.X, n.Spawn.Z));
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        public ActionResult Gather(int nodeId)
        {
            if (s.Dead) return ActionResult.Fail("");
            if (!s.Nodes.TryGetValue(nodeId, out var n) || n.Depleted) return ActionResult.Fail("이미 다 캤어요");
            int power = s.Gear.ToolPower(n.Def.Tool, out _);
            if (power < n.Def.MinPower)
                return ActionResult.Fail(n.Def.Tool == ToolType.Pick ? "더 좋은 곡괭이가 필요해요" : "더 좋은 도끼가 필요해요");
            n.Hp -= power;
            var r = new ActionResult { Ok = true, Damage = power };
            if (n.Hp <= 0)
            {
                n.Depleted = true;
                n.Hp = 0;
                n.RespawnAt = s.Time + n.Def.Respawn;
                s.Map.Clear(n.Spawn.CellX, n.Spawn.CellZ);
                r.Finished = true;
                r.Gained = s.Grant(n.Def.Drops);
            }
            s.RaiseNodeChanged(n);
            return r;
        }
    }
}
