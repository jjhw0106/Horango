using Horango.Core;
using Horango.Fx;
using Horango.UI;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 상호작용: 앞에 있는 캘 것·상자 찾기와 안내 문구, 캐기 동작(생산도구 자동 바꿔 들기), 작업대 근처 제작 안내.
    /// </summary>
    public sealed class PlayerInteraction
    {
        readonly PlayerController p;

        public PlayerInteraction(PlayerController controller) => p = controller;

        /// <summary>바로 앞의 출정 문(마을)·화톳불(사냥터) — E 로 지역 창.</summary>
        public Building Departure { get; private set; }

        /// <summary>가까운 상자 또는 바라보는 쪽의 캘 것. 안내 문구를 돌려준다 (없으면 null).</summary>
        public string Find(out NodeState node, out Building chest)
        {
            var s = p.State;
            node = null;
            chest = null;
            Departure = null;
            foreach (var b in s.Buildings.Values)
                if (b.Storage != null && Vec2.Distance(p.Pos, b.Center) < 1.7f) { chest = b; return "E  보관 상자 열기"; }
            var dep = s.Regions.Departure(p.Pos);
            if (dep != null && Vec2.Distance(p.Pos, dep.Center) < 2.3f)
            {
                Departure = dep;
                return s.InVillage ? "E  출정 문 — 사냥터 고르기" : "E  화톳불 — 마을로 돌아가기";
            }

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
            if (!s.Gathering.CanGather(node.Def, out var why)) return $"{node.Def.Name} — {why}";
            int dmg = s.Gathering.HitDamage(node.Def, out var tool);
            string verb = node.Def.Tool == ToolType.Axe ? "베기" : node.Def.Tool == ToolType.Pick ? "캐기" : "따기";
            string with = tool != null ? $" ({tool.Name} ×{s.Data.Player.ToolBonus:0.#})" : node.Def.Tool != ToolType.None ? " (맨손)" : "";
            return $"E  {node.Def.Name} {verb}{with}";
        }

        /// <summary>작업대·화로·모루·모닥불 가까이면 "C 제작" 안내 (제작은 원래대로 C로 어디서나 연다).</summary>
        public string StationHint()
        {
            var s = p.State;
            Building best = null;
            float bestD = s.Data.Player.StationRange;
            foreach (var b in s.Buildings.Values)
            {
                var st = s.Data.Building(b.Type)?.Station;
                if (st == null) continue;
                float d = Vec2.Distance(p.Pos, b.Center);
                if (d <= bestD) { bestD = d; best = b; }
            }
            if (best == null) return null;
            string station = s.Data.Building(best.Type).Station;
            int n = 0;
            foreach (var r in s.Data.Recipes) if (r.Station == station) n++;
            return $"C  제작 — {s.Data.NameOf(best.Type)} ({n}가지)";
        }

        public void StartGather(NodeState node)
        {
            var to = new Vec2(node.Spawn.X, node.Spawn.Z) - p.Pos;
            p.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
            p.Apply();
            var tool = p.State.Gathering.ToolFor(node.Def);
            bool pick = node.Def.Tool == ToolType.None;
            string clip = pick ? "PickUp" : tool != null ? "1H_Melee_Attack_Chop" : "Unarmed_Melee_Attack_Punch_A";
            float dur = p.View.OneShot(clip, 1.5f);
            // 생산도구 자동 바꿔 들기: 맞는 도구가 있으면 그 도구, 없으면 빈손 (끝나면 무기로 돌아감)
            p.View.HoldFor(tool?.Id, dur + 0.3f);
            int id = node.Id;
            p.ScheduleHit(Time.time + dur * (pick ? 0.5f : 0.45f), () =>
            {
                var r = p.State.Gathering.Gather(id);
                var go = p.World.NodeObjects.TryGetValue(id, out var o) ? o : null;
                var at = go != null ? go.transform.position + Vector3.up * 1.4f : p.transform.position + Vector3.up * 1.6f;
                if (!r.Ok) { if (!string.IsNullOrEmpty(r.Message)) { p.Hud.Toast(r.Message, UiKit.Bad); Sfx.Play("error"); } return; }
                Sfx.Play(pick ? "pick" : node.Def.Kind.StartsWith("tree") ? "chop" : "mine", r.Bonus ? 1f : 0.8f);
                Chips.Burst(at - Vector3.up * 0.6f, node.Def.Kind.StartsWith("tree") ? new Color(0.55f, 0.4f, 0.25f) : node.Def.Kind == "bush" ? new Color(0.4f, 0.65f, 0.3f) : new Color(0.6f, 0.6f, 0.6f));
                if (r.Finished) p.ReportGain(r.Gained, at);
                else if (!pick) p.Hud.Float(at, r.Bonus ? $"{r.Damage} ({p.State.Data.ToolName(node.Def.Tool)} ×{p.State.Data.Player.ToolBonus:0.#})" : r.Damage.ToString(), r.Bonus ? UiKit.Gold : new Color(1f, 1f, 1f, 0.85f), r.Bonus ? 22 : 18);
            });
        }
    }
}
