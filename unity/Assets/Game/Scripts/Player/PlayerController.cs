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
            build = new PlayerBuildMode(this);
            View.ApplyEquipment(State);
            State.EquipmentChanged += () => View.ApplyEquipment(State);
            State.PlayerHurt += dmg =>
            {
                Hud.Float(transform.position + Vector3.up * 2.1f, "-" + dmg, new Color(1f, 0.4f, 0.35f), 24);
                if (!State.Dead && !View.Busy) View.OneShot("Hit_A", 1.4f);
                CameraShake.Kick(0.18f);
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

            if (!build.Active && !Hud.AnyPanelOpen && Input.Pressed(GameAction.Roll)) motor.TryRoll();
            motor.Tick(dt);
            if (motor.Rolling) return;

            if (build.Active) { build.Tick(); return; }

            // 상자 창이 열려 있으면 멀어질 때 닫기
            if (Hud.OpenChest != null && Vec2.Distance(Pos, Hud.OpenChest.Center) > 2.6f) Hud.CloseChest();

            var prompt = interaction.Find(out var node, out var chest);
            var foe = combat.FindFoe();
            Hud.SetPrompt(prompt ?? (foe != null ? $"Space  공격 — {foe.State.Def.Name}" : interaction.StationHint()));

            bool uiBlocks = Hud.AnyPanelOpen;
            if (!View.Busy && hitAt < 0)
            {
                if (Input.Held(GameAction.Interact) && !uiBlocks)
                {
                    if (chest != null && Input.Pressed(GameAction.Interact)) Hud.OpenChestPanel(chest);
                    else if (node != null) interaction.StartGather(node);
                }
                else if (Input.Held(GameAction.Attack) && !uiBlocks) combat.StartAttack(foe);
            }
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
