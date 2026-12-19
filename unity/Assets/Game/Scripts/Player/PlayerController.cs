using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using Horango.Input;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 내 캐릭터 조립과 순서. 매 프레임: 쓰러짐·부활 → 휘두르기 맞는 순간 → 구르기 → 이동 → 건축 모드 또는 (상호작용·공격).
    /// 동작은 부품에 있다 — 이동·달리기·구르기 <see cref="PlayerMotor"/> · 캐기·상자 <see cref="PlayerInteraction"/>
    /// · 공격 <see cref="PlayerCombat"/> · 건축 모드 <see cref="PlayerBuildMode"/>. 규칙 판정은 Core 시스템에 맡긴다.
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public sealed class PlayerController : MonoBehaviour
    {
        public float Yaw { get; internal set; } = 180f;
        public bool Moving => motor.Moving;
        public bool Running => motor.Running;
        public bool Rolling => motor.Rolling;
        public bool Building => build.Active;
        /// <summary>Tab 으로 고른 적 (없으면 null).</summary>
        public CreatureView Target => combat?.Target;
        public Vec2 Pos { get => State.PlayerPos; set => State.PlayerPos = value; }

        internal GameState State;
        internal TerrainView Terrain;
        internal InputReader Input;
        internal CharacterView View;
        internal Hud Hud;
        internal WorldView World;
        internal BuildingView Buildings;
        internal List<CreatureView> Creatures;

        PlayerMotor motor;
        PlayerInteraction interaction;
        PlayerCombat combat;
        PlayerSkills skills;
        PlayerBuildMode build;

        // 휘두르기: 동작 시작 후 맞는 순간에 판정
        float hitAt = -1;
        System.Action pendingHit;
        float deadTimer;

        public void Init(GameState gameState, TerrainView terrainView, InputReader reader, Hud hudView, WorldView worldView, BuildingView buildingView, List<CreatureView> creatureViews)
        {
            State = gameState;
            Terrain = terrainView;
            Input = reader;
            Hud = hudView;
            World = worldView;
            Buildings = buildingView;
            Creatures = creatureViews;
            View = GetComponent<CharacterView>();
            motor = new PlayerMotor(this);
            interaction = new PlayerInteraction(this);
            combat = new PlayerCombat(this);
            skills = new PlayerSkills(this, combat);
            build = new PlayerBuildMode(this);
            View.ApplyEquipment(State);
            State.EquipmentChanged += () => View.ApplyEquipment(State);
            State.PlayerHurt += dmg =>
            {
                Hud.Float(transform.position + Vector3.up * 2.1f, "-" + dmg, new Color(1f, 0.4f, 0.35f), 24);
                if (!State.Dead && !View.Busy) View.OneShot("Hit_A", 1.4f);
                CameraShake.Kick(0.18f);
                Sfx.Play("hurt");
            };
            State.PlayerDodged += () => Sfx.Play("dodge");
            State.Blocked += dmg =>
            {
                Hud.Float(transform.position + Vector3.up * 2.1f, dmg > 0 ? $"막음 -{dmg}" : "막음!", new Color(0.75f, 0.85f, 1f), 24);
                View.OneShot("Block_Hit", 1.4f);
                CameraShake.Kick(0.08f);
                Sfx.Play("hit", 0.7f);
            };
            State.Parried += c =>
            {
                Hud.Float(transform.position + Vector3.up * 2.3f, "받아치기!", UiKit.Gold, 32);
                View.OneShot("Block_Attack", 1.5f);
                CameraShake.Kick(0.22f);
                HitStop.Freeze(0.14f);
                Sfx.Play("crit");
            };
            State.PlayerDodged += () => Hud.Float(transform.position + Vector3.up * 2.1f, "회피!", new Color(0.55f, 0.85f, 1f), 26);
            State.PlayerDied += () =>
            {
                deadTimer = 3.2f;
                View.OneShot("Death_A", 1f);
                Hud.ShowDeath(true);
                ExitBuild();
            };
            Apply();
        }

        void Update()
        {
            if (State == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);

            if (State.Dead)
            {
                deadTimer -= dt;
                if (deadTimer <= 0)
                {
                    State.Combat.Revive();
                    Hud.ShowDeath(false);
                    View.Loop("Idle");
                    View.OneShot("Lie_StandUp", 1.2f);
                    Apply();
                }
                return;
            }

            if (hitAt > 0 && Time.time >= hitAt) { hitAt = -1; var h = pendingHit; pendingHit = null; h?.Invoke(); }
            combat.TickTarget();
            Hud.SetTarget(combat.Target, combat.Target != null ? Hud.CreatureLabel(combat.Target.State.Def) : null);
            if (!build.Active) TickQuickbar();

            if (!build.Active && !Hud.AnyPanelOpen && Input.Pressed(GameAction.Roll)) motor.TryRoll();
            motor.Tick(dt);
            if (motor.Rolling) return;

            if (build.Active) { build.Tick(); return; }

            // 상자 창이 열려 있으면 멀어질 때 닫기
            if (Hud.OpenChest != null && Vec2.Distance(Pos, Hud.OpenChest.Center) > 2.6f) Hud.CloseChest();

            bool uiBlocks = Hud.AnyPanelOpen;
            // 막기 (M9): 방패를 들고 막기 키를 누르는 동안. 휘두르는 중엔 안 됨
            State.PlayerFacing = new Vec2(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad));
            bool wantBlock = Input.Held(GameAction.Block) && !uiBlocks && State.Combat.CanBlock && hitAt < 0;
            if (wantBlock != State.Blocking) State.Combat.SetBlocking(wantBlock);
            if (Input.Pressed(GameAction.Target) && !uiBlocks) CycleTarget(Hud.TouchMode);

            var prompt = interaction.Find(out var node, out var chest);
            var foe = combat.FindFoe();
            Hud.SetPrompt(prompt ?? AttackPrompt(foe) ?? interaction.StationHint());

            if (!View.Busy && hitAt < 0)
            {
                if (!uiBlocks && !State.Blocking && skills.TickInput()) { }
                else if (Input.Held(GameAction.Interact) && !uiBlocks)
                {
                    if (chest != null && Input.Pressed(GameAction.Interact)) Hud.OpenChestPanel(chest);
                    else if (interaction.Departure != null) { if (Input.Pressed(GameAction.Interact)) Hud.ShowRegions(true); }
                    else if (node != null) interaction.StartGather(node);
                }
                else if (Input.Held(GameAction.Attack) && !uiBlocks && !State.Blocking) combat.StartAttack(foe, Input.Pressed(GameAction.Attack));
            }
        }

        /// <summary>아래 안내: 원거리면 "쏘기 — 이름 (거리)", 타겟이 사거리 밖이면 그 거리.</summary>
        string AttackPrompt(CreatureView foe)
        {
            bool ranged = State.Ranged.Equipped;
            string verb = ranged ? "쏘기" : "공격";
            if (combat.Target != null && combat.TargetOutOfRange)
                return $"Space  {verb} — {combat.Target.State.Def.Name}: 너무 멀어요 ({combat.TargetDistance:0}m / 사거리 {State.Gear.AttackRange:0}m)";
            if (foe == null) return null;
            string where = ranged ? $" ({Vec2.Distance(foe.Pos, Pos):0}m)" : "";
            return $"Space  {verb} — {foe.State.Def.Name}{where}";
        }

        // ───────────────────────── 타겟·퀵슬롯

        /// <summary>Tab: 다음 적 고르기 (wrapToNone = 마지막 다음은 타겟 끄기 — 터치 버튼).</summary>
        public CreatureView CycleTarget(bool wrapToNone = false)
        {
            var t = combat.CycleTarget(wrapToNone);
            if (t != null) Hud.ShowBar(t, Hud.CreatureLabel(t.State.Def));
            else if (wrapToNone) Hud.Toast("타겟 끔", UiKit.Dim);
            return t;
        }

        /// <summary>화면에 보이는 적 (Tab 이 고르는 후보).</summary>
        public List<CreatureView> VisibleFoes() => combat.VisibleFoes();

        /// <summary>Esc: 타겟 취소.</summary>
        public void ClearTarget() => combat.ClearTarget();

        /// <summary>숫자 키 1~8: 가방 창에서 아이템 위에 마우스를 두고 누르면 그 칸에 등록, 아니면 그 칸 쓰기.</summary>
        void TickQuickbar()
        {
            if (Input.Pressed(GameAction.Discard) && Hud.InventoryHoverSlot >= 0) Hud.Bag.Discard(Hud.InventoryHoverSlot);
            for (int i = 0; i < QuickbarSystem.Size; i++)
            {
                if (!Input.Pressed(GameAction.Quick1 + i)) continue;
                var hover = Hud.InventoryHoverId;
                if (hover != null && QuickbarSystem.CanHold(State.Data.Item(hover))) Hud.Report(State.Quick.Assign(i, hover));
                else UseQuick(i);
            }
        }

        /// <summary>퀵슬롯 i 쓰기 (숫자 키·퀵슬롯 칸 누르기·터치): 먹을 것 = 먹기 동작, 무기 = 바꿔 들기.</summary>
        /// <summary>스킬 칸 누르기 (터치·마우스). 키(Q·R·G)와 같은 일.</summary>
        public bool UseSkill(int slot)
        {
            if (State.Dead || build.Active || Hud.AnyPanelOpen || State.Blocking || View.Busy || hitAt >= 0) return false;
            return skills.Use(slot);
        }

        public void UseQuick(int i)
        {
            if (State.Dead || build.Active) return;
            var d = State.Data.Item(State.Quick.IdAt(i));
            var r = State.Quick.Use(i);
            Hud.Report(r);
            if (r.Ok && d != null && d.Heal > 0 && !View.Busy && hitAt < 0) View.OneShot("Use_Item", 1.8f);
        }

        /// <summary>위치·방향을 화면에 반영.</summary>
        internal void Apply()
        {
            transform.SetPositionAndRotation(new Vector3(Pos.X, Terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, Yaw, 0));
        }

        internal Vec2 Facing => new Vec2(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad));

        /// <summary>예약한 휘두르기 판정을 취소 (구르기로 끊을 때).</summary>
        internal void CancelHit()
        {
            hitAt = -1;
            pendingHit = null;
        }

        /// <summary>휘두르기 맞는 순간(at, Time.time 기준)에 할 일을 예약.</summary>
        internal void ScheduleHit(float at, System.Action onHit)
        {
            hitAt = at;
            pendingHit = onHit;
        }

        /// <summary>얻은 것 알림 + 떠오르는 글자.</summary>
        internal void ReportGain(List<ItemStack> gained, Vector3 at)
        {
            if (gained == null) return;
            if (gained.Count > 0) Sfx.Play("loot");
            float y = 0;
            foreach (var g in gained)
            {
                string name = State.Data.NameOf(g.Id);
                var col = State.Data.Item(g.Id)?.Tier >= 2 ? UiKit.Gold : UiKit.Good;
                Hud.Toast($"+{g.Count} {name}", col);
                Hud.Float(at + Vector3.up * y, $"+{g.Count} {name}", col, 20);
                y += 0.45f;
            }
        }

        // ───────────────────────── 건축 모드 (GameApp·자동 시연이 부름)

        public void ToggleBuild() => build.Toggle();

        /// <summary>건축 모드에서 고를 건물을 바로 정한다 (자동 시연용).</summary>
        public void SelectBuild(string type) => build.Select(type);

        public void ExitBuild() => build.Exit();
    }
}
