namespace Horango.Core
{
    /// <summary>
    /// 채집: 나무·바위·덤불 캐기. 생산도구 칸에 맞는 도구(나무=도끼, 바위=곡괭이)가 있으면 그 도구로 치고
    /// 피해 = 도구 공격력 × 배율(기본 4), 없으면 맨손 피해. 검은 바위처럼 MinPower가 있으면 그만큼 센 도구가 있어야 한다.
    /// </summary>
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

        /// <summary>이 캘 것을 칠 때 손에 들 도구 (생산도구 칸에서 종류가 맞는 것). null = 맨손.</summary>
        public ItemDef ToolFor(NodeDef node) => node.Tool == ToolType.None ? null : s.Gear.ToolIn(node.Tool);

        /// <summary>한 번 칠 때 피해.</summary>
        public int HitDamage(NodeDef node, out ItemDef tool)
        {
            tool = ToolFor(node);
            return tool != null ? s.Gear.ToolDamage(tool) : s.Data.Player.HandDamage;
        }

        /// <summary>캘 수 있나 (더 센 도구가 필요하면 이유를 돌려줌).</summary>
        public bool CanGather(NodeDef node, out string why)
        {
            why = null;
            if (node.MinPower <= 1) return true;
            var tool = ToolFor(node);
            if (tool != null && tool.Power >= node.MinPower) return true;
            why = $"생산도구 칸에 {s.Data.ToolName(node.Tool)}가 있어야 캘 수 있어요";
            return false;
        }

        public ActionResult Gather(int nodeId)
        {
            if (s.Dead) return ActionResult.Fail("");
            if (!s.Nodes.TryGetValue(nodeId, out var n) || n.Depleted) return ActionResult.Fail("이미 다 캤어요");
            if (!CanGather(n.Def, out var why)) return ActionResult.Fail(why);
            int dmg = HitDamage(n.Def, out var tool);
            n.Hp -= dmg;
            var r = new ActionResult { Ok = true, Damage = dmg, Bonus = tool != null };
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
