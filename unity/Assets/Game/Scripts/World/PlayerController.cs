using System.Collections.Generic;
using System.Linq;
using Horango.Core;
using Horango.Input;
using Horango.UI;
using UnityEngine;

namespace Horango.World
{
    /// <summary>
    /// 내 캐릭터: 이동, 캐기(E), 공격(Space·왼쪽 클릭), 상자 열기, 건축 모드(B), 쓰러짐·부활.
    /// 규칙 판정은 모두 GameState에 맡기고, 여기서는 입력·동작 타이밍·연출만.
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public sealed class PlayerController : MonoBehaviour
    {
        public float Yaw => yaw;
        public bool Moving { get; private set; }
        public bool Building => buildMode;

        GameState state;
        TerrainView terrain;
        InputReader input;
        CharacterView view;
        Hud hud;
        WorldView world;
        BuildingView buildings;
        List<CreatureView> creatures;
        float yaw = 180f;

        // 휘두르기 진행
        float hitAt = -1;
        System.Action pendingHit;
        float deadTimer;

        // 건축 모드
        bool buildMode;
        int buildIndex, buildRot;
        GameObject ghost;
        string ghostType;

        public Vec2 Pos { get => state.PlayerPos; set => state.PlayerPos = value; }

        public void Init(GameState gameState, TerrainView terrainView, InputReader reader, Hud hudView, WorldView worldView, BuildingView buildingView, List<CreatureView> creatureViews)
        {
            state = gameState;
            terrain = terrainView;
            input = reader;
            hud = hudView;
            world = worldView;
            buildings = buildingView;
            creatures = creatureViews;
            view = GetComponent<CharacterView>();
            view.ApplyEquipment(state);
            state.EquipmentChanged += () => view.ApplyEquipment(state);
            state.PlayerHurt += dmg =>
            {
                hud.Float(transform.position + Vector3.up * 2.1f, "-" + dmg, new Color(1f, 0.4f, 0.35f), 24);
                if (!state.Dead && !view.Busy) view.OneShot("Hit_A", 1.4f);
                CameraShake.Kick(0.18f);
            };
            state.PlayerDied += () =>
            {
                deadTimer = 3.2f;
                view.OneShot("Death_A", 1f);
                hud.ShowDeath(true);
                ExitBuild();
            };
            Apply();
        }

        void Update()
        {
            if (state == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);

            if (state.Dead)
            {
                deadTimer -= dt;
                if (deadTimer <= 0)
                {
                    state.Revive();
                    hud.ShowDeath(false);
                    view.Loop("Idle");
                    view.OneShot("Lie_StandUp", 1.2f);
                    Apply();
                }
                return;
            }

            if (hitAt > 0 && Time.time >= hitAt) { hitAt = -1; var h = pendingHit; pendingHit = null; h?.Invoke(); }

            // 이동 (휘두르는 중에는 멈춤)
            var raw = input.ReadMove();
            var d = Movement.NormalizeInput(raw.x, raw.y);
            Moving = (d.X != 0 || d.Z != 0) && !view.Busy;
            if (Moving)
            {
                Pos = Movement.Move(state.Map, Pos, d.X * Movement.PlayerSpeed * dt, d.Z * Movement.PlayerSpeed * dt);
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(d.X, d.Z) * Mathf.Rad2Deg, 900f * dt);
            }
            view.Loop(Moving ? "Running_A" : "Idle");
            Apply();

            if (buildMode) { UpdateBuild(); return; }

            // 상자 창이 열려 있으면 멀어질 때 닫기
            if (hud.OpenChest != null && Vec2.Distance(Pos, hud.OpenChest.Center) > 2.6f) hud.CloseChest();

            var prompt = FindInteract(out var node, out var chest);
            var foe = FindFoe();
            hud.SetPrompt(prompt ?? (foe != null ? $"Space  공격 — {foe.State.Def.Name}" : null));

            bool uiBlocks = hud.AnyPanelOpen;
            if (!view.Busy && hitAt < 0)
            {
                if (input.InteractHeld && !uiBlocks)
                {
                    if (chest != null && input.Interact) hud.OpenChestPanel(chest);
                    else if (node != null) StartGather(node);
                }
                else if (input.Attack && !uiBlocks) StartAttack(foe);
            }
        }

        void Apply()
        {
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, yaw, 0));
        }

        Vec2 Facing => new Vec2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

        // ───────────────────────── 캐기·열기

        string FindInteract(out NodeState node, out Building chest)
        {
            node = null;
            chest = null;
            foreach (var b in state.Buildings.Values)
                if (b.Storage != null && Vec2.Distance(Pos, b.Center) < 1.7f) { chest = b; return "E  보관 상자 열기"; }

            float reach = state.Data.Player.ReachRange;
            float best = float.MaxValue;
            var f = Facing;
            foreach (var n in state.Nodes.Values)
            {
                if (n.Depleted) continue;
                var to = new Vec2(n.Spawn.X, n.Spawn.Z) - Pos;
                float dist = to.Length;
                if (dist > reach + 0.6f) continue;
                float facing = dist > 0.01f ? (to.X * f.X + to.Z * f.Z) / dist : 1f;
                float score = dist - facing * 0.8f;
                if (score < best) { best = score; node = n; }
            }
            if (node == null) return null;
            int power = state.ToolPower(node.Def.Tool, out var tool);
            string verb = node.Def.Tool == ToolType.Axe ? "베기" : node.Def.Tool == ToolType.Pick ? "캐기" : "따기";
            string with = tool != null ? $" ({tool.Name})" : node.Def.Tool != ToolType.None ? " (맨손)" : "";
            if (power < node.Def.MinPower) return $"{node.Def.Name} — {(node.Def.Tool == ToolType.Pick ? "곡괭이" : "도끼")}가 필요해요";
            return $"E  {node.Def.Name} {verb}{with}";
        }

        void StartGather(NodeState node)
        {
            var to = new Vec2(node.Spawn.X, node.Spawn.Z) - Pos;
            yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
            Apply();
            string clip = node.Def.Tool == ToolType.None ? "PickUp" : "1H_Melee_Attack_Chop";
            float dur = view.OneShot(clip, 1.5f);
            hitAt = Time.time + dur * (node.Def.Tool == ToolType.None ? 0.5f : 0.45f);
            int id = node.Id;
            pendingHit = () =>
            {
                var r = state.Gather(id);
                var go = world.NodeObjects.TryGetValue(id, out var o) ? o : null;
                var at = go != null ? go.transform.position + Vector3.up * 1.4f : transform.position + Vector3.up * 1.6f;
                if (!r.Ok) { if (!string.IsNullOrEmpty(r.Message)) hud.Toast(r.Message, UiKit.Bad); return; }
                Fx.Chips(at - Vector3.up * 0.6f, node.Def.Kind.StartsWith("tree") ? new Color(0.55f, 0.4f, 0.25f) : node.Def.Kind == "bush" ? new Color(0.4f, 0.65f, 0.3f) : new Color(0.6f, 0.6f, 0.6f));
                if (r.Finished) ReportGain(r.Gained, at);
                else hud.Float(at, new string('•', Mathf.Max(1, node.Hp)), new Color(1f, 1f, 1f, 0.8f), 18);
            };
        }

        void ReportGain(List<ItemStack> gained, Vector3 at)
        {
            if (gained == null) return;
            float y = 0;
            foreach (var g in gained)
            {
                string name = state.Data.NameOf(g.Id);
                var col = state.Data.Item(g.Id)?.Tier >= 2 ? UiKit.Gold : UiKit.Good;
                hud.Toast($"+{g.Count} {name}", col);
                hud.Float(at + Vector3.up * y, $"+{g.Count} {name}", col, 20);
                y += 0.45f;
            }
        }

        // ───────────────────────── 공격

        CreatureView FindFoe()
        {
            CreatureView best = null;
            float bestScore = float.MaxValue;
            var f = Facing;
            float reach = state.Data.Player.ReachRange + 0.3f;
            foreach (var c in creatures)
            {
                if (c == null || c.State.Dead) continue;
                var to = c.Pos - Pos;
                float dist = Mathf.Max(0, to.Length - c.Radius);
                if (dist > reach) continue;
                float facing = to.Length > 0.01f ? (to.X * f.X + to.Z * f.Z) / to.Length : 1f;
                if (facing < -0.2f && dist > 0.6f) continue;
                float score = dist - facing;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        void StartAttack(CreatureView foe)
        {
            if (foe != null)
            {
                var to = foe.Pos - Pos;
                yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
                Apply();
            }
            var w = state.EquippedDef(EquipSlot.Weapon);
            string clip = w == null ? "Unarmed_Melee_Attack_Punch_A"
                : w.Id.Contains("spear") || w.Id.Contains("dagger") ? "1H_Melee_Attack_Stab"
                : w.Id.Contains("club") || w.Id.Contains("hammer") ? "2H_Melee_Attack_Chop"
                : "1H_Melee_Attack_Slice_Diagonal";
            float dur = view.OneShot(clip, 1.5f * state.AttackSpeed);
            hitAt = Time.time + dur * 0.42f;
            pendingHit = () =>
            {
                var target = FindFoe();
                if (target == null) return;
                var r = state.HitCreature(target.State);
                if (!r.Ok) return;
                target.OnHit();
                hud.ShowBar(target, target.State.Def.Name);
                var at = target.transform.position + Vector3.up * (target.Radius * 1.4f + 0.8f);
                hud.Float(at, r.Damage.ToString(), r.Finished ? UiKit.Gold : Color.white, r.Finished ? 30 : 26);
                Fx.Chips(at - Vector3.up * 0.4f, new Color(0.85f, 0.25f, 0.2f));
                CameraShake.Kick(r.Finished ? 0.25f : 0.1f);
                if (r.Finished)
                {
                    hud.Toast($"{target.State.Def.Name} 사냥!", UiKit.Gold);
                    ReportGain(r.Gained, at + Vector3.up * 0.5f);
                }
            };
        }

        // ───────────────────────── 건축 모드

        List<string> BuildableTypes() => state.Data.Buildings.Select(b => b.Id).Where(id => state.Inventory.Count(id) > 0).ToList();

        public void ToggleBuild()
        {
            if (buildMode) { ExitBuild(); return; }
            var types = BuildableTypes();
            if (types.Count == 0) { hud.Toast("지을 건물이 없어요 (C 제작에서 먼저 만드세요)", UiKit.Bad); return; }
            hud.CloseAll();
            buildMode = true;
            buildIndex = 0;
            hud.SetPrompt(null);
        }

        /// <summary>건축 모드에서 고를 건물을 바로 정한다 (자동 시연용).</summary>
        public void SelectBuild(string type)
        {
            int i = BuildableTypes().IndexOf(type);
            if (i >= 0) buildIndex = i;
        }

        public void ExitBuild()
        {
            buildMode = false;
            if (ghost != null) Destroy(ghost);
            ghost = null;
            ghostType = null;
            hud.ShowBuild(null);
        }

        (int x, int z) TargetCell()
        {
            var f = Facing;
            var p = Pos + f * 1.5f;
            return ((int)Mathf.Floor(p.X), (int)Mathf.Floor(p.Z));
        }

        void UpdateBuild()
        {
            var types = BuildableTypes();
            if (types.Count == 0) { ExitBuild(); return; }
            int step = input.BuildNext - input.BuildPrev;
            buildIndex = ((buildIndex + step) % types.Count + types.Count) % types.Count;
            if (input.Rotate) buildRot = (buildRot + 1) & 3;
            string type = types[buildIndex];
            if (ghostType != type)
            {
                if (ghost != null) Destroy(ghost);
                ghost = BuildingView.CreateGhost(type, transform.parent);
                ghostType = type;
            }
            var (x, z) = TargetCell();
            bool ok = state.CanPlace(type, x, z, out var why);
            var existing = state.BuildingAt(x, z);
            if (ghost != null)
            {
                ghost.SetActive(existing == null);
                ghost.transform.SetPositionAndRotation(new Vector3(x + 0.5f, terrain.HeightAt(x + 0.5f, z + 0.5f), z + 0.5f), Quaternion.Euler(0, buildRot * 90f, 0));
                BuildingView.SetGhostColor(ghost, ok);
            }
            string name = state.Data.NameOf(type);
            string status = existing != null ? $"<color=#FFB070>X 키로 {state.Data.NameOf(existing.Type)} 철거</color>" : ok ? "<color=#A8E890>지을 수 있어요</color>" : $"<color=#FF9A8A>{why}</color>";
            hud.ShowBuild($"건축: <b>{name}</b> ×{state.Inventory.Count(type)}   {status}\n<size=14>Q/E 바꾸기 · R 돌리기 · Space 짓기 · X 철거 · B 끝내기</size>");

            if (input.Attack && ok && !view.Busy)
            {
                var r = state.Place(type, x, z, buildRot);
                hud.Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
                if (r.Ok) view.OneShot("Interact", 1.6f);
            }
            if (input.Demolish && existing != null)
            {
                var r = state.Demolish(existing.Id);
                hud.Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
            }
        }
    }

    /// <summary>카메라 살짝 흔들기 (맞을 때·잡을 때).</summary>
    public static class CameraShake
    {
        public static float Amount;
        public static void Kick(float amount) => Amount = Mathf.Max(Amount, amount);
    }

    /// <summary>작은 파편 튀기기 (캘 때·때릴 때).</summary>
    public static class Fx
    {
        public static void Chips(Vector3 at, Color color)
        {
            if (!Application.isPlaying) return;
            var go = new GameObject("Chips");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = color;
            main.gravityModifier = 1.6f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0, 10) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Materials/Chip");
            ps.Play();
        }
    }
}
