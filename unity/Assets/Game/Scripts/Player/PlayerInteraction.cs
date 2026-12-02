using Horango.Core;
using Horango.Fx;
using Horango.UI;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>상호작용: 앞에 있는 캘 것·상자 찾기와 안내 문구, 캐기 동작. (나중에 작업대 E도 여기)</summary>
    public sealed class PlayerInteraction
    {
        readonly PlayerController p;

        public PlayerInteraction(PlayerController controller) => p = controller;

        /// <summary>가까운 상자 또는 바라보는 쪽의 캘 것. 안내 문구를 돌려준다 (없으면 null).</summary>
        public string Find(out NodeState node, out Building chest)
        {
            var s = p.State;
            node = null;
            chest = null;
            foreach (var b in s.Buildings.Values)
                if (b.Storage != null && Vec2.Distance(p.Pos, b.Center) < 1.7f) { chest = b; return "E  보관 상자 열기"; }

            float reach = s.Data.Player.ReachRange;
            float best = float.MaxValue;
            var f = p.Facing;
            foreach (var n in s.Nodes.Values)
            {
                if (n.Depleted) continue;
                var to = new Vec2(n.Spawn.X, n.Spawn.Z) - p.Pos;
                float dist = to.Length;
                if (dist > reach + 0.6f) continue;
                float facing = dist > 0.01f ? (to.X * f.X + to.Z * f.Z) / dist : 1f;
                float score = dist - facing * 0.8f;
                if (score < best) { best = score; node = n; }
            }
            if (node == null) return null;
            int power = s.Gear.ToolPower(node.Def.Tool, out var tool);
            string verb = node.Def.Tool == ToolType.Axe ? "베기" : node.Def.Tool == ToolType.Pick ? "캐기" : "따기";
            string with = tool != null ? $" ({tool.Name})" : node.Def.Tool != ToolType.None ? " (맨손)" : "";
            if (power < node.Def.MinPower) return $"{node.Def.Name} — {(node.Def.Tool == ToolType.Pick ? "곡괭이" : "도끼")}가 필요해요";
            return $"E  {node.Def.Name} {verb}{with}";
        }

        public void StartGather(NodeState node)
        {
            var to = new Vec2(node.Spawn.X, node.Spawn.Z) - p.Pos;
            p.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
            p.Apply();
            string clip = node.Def.Tool == ToolType.None ? "PickUp" : "1H_Melee_Attack_Chop";
            float dur = p.View.OneShot(clip, 1.5f);
            int id = node.Id;
            p.ScheduleHit(Time.time + dur * (node.Def.Tool == ToolType.None ? 0.5f : 0.45f), () =>
            {
                var r = p.State.Gathering.Gather(id);
                var go = p.World.NodeObjects.TryGetValue(id, out var o) ? o : null;
                var at = go != null ? go.transform.position + Vector3.up * 1.4f : p.transform.position + Vector3.up * 1.6f;
                if (!r.Ok) { if (!string.IsNullOrEmpty(r.Message)) p.Hud.Toast(r.Message, UiKit.Bad); return; }
                Chips.Burst(at - Vector3.up * 0.6f, node.Def.Kind.StartsWith("tree") ? new Color(0.55f, 0.4f, 0.25f) : node.Def.Kind == "bush" ? new Color(0.4f, 0.65f, 0.3f) : new Color(0.6f, 0.6f, 0.6f));
                if (r.Finished) p.ReportGain(r.Gained, at);
                else p.Hud.Float(at, new string('•', Mathf.Max(1, node.Hp)), new Color(1f, 1f, 1f, 0.8f), 18);
            });
        }
    }
}
