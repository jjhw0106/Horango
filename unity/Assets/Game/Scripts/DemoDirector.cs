using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Horango.Core;
using Horango.Input;
using Horango.UI;
using Horango.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Horango
{
    /// <summary>
    /// 자동 시연: 실제 게임 화면·입력 경로로 한 바퀴(채집 → 제작 → 건축 → 사냥 → 장비 → 저장)를 돌며 사진을 찍고 점검 결과를 남긴다.
    ///   Horango.exe -demo [폴더]  또는  PlayMode 테스트(DemoPlayTest)에서 사용.
    /// 시간을 아끼려고 먼 거리는 순간이동, 반복 채집 일부는 재료를 바로 넣는다(“보충”으로 기록).
    /// </summary>
    public sealed class DemoDirector : MonoBehaviour
    {
        public string OutDir;
        public bool QuitWhenDone = true;
        public bool Done { get; private set; }
        public readonly List<string> Report = new List<string>();
        public readonly List<string> Failures = new List<string>();

        GameApp app;
        GameState S => app.State;
        bool renderToTexture;

        public static string ArgDir()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-demo");
            if (i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("-")) return args[i + 1];
            return Path.Combine(Application.persistentDataPath, "demo");
        }

        void Check(bool ok, string what)
        {
            Report.Add((ok ? "✔ " : "✘ ") + what);
            if (!ok) Failures.Add(what);
            Debug.Log("[demo] " + (ok ? "OK " : "FAIL ") + what);
        }

        IEnumerator Start()
        {
            app = GetComponent<GameApp>();
            while (app == null || app.State == null || app.Player == null || app.Rig == null) { yield return null; app = GetComponent<GameApp>(); }
            if (string.IsNullOrEmpty(OutDir)) OutDir = ArgDir();
            Directory.CreateDirectory(OutDir);
            renderToTexture = Application.isBatchMode;
            if (renderToTexture) app.Hud.UseCamera(app.Rig.Camera);
            Time.timeScale = 1.6f;
            Horango.Player.PlayerCombat.Hits = Horango.Player.PlayerCombat.Crits = 0;
            yield return Wait(1.0f);
            yield return Shot("01_camp");
            // 미니맵 (보드 w18): 켜자마자 보이고, 화톳불·짐승이 점으로 찍히고, 누르면 넓게 ↔ 가깝게
            {
                var mm = app.Hud.MiniMap;
                yield return null;
                float near = mm.View;
                int nearDots = mm.Dots;
                mm.ToggleZoom();
                yield return null;
                float far = mm.View;
                int farDots = mm.Dots;
                mm.ToggleZoom();
                Check(mm.Visible && nearDots >= 1 && far > near && farDots >= nearDots,
                      $"미니맵: 보임 {mm.Visible} · 점 {nearDots}개(넓게 보면 {farDots}개) · 둘레 {near:0}m ↔ {far:0}m");
            }
            // 0) 일시정지 메뉴·설정·조작 안내·타이틀 (UI/GameMenus) — 사진 01b~01i. 끝나면 게임은 그대로 이어짐
            yield return DemoMenuSteps.Run(app, Check, (n, d, p, w, h) => Shot(n, d, p, w, h));

            // 1) 맨손으로 나무 베기 — 걸어가서 E
            int wood0 = S.Inventory.Count("wood");
            var tree = NearestNode(k => k.StartsWith("tree_common"));
            yield return WalkTo(new Vec2(tree.Spawn.X, tree.Spawn.Z), 1.3f);
            yield return GatherUntilDone(tree, "02_chop_hand");
            Check(S.Inventory.Count("wood") > wood0, $"맨손 나무 베기 → 나무 {S.Inventory.Count("wood")}개");

            // 2) 덤불·바위
            var bush = NearestNode(k => k == "bush");
            yield return WalkTo(new Vec2(bush.Spawn.X, bush.Spawn.Z), 1.2f, teleportIfFar: 12f);
            yield return GatherUntilDone(bush, null);
            Check(S.Inventory.Count("berry") > 0 && S.Inventory.Count("fiber") > 0, $"덤불 → 열매 {S.Inventory.Count("berry")}, 섬유 {S.Inventory.Count("fiber")}");
            var rock = NearestNode(k => k == "rock");
            yield return WalkTo(new Vec2(rock.Spawn.X, rock.Spawn.Z), 1.3f, teleportIfFar: 12f);
            yield return GatherUntilDone(rock, "03_mine_hand");
            Check(S.Inventory.Count("stone") > 0, $"맨손 바위 캐기 → 돌 {S.Inventory.Count("stone")}개");

            // 3) 보충 후 제작 (돌도끼·돌곡괭이·작업대·보관 상자)
            TopUp(("wood", 40), ("stone", 25), ("fiber", 8), ("flint", 4));
            yield return GoToCamp();
            app.Hud.ShowCraft(true);
            yield return Wait(0.4f);
            yield return Shot("04_craft_panel");
            foreach (var id in new[] { "stone_axe", "stone_pickaxe", "workbench" }) Check(Craft(id), id + " 제작");
            app.Hud.ShowCraft(false);
            Check(S.Gear.ToolIn(ToolType.Axe)?.Id == "stone_axe" && S.Gear.ToolIn(ToolType.Pick)?.Id == "stone_pickaxe",
                  "만든 돌도끼·돌곡괭이가 생산도구 칸에 바로 끼워짐");

            // 4) 돌도끼로 굵은 나무(굽은 나무·소나무) — 생산도구 칸의 도끼를 자동으로 들고 공격력 ×4
            var tree2 = NearestNode(k => k == "tree_twisted" || k == "tree_pine");
            yield return WalkTo(new Vec2(tree2.Spawn.X, tree2.Spawn.Z), 1.3f, teleportIfFar: 15f);
            int swings = 0, axeHit = S.Gathering.HitDamage(tree2.Def, out _);
            int handHits = Mathf.CeilToInt(tree2.Def.Hp / (float)S.Data.Player.HandDamage), axeHits = Mathf.CeilToInt(tree2.Def.Hp / (float)axeHit);
            yield return GatherUntilDone(tree2, "05_chop_axe", n => swings = n);
            Check(swings > 0 && swings <= axeHits + 1, $"돌도끼로 {tree2.Def.Name} 베기: {swings}번 (한 번에 {axeHit} — 맨손이면 {handHits}번)");

            // 5) 건축 모드로 작업대 → 보관 상자·울타리
            yield return GoToCamp(new Vec2(4f, -1.5f));
            yield return PlaceWithBuildMode("workbench");
            Check(S.Buildings.Values.Any(b => b.Type == "workbench"), "건축 모드로 작업대 짓기");
            foreach (var id in new[] { "storage_chest", "wood_wall", "stone_spear" }) Check(Craft(id), id + " 제작 (작업대 옆)");
            yield return Face(-90f);
            yield return PlaceWithBuildMode("storage_chest", "06_build_mode");
            Check(S.Buildings.Values.Any(b => b.Type == "storage_chest"), "보관 상자 짓기");
            var chest = S.Buildings.Values.First(b => b.Type == "storage_chest");
            chest.Storage.Add("stone", 5);
            S.Inventory.Remove("stone", 5);
            app.Hud.OpenChestPanel(chest);
            yield return Wait(0.3f);
            // 모두 넣기 (Q) — 장착 안 한 돌창까지 전부, 같은 종류(돌)는 상자에 있던 칸에 합쳐짐
            int kinds = S.Inventory.All().Select(st => st.Id).Distinct().Count();
            int stoneBefore = S.Inventory.Count("stone") + chest.Storage.Count("stone");
            app.Input.Scripted.Hold(GameAction.DepositAll, true);
            yield return null;
            app.Input.Scripted.Hold(GameAction.DepositAll, false);
            yield return Wait(0.3f);
            int stoneSlots = chest.Storage.Slots.Count(st => st != null && st.Id == "stone");
            Check(!S.Inventory.All().Any() && chest.Storage.Count("stone_spear") == 1 && chest.Storage.Count("stone") == stoneBefore && stoneSlots == 1,
                  $"상자에 모두 넣기(Q): 가방 {kinds}종 → 상자, 돌은 한 칸에 합쳐 {chest.Storage.Count("stone")}개");
            yield return Shot("07_chest");
            // 모두 꺼내기 버튼 — 상자 물건 전부 → 가방 (시연도 이걸로 이어 간다)
            int inChest = chest.Storage.All().Sum(st => st.Count);
            var takeAll = GameObject.Find("Chest/TakeAll");
            if (takeAll != null) ExecuteEvents.Execute(takeAll, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return Wait(0.2f);
            Check(takeAll != null && inChest > 0 && !chest.Storage.All().Any() && S.Inventory.Count("stone") == stoneBefore && S.Inventory.Count("stone_spear") == 1,
                  $"상자에서 모두 꺼내기: 상자 {inChest}개 → 가방 (돌 {S.Inventory.Count("stone")}개, 상자 빔)");
            chest.Storage.MoveAllTo(S.Inventory);   // 버튼이 안 먹었어도 시연은 이어 가게
            app.Hud.CloseChest();
            yield return Face(180f);
            yield return PlaceWithBuildMode("wood_wall");
            yield return Face(160f);
            yield return PlaceWithBuildMode("wood_wall");

            // 6) 돌창 들고 파라사우롤로푸스 사냥
            Check(S.Gear.Equip("stone_spear").Ok, "돌창 장착");
            var para = S.Creatures.First(c => c.Def.Species == "Parasaurolophus" && !c.Dead);
            yield return Hunt(para, "08_hunt_para");
            Check(para.Dead, "사슴 사냥");
            Check(S.Inventory.Count("hide") > 0 && S.Inventory.Count("meat_raw") > 0, $"사냥 드랍 → 가죽 {S.Inventory.Count("hide")}, 생고기 {S.Inventory.Count("meat_raw")}, 뼈 {S.Inventory.Count("bone")}");

            // 7) 가죽옷·가죽 두건 + 고기 굽기
            TopUp(("hide", 8), ("fiber", 6));
            yield return GoToCamp(new Vec2(3f, -1f));
            Check(Craft("hide_armor") && Craft("hide_helmet"), "가죽옷·가죽 두건 제작");
            Check(S.Gear.Equip("hide_armor").Ok && S.Gear.Equip("hide_helmet").Ok, $"방어구 장착 → 방어 {S.Gear.Armor}");
            yield return Wait(0.2f);
            {   // 원화 3D 방어구(A2 v2)가 몸 뼈에 묶여 입혀졌나 — 투구를 쓰면 머리카락은 숨김
                var ts = app.Player.GetComponentsInChildren<Transform>(true);
                int Skins(string prefix) => ts.Where(t => t.name.StartsWith(prefix)).Sum(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
                var hair = ts.FirstOrDefault(t => t.name == "Hair");
                Check(Skins("Helmet_") > 0 && Skins("Armor_") > 0 && (hair == null || !hair.gameObject.activeSelf),
                      $"방어구 입힘 — 투구 메시 {Skins("Helmet_")} · 갑옷 메시 {Skins("Armor_")} · 머리카락 {(hair == null ? "없음" : hair.gameObject.activeSelf ? "보임" : "숨김")}");
            }
            yield return Shot("08b_armor_worn", 7f, 30f);
            yield return GoToCamp(new Vec2(1.3f, -1.2f));
            Check(Craft("meat_cooked"), "모닥불에서 고기 굽기");
            app.Hud.ShowInventory(true);
            yield return Wait(0.4f);
            yield return Shot("09_inventory");
            // 가방 정렬 + 장비 탭 (두건을 잠깐 벗어 가방에 장비가 있게)
            S.Gear.Unequip(EquipSlot.Head);
            S.Inventory.Sort();
            app.Hud.SetInventoryTab(ItemTab.Gear);
            yield return Wait(0.3f);
            var tabs = S.Inventory.Slots.TakeWhile(st => st != null).Select(st => (int)S.Data.Item(st.Id).Tab).ToList();
            Check(tabs.Count == S.Inventory.All().Count() && tabs.SequenceEqual(tabs.OrderBy(x => x)) && S.Inventory.Slots[0].Id == "hide_helmet",
                  $"가방 정렬: 빈칸 없이 장비 → 재료 → 식량 ({tabs.Count}칸, 맨 앞 {S.Data.NameOf(S.Inventory.Slots[0].Id)})");
            yield return Shot("09b_inventory_gear");
            app.Hud.SetInventoryTab(ItemTab.All);
            app.Hud.ShowInventory(false);
            S.Gear.Equip("hide_helmet");

            // 8) 숲의 랩터 (먼저 덤빔) — 이빨 얻기
            var raptor = S.Creatures.First(c => c.Def.Species == "Velociraptor" && !c.Dead);
            S.Hp = S.MaxHp;
            yield return Hunt(raptor, "10_hunt_raptor");
            Check(raptor.Dead, "늑대 사냥");
            Check(S.Inventory.Count("fang") > 0, $"송곳니 {S.Inventory.Count("fang")}개 (희귀 재료)");

            // 9) 돌 망치로 업그레이드 + 나무 방패 (M7 장비 세트)
            TopUp(("stone", 6), ("wood", 3), ("fiber", 2));
            yield return GoToCamp(new Vec2(3f, -1f));
            Check(Craft("stone_hammer"), "돌 망치 제작");
            int before = S.Gear.AttackDamage;
            Check(S.Gear.Equip("stone_hammer").Ok && S.Gear.AttackDamage > before, $"돌 망치 장착 → 공격 {before} → {S.Gear.AttackDamage}");
            TopUp(("wood", 8), ("hide", 2), ("fiber", 2));
            int armorBefore = S.Gear.Armor;
            Check(Craft("wood_shield") && S.Gear.Equip("wood_shield").Ok && S.Gear.Armor > armorBefore,
                  $"나무 방패 왼손에 → 방어 {armorBefore} → {S.Gear.Armor}");
            yield return Wait(0.6f);
            yield return Shot("11_upgraded", 9f, 38f);

            // 9a) 강화 (M6): 작업대 옆에서 돌 망치 +1, 기지 1단계(작업대) → 강화 창
            Check(S.Base.Level == 1, $"기지 등급: {S.Base.Summary}");
            foreach (var kv in S.Data.Upgrade.Step(1).In) TopUp((kv.Key, kv.Value));
            int preUp = S.Gear.AttackDamage;
            var up = S.Upgrade.Upgrade("stone_hammer");
            Check(up.Ok && S.Gear.AttackDamage > preUp, $"돌 망치 +1 강화 → 공격 {preUp} → {S.Gear.AttackDamage} ({up.Message})");
            Check(!S.Upgrade.CanUpgrade("stone_hammer", out var why2), $"+2 는 돌 화로가 있어야: {why2}");
            app.Hud.ShowCraft(true);
            yield return Wait(0.5f);
            yield return Shot("11b_upgrade_panel");
            app.Hud.ShowCraft(false);

            // 9b) 구르기(Shift 짧게·Ctrl)·달리기(Shift 길게) — 기력
            Report.Add($"  (타격 {Horango.Player.PlayerCombat.Hits}번 중 치명타 {Horango.Player.PlayerCombat.Crits}번)");
            S.Stamina.Refill();
            var open = OpenDir();
            Report.Add($"  (구르기 전: 창 {app.Hud.AnyPanelOpen} · 건축 {app.Player.Building} · 쓰러짐 {S.Dead} · 동작 중 {app.Player.View.Busy} · 위치 {S.PlayerPos.X:0.0},{S.PlayerPos.Z:0.0} · 방향 {open.x:0.0},{open.y:0.0} · timeScale {Time.timeScale})");
            var r0 = S.PlayerPos;
            float st0 = S.Stamina.Value;
            app.Input.Scripted.MoveOverride = open * 0.2f;   // 그 쪽을 보고
            yield return Wait(0.15f);
            app.Input.Scripted.Hold(GameAction.Roll, true);
            yield return null;
            app.Input.Scripted.Hold(GameAction.Roll, false);
            app.Input.Scripted.MoveOverride = null;
            yield return Wait(0.8f);
            float rolled = Vec2.Distance(r0, S.PlayerPos);
            Check(rolled > 1.5f && S.Stamina.Value < st0 - S.Data.Player.RollCost * 0.5f,
                  $"구르기: {rolled:0.0}m, 기력 {st0:0} → {S.Stamina.Value + 0.5f:0}");
            // 길게 트인 쪽으로 걷기 0.8초 → 이어서 같은 쪽으로 달리기 0.8초, 거리 비교
            S.Stamina.Refill();
            open = OpenDir(16);
            var w0 = S.PlayerPos;
            app.Input.Scripted.MoveOverride = open;
            yield return Wait(0.8f);
            float walked = Vec2.Distance(w0, S.PlayerPos);
            var run0 = S.PlayerPos;
            float stRun = S.Stamina.Value;
            app.Input.Scripted.Hold(GameAction.Run, true);
            yield return Wait(0.8f);
            float ran = Vec2.Distance(run0, S.PlayerPos);
            bool wasRunning = app.Player.Running;
            yield return Shot("16_run", 11f, 45f);   // 바람 선 (재고 난 뒤에 찍음 — 사진 찍는 프레임은 오래 걸려 거리가 흔들림)
            app.Input.Scripted.Hold(GameAction.Run, false);
            app.Input.Scripted.MoveOverride = null;
            Check(wasRunning && ran > walked * 1.25f && S.Stamina.Value >= stRun - 0.01f,
                  $"달리기: 걷기 {walked:0.0}m · 달리기 {ran:0.0}m (같은 0.8초), 기력은 그대로 {S.Stamina.Value:0}");
            yield return Wait(0.3f);

            // 구르는 모습 (몸을 말아 앞으로 한 바퀴) — 옆에서 보이게 동·서쪽으로, 시간을 늦춰 25·50·75% 순간을 찍음
            yield return new WaitForSecondsRealtime(0.8f);
            S.Stamina.Refill();
            var side = SideDir();
            app.Input.Scripted.MoveOverride = side * 0.2f;
            yield return Wait(0.15f);
            app.Input.Scripted.Hold(GameAction.Roll, true);
            yield return null;
            app.Input.Scripted.Hold(GameAction.Roll, false);
            app.Input.Scripted.MoveOverride = null;
            var cv = app.Player.GetComponent<CharacterView>();
            float scale = Time.timeScale;
            Time.timeScale = 0.04f;
            foreach (var (at, shotName) in new[] { (0.25f, "16b_roll_25"), (0.5f, "16b_roll_50"), (0.75f, "16b_roll_75") })
            {
                float until = Time.realtimeSinceStartup + 10f;
                while (cv.RollProgress >= 0 && cv.RollProgress < at && Time.realtimeSinceStartup < until) yield return null;
                yield return Shot(shotName, 8f, 25f);
            }
            Time.timeScale = scale;
            yield return Wait(0.6f);

            // 실제 키보드(가상 장치)로: 방향키만 = 걷기, Shift 를 길게 누르는 동안 = 달리기(구르지 않음), 떼면 다시 걷기(구르지 않음),
            // Shift 를 짧게 눌렀다 떼면 = 구르기(달리지 않음), Ctrl = 구르기
            // 배치 모드엔 게임 화면 포커스가 없어 키보드 입력이 버려진다 → 점검하는 동안만 포커스를 무시하고 끝나면 되돌림
            var settings = InputSystem.settings;
            var oldBg = settings.backgroundBehavior;
            var oldEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var kb = InputSystem.AddDevice<Keyboard>("DemoKeyboard");
            kb.MakeCurrent();
            var od = OpenDir(10);
            var key = Mathf.Abs(od.x) > Mathf.Abs(od.y) ? (od.x > 0 ? Key.D : Key.A) : (od.y > 0 ? Key.W : Key.S);
            yield return KeyState(kb, key);
            yield return Wait(0.4f);
            bool walk1 = app.Player.Moving && !app.Player.Running;
            yield return KeyState(kb, key, Key.LeftShift);
            yield return new WaitForSecondsRealtime(KeyboardMouseInput.ShiftTapTime + 0.25f);   // 길게: 실제 시간으로 기준을 넘김
            bool run = app.Player.Running && !app.Player.Rolling;
            yield return KeyState(kb, key);
            yield return Wait(0.3f);
            bool walk2 = app.Player.Moving && !app.Player.Running && !app.Player.Rolling;   // 길게 누른 뒤 떼도 구르지 않는다
            S.Stamina.Refill();
            yield return Wait(0.5f);
            // 짧게: 누르고 곧바로 뗌 → 뗄 때 구르기, 누르는 동안에도 그 뒤에도 달리지 않는다
            yield return KeyState(kb, key, Key.LeftShift);
            bool tapNoRun = !app.Player.Running && !app.Player.Rolling;
            yield return KeyState(kb, key);
            yield return Wait(0.1f);
            bool tapRoll = app.Player.Rolling && !app.Player.Running;
            yield return Wait(0.9f);
            bool afterTap = !app.Player.Rolling && !app.Player.Running;
            S.Stamina.Refill();
            yield return KeyState(kb, key, Key.LeftCtrl);
            yield return Wait(0.1f);
            bool ctrlRoll = app.Player.Rolling;
            yield return KeyState(kb, Key.None);
            yield return Wait(0.7f);
            InputSystem.RemoveDevice(kb);
            settings.backgroundBehavior = oldBg;
            settings.editorInputBehaviorInPlayMode = oldEditor;
            Check(walk1 && run && walk2 && tapNoRun && tapRoll && afterTap && ctrlRoll,
                  $"키보드 {key}: 방향키만=걷기({walk1}) · Shift 길게=달리기({run}) · 떼면=걷기·구르기 없음({walk2}) · Shift 짧게=구르기({tapNoRun}·{tapRoll}) · 구른 뒤 달리지 않음({afterTap}) · Ctrl=구르기({ctrlRoll})");

            // 9c) v0.4 원거리·퀵슬롯 (보드 w5·w13): 활·화살 만들기 → 퀵슬롯 등록(끌어 놓기·숫자 키) → Tab 타겟 → 쏘기 → Esc → 지팡이 → 바꿔 들기·먹기
            yield return GoToCamp(new Vec2(3f, -1f));
            TopUp(("wood", 9), ("fiber", 4), ("flint", 3), ("berry", 2));
            Check(Craft("wood_bow"), "나무 활 제작 (작업대)");
            Check(Craft("arrow") && Craft("arrow") && Craft("arrow"), $"화살 제작 (한 번에 4개) → {S.Inventory.Count("arrow")}개");
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            kb = InputSystem.AddDevice<Keyboard>("DemoKeyboard2");
            kb.MakeCurrent();
            app.Hud.ShowInventory(true);
            yield return Wait(0.3f);
            yield return DragToQuick(app.Hud.InventorySlotOf("stone_hammer"), 0);   // 들고 있는 돌 망치(장비 칸) → 1번
            yield return DragToQuick(app.Hud.InventorySlotOf("wood_bow"), 1);     // 가방의 나무 활 → 2번
            var berrySlot = app.Hud.InventorySlotOf("berry");
            if (berrySlot != null) ExecuteEvents.Execute(berrySlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return KeyState(kb, Key.Digit3);                                // 열매에 마우스를 올리고 3 → 3번
            yield return KeyState(kb, Key.None);
            if (berrySlot != null) ExecuteEvents.Execute(berrySlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            Check(S.Quick.IdAt(0) == "stone_hammer" && S.Quick.IdAt(1) == "wood_bow" && S.Quick.IdAt(2) == "berry",
                  $"퀵슬롯 등록: 끌어 놓기 1번 {S.Quick.IdAt(0)} · 2번 {S.Quick.IdAt(1)}, 숫자 키 3번 {S.Quick.IdAt(2)}");
            yield return Shot("17_quickbar", 14f, 40f);

            // 9c-2) 버리기·배낭 (보드 w20): 버리기 칸에 끌어다 놓기 → 눌러 되돌리기 → 마우스 올리고 Delete → 배낭 메기 → 스크롤
            var bag = app.Hud.Bag;
            S.Inventory.Add("amber", 3);
            int amber0 = S.Inventory.Count("amber");   // 사냥에서 주운 것이 있을 수 있다 (한 칸에 겹침)
            app.Hud.RefreshAll();
            yield return Wait(0.1f);
            yield return DragTo(app.Hud.InventorySlotOf("amber"), bag.TrashSlot.gameObject);
            bool binned = S.Inventory.Count("amber") == 0 && S.Trash != null && S.Trash.Id == "amber" && S.Trash.Count == amber0 && bag.TrashSlot.ItemId == "amber";
            yield return Shot("17b_discard", 14f, 40f);
            ExecuteEvents.Execute(bag.TrashSlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return Wait(0.1f);
            bool undone = S.Inventory.Count("amber") == amber0 && S.Trash == null && bag.TrashSlot.ItemId == null;
            var amberSlot = app.Hud.InventorySlotOf("amber");
            if (amberSlot != null) ExecuteEvents.Execute(amberSlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return KeyState(kb, Key.Delete);
            yield return KeyState(kb, Key.None);
            if (amberSlot != null) ExecuteEvents.Execute(amberSlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            bool deleted = S.Inventory.Count("amber") == 0 && S.Trash != null && S.Trash.Id == "amber";
            string held = S.Equipped.TryGetValue(EquipSlot.Weapon, out var heldId) ? heldId : null;
            Check(binned && undone && deleted && held == "stone_hammer" && S.Quick.IdAt(2) == "berry",
                  $"버리기(호박 {amber0}개): 끌어다 놓기({binned}) · 눌러 되돌리기({undone}) · 마우스 올리고 Delete({deleted}) — 든 무기·퀵슬롯은 그대로");
            S.Trash = null;
            int slots0 = S.Inventory.Slots.Length;
            TopUp(("hide", 6), ("fiber", 6), ("wood", 2));
            bool made = Craft("hide_backpack");
            var packSlot = app.Hud.InventorySlotOf("hide_backpack");
            if (packSlot != null) ExecuteEvents.Execute(packSlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return Wait(0.2f);
            int slots1 = S.Inventory.Slots.Length;
            bool grew = made && slots1 > slots0 && S.Bag == "hide_backpack" && S.Inventory.Count("hide_backpack") == 0 && bag.MaxRow == 2 && bag.ScrollBarShown;
            S.Inventory.Slots[slots1 - 1] = new ItemStack("amber", 2);   // 새로 생긴 맨 끝 칸
            app.Hud.RefreshAll();
            // 가방 창 위에서 마우스 휠을 두 번 굴리면 두 줄 내려가 끝 칸이 보인다 (36칸 = 6줄, 보이는 것은 4줄)
            var bagPanel = GameObject.Find("Inventory");
            for (int w = 0; w < 2; w++)
            {
                if (bagPanel != null) ExecuteEvents.Execute(bagPanel, new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -1) }, ExecuteEvents.scrollHandler);
                yield return Wait(0.3f);
            }
            int wheelRow = bag.TopRow;
            var lastSlot = GameObject.Find("Inventory").GetComponentsInChildren<SlotView>().FirstOrDefault(v => v.ItemId == "amber");
            bool scrolled = wheelRow == 2 && lastSlot != null && lastSlot.gameObject.activeInHierarchy;
            Check(grew && scrolled, $"가죽 배낭 제작 → 눌러 메기: 가방 {slots0} → {slots1}칸 · 휠 두 번 → 윗줄 {wheelRow + 1}/{bag.MaxRow + 1} · 끝 칸 물건 보임 {scrolled}");
            yield return Shot("17c_backpack", 14f, 40f);
            // 스크롤 막대의 맨 위를 누르면 첫 줄로 돌아간다
            var bar = bag.ScrollBar;
            if (bar != null)
            {
                var corners = new Vector3[4];
                bar.GetWorldCorners(corners);   // 왼쪽 아래 · 왼쪽 위 · 오른쪽 위 · 오른쪽 아래
                var top = RectTransformUtility.WorldToScreenPoint(bagPanel.GetComponent<RowScroll>().UiCamera, (corners[1] + corners[2]) * 0.5f);
                ExecuteEvents.Execute(bar.gameObject, new PointerEventData(EventSystem.current) { position = top }, ExecuteEvents.pointerDownHandler);
            }
            yield return Wait(0.1f);
            Check(bag.TopRow == 0, $"가방 스크롤 막대 맨 위 누르기 → 첫 줄로 (윗줄 {bag.TopRow + 1})");
            app.Hud.ShowInventory(false);
            // 상자 창의 가방 쪽도 휠로 내려서 끝 칸 물건을 상자에 넣을 수 있다
            app.Hud.OpenChestPanel(chest);
            yield return Wait(0.2f);
            var chestPanel = GameObject.Find("Chest");
            var chestScroll = chestPanel != null ? chestPanel.GetComponent<RowScroll>() : null;
            for (int w = 0; w < 2; w++)
            {
                if (chestPanel != null) ExecuteEvents.Execute(chestPanel, new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -1) }, ExecuteEvents.scrollHandler);
                yield return Wait(0.3f);
            }
            yield return Shot("17d_chest_page", 14f, 40f);
            int amberIn0 = chest.Storage.Count("amber");
            var lastView = GameObject.Find("Chest").GetComponentsInChildren<SlotView>().FirstOrDefault(v => v.ItemId == "amber");
            if (lastView != null) ExecuteEvents.Execute(lastView.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return Wait(0.1f);
            Check(chestScroll != null && chestScroll.Top == 2 && chest.Storage.Count("amber") == amberIn0 + 2 && S.Inventory.Count("amber") == 0,
                  $"상자 창: 가방 쪽을 휠로 내려 끝 칸 호박 2개 → 상자 (상자 호박 {amberIn0} → {chest.Storage.Count("amber")})");
            chest.Storage.Remove("amber", 2);
            app.Hud.CloseChest();
            yield return KeyState(kb, Key.Digit2);
            yield return KeyState(kb, Key.None);
            Check(S.Equipped[EquipSlot.Weapon] == "wood_bow" && S.Inventory.Count("stone_hammer") == 1 && S.Ranged.Equipped,
                  "퀵슬롯 2 → 나무 활로 바꿔 들기 (돌 망치는 가방으로)");
            Check(!S.Equipped.ContainsKey(EquipSlot.Offhand) && S.Inventory.Count("wood_shield") == 1, "활은 두 손 → 방패는 가방으로");

            // 가까운 공룡 앞으로 (10m 남짓) → Tab
            var prey = S.Creatures.Where(c => !c.Dead).OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).First();
            yield return WalkTo(prey.Pos, 9f, teleportIfFar: 12f);
            yield return Wait(0.3f);
            yield return KeyState(kb, Key.Tab);
            yield return KeyState(kb, Key.None);
            yield return Wait(0.2f);
            var first = app.Player.Target;
            Check(first != null && app.Hud.TargetMarkShown, $"Tab → 타겟 {first?.State.Def.Name ?? "없음"}, 머리 위 ▼ {app.Hud.TargetMarkShown} (화면에 보이는 적 {app.Player.VisibleFoes().Count}마리)");
            if (app.Player.VisibleFoes().Count >= 2)
            {
                yield return KeyState(kb, Key.Tab);
                yield return KeyState(kb, Key.None);
                Check(app.Player.Target != null && app.Player.Target != first, $"Tab 한 번 더 → 다음 적 {app.Player.Target?.State.Def.Name}");
            }
            var aim = app.Player.Target;
            int arrows = S.Inventory.Count("arrow"), aimHp = aim != null ? aim.State.Hp : 0;
            int shots0 = Horango.Player.PlayerCombat.Shots;
            bool flight = false;
            float shootEnd = Time.time + 10f;
            while (aim != null && !aim.State.Dead && Horango.Player.PlayerCombat.Shots - shots0 < 3 && Time.time < shootEnd)
            {
                if (S.Dead) break;
                var d = Vec2.Distance(aim.Pos, S.PlayerPos);
                if (d > S.Gear.AttackRange) { app.Input.Scripted.Hold(GameAction.Attack, false); app.Input.Scripted.MoveOverride = new Vector2((aim.Pos - S.PlayerPos).X / d, (aim.Pos - S.PlayerPos).Z / d); }
                else { app.Input.Scripted.MoveOverride = null; app.Input.Scripted.Hold(GameAction.Attack, true); }
                if (!flight && FindAnyObjectByType<Horango.Fx.Projectile>() != null)
                {
                    flight = true;
                    app.Input.Scripted.Hold(GameAction.Attack, false);
                    yield return Shot("18_bow_shot", 12f, 40f);
                }
                yield return null;
            }
            app.Input.Scripted.Hold(GameAction.Attack, false);
            app.Input.Scripted.MoveOverride = null;
            yield return Wait(0.8f);
            int fired = Horango.Player.PlayerCombat.Shots - shots0;
            Check(fired > 0 && S.Inventory.Count("arrow") == arrows - fired && aim != null && (aim.State.Dead || aim.State.Hp < aimHp),
                  $"활 쏘기 {fired}발 → 화살 {arrows} → {S.Inventory.Count("arrow")}, {aim?.State.Def.Name} 체력 {aimHp} → {aim?.State.Hp}");
            if (app.Player.Target == null && aim != null && !aim.State.Dead) app.Player.CycleTarget();
            yield return KeyState(kb, Key.Escape);
            yield return KeyState(kb, Key.None);
            if (app.Menus != null && app.Menus.PauseOpen) app.Menus.Resume();   // 타겟이 이미 풀려 있었으면 Esc 가 일시정지 메뉴를 연다 — 닫고 이어 감
            yield return Wait(0.1f);
            Check(app.Player.Target == null && !app.Hud.TargetMarkShown, "Esc → 타겟 취소 (▼ 사라짐)");

            // 마법 지팡이 (돌 화로 레시피 — 시연은 바로 넣음): 마나를 씀
            TopUp(("amber_staff", 1));
            Check(S.Gear.Equip("amber_staff").Ok, "호박 지팡이 들기");
            S.Ranged.Refill();
            float mana0 = S.Ranged.Mana;
            var foe2 = S.Creatures.Where(c => !c.Dead).OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).First();
            yield return WalkTo(foe2.Pos, 8f, teleportIfFar: 12f);
            app.Player.CycleTarget();
            shots0 = Horango.Player.PlayerCombat.Shots;
            float castEnd = Time.time + 6f;
            bool fireShot = false;
            while (Horango.Player.PlayerCombat.Shots == shots0 && Time.time < castEnd && !S.Dead)
            {
                app.Input.Scripted.Hold(GameAction.Attack, true);
                yield return null;
            }
            app.Input.Scripted.Hold(GameAction.Attack, false);
            float castWait = Time.time + 1.5f;
            while (Time.time < castWait)
            {
                if (!fireShot && FindAnyObjectByType<Horango.Fx.Projectile>() != null) { fireShot = true; yield return Shot("18b_staff_shot", 12f, 40f); }
                yield return null;
            }
            Check(Horango.Player.PlayerCombat.Shots > shots0 && S.Ranged.Mana < mana0,
                  $"지팡이 불덩이 → 마나 {mana0:0} → {S.Ranged.Mana:0} (한 발 {S.Data.Item("amber_staff").Mana})");

            // 1 → 돌 망치로 다시, 3 → 열매 먹기
            yield return KeyState(kb, Key.Digit1);
            yield return KeyState(kb, Key.None);
            Check(S.Equipped[EquipSlot.Weapon] == "stone_hammer", "퀵슬롯 1 → 돌 망치로 바꿔 들기");
            S.Hp = S.MaxHp - 30;
            int berries = S.Inventory.Count("berry");
            yield return Wait(0.8f);
            yield return KeyState(kb, Key.Digit3);
            yield return KeyState(kb, Key.None);
            Check(S.Inventory.Count("berry") == berries - 1, $"퀵슬롯 3 → 열매 먹기 (열매 {berries} → {S.Inventory.Count("berry")})");
            InputSystem.RemoveDevice(kb);
            settings.backgroundBehavior = oldBg;
            settings.editorInputBehaviorInPlayMode = oldEditor;
            app.Player.ClearTarget();
            S.Hp = S.MaxHp;

            // 9y) 용병 (C3): 숙소 짓기 → 전사 고용(같이 다님)·궁수 고용(자리 없어 숙소) → 용병 창 → 같이 사냥
            TopUp(("merc_lodge", 1));
            foreach (var off in new[] { new Vec2(-3f, 2.5f), new Vec2(4f, 3f), new Vec2(-4f, -3f), new Vec2(0f, 5f), new Vec2(5f, -4f) })
            {
                yield return GoToCamp(off);
                yield return PlaceWithBuildMode("merc_lodge");
                if (S.Merc.HasLodge) break;
            }
            Check(S.Merc.HasLodge && S.Merc.LodgeNear, "용병 숙소 지음 (옆에 섬)");
            foreach (var kv in S.Data.Mercs.First(m => m.Id == "warrior").Hire) TopUp((kv.Key, kv.Value));
            var hw = S.Merc.Hire("warrior");
            foreach (var kv in S.Data.Mercs.First(m => m.Id == "archer").Hire) TopUp((kv.Key, kv.Value));
            var ha = S.Merc.Hire("archer");
            Check(hw.Ok && S.Merc.Get("warrior").Active && ha.Ok && !S.Merc.Get("archer").Following,
                  $"전사 고용({hw.Message}) · 궁수 고용({ha.Message}) — 기지 {S.Base.Level}단계 동행 {S.Merc.Slots}명");
            yield return Wait(1.0f);
            Check(app.Mercs.Live.Count() == 1, $"전사가 곁에 나타남 (화면 용병 {app.Mercs.Live.Count()}명)");
            app.Hud.ShowMercs(true);
            yield return Wait(0.5f);
            yield return Shot("19b_merc_panel");
            app.Hud.ShowMercs(false);
            var mfoe = S.Creatures.Where(c => !c.Dead && c.Def.Species == "Velociraptor").OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).FirstOrDefault();
            if (mfoe != null)
            {
                int mh0 = Horango.Player.MercsView.Hits;
                S.Hp = S.MaxHp;
                var wm = S.Merc.Get("warrior");
                if (wm != null) wm.Pos = mfoe.Pos + new Vec2(1.5f, -1f);   // 시연은 빨리 걸어서 전사가 뒤처짐 — 싸움 자리에 세움
                yield return Hunt(mfoe, "19_merc_fight");
                var wv = app.Mercs.Live.FirstOrDefault();
                float gap = wv != null ? Vec2.Distance(wv.State.Pos, S.PlayerPos) : 99f;
                Check(Horango.Player.MercsView.Hits > mh0, $"전사가 같이 싸움: 용병 타격 {Horango.Player.MercsView.Hits - mh0}번, {mfoe.Def.Name} {(mfoe.Dead ? "사냥" : "체력 " + mfoe.Hp)} · 곁까지 {gap:0.0}m");
            }

            // 9v) 전투 손맛 (M9): 망치 이어 치기 마무리(기절·밀쳐내기) → 방패 들고 막기
            {
                if (S.Inventory.Count("wood_shield") > 0) S.Gear.Equip("wood_shield");
                int stuns = 0, guards = 0;
                System.Action<CreatureState, StatusEffect> onStatus = (c, e) => { if (e == StatusEffect.Stun) stuns++; };
                System.Action<int> onBlock = _ => guards++;
                System.Action<CreatureState> onParry = _ => guards++;
                S.CreatureStatus += onStatus; S.Blocked += onBlock; S.Parried += onParry;
                int fin0 = Horango.Player.PlayerCombat.Finishers;
                S.Hp = S.MaxHp;
                // 체력이 넉넉한 짐승(아파토사우루스)에게 이어 치기 — 마무리 일격이 나올 때까지만
                var cfoe = S.Creatures.Where(c => !c.Dead && c.Def.Species == "Apatosaurus").OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).FirstOrDefault();
                if (cfoe != null)
                {
                    var cview = app.World.Creatures.First(c => c.State == cfoe);
                    yield return WalkTo(cfoe.Pos, cview.Radius + 2.5f, 10f);
                    float cend = Time.time + 10f;
                    bool cshot = false;
                    while ((Horango.Player.PlayerCombat.Finishers == fin0 || stuns == 0) && Time.time < cend && !cfoe.Dead && !S.Dead)
                    {
                        var to = cfoe.Pos - S.PlayerPos;
                        float d = to.Length;
                        if (d > cview.Radius + 1.6f) { app.Input.Scripted.Hold(GameAction.Attack, false); app.Input.Scripted.MoveOverride = new Vector2(to.X / d, to.Z / d); }
                        else { app.Input.Scripted.MoveOverride = null; app.Input.Scripted.Hold(GameAction.Attack, true); }
                        if (!cshot && Horango.Player.PlayerCombat.Finishers > fin0) { cshot = true; app.Input.Scripted.Hold(GameAction.Attack, false); yield return Wait(0.15f); yield return Shot("18b_finisher", 13f, 45f); }
                        yield return null;
                    }
                    app.Input.Scripted.Hold(GameAction.Attack, false);
                    app.Input.Scripted.MoveOverride = null;
                }
                Check(Horango.Player.PlayerCombat.Finishers > fin0 && stuns > 0,
                    $"망치 이어 치기 마무리 일격 {Horango.Player.PlayerCombat.Finishers - fin0}번 · 기절 {stuns}번 ({(S.Equipped.TryGetValue(EquipSlot.Weapon, out var cw) ? cw : "-")})");
                var bfoe = S.Creatures.Where(c => !c.Dead && c.Def.Species == "Velociraptor").OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).FirstOrDefault();
                if (bfoe != null && S.Combat.CanBlock)
                {
                    S.Hp = S.MaxHp;
                    S.Stamina.Refill();
                    yield return WalkTo(bfoe.Pos, 1.9f, 10f); // 늑대가 닿는 거리(1.7 + 몸 반지름 0.42)보다 안쪽 — 사이에 덤불이 있어도 물 수 있게
                    bfoe.Angry = true;
                    float bend = Time.time + 8f;
                    while (guards == 0 && Time.time < bend && !S.Dead)
                    {
                        var near = S.Creatures.Where(c => !c.Dead && c.Def.Damage > 0).OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).FirstOrDefault() ?? bfoe;
                        var to = near.Pos - S.PlayerPos;
                        app.Player.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
                        app.Player.Apply();
                        app.Input.Scripted.Hold(GameAction.Block, true);
                        yield return null;
                    }
                    // 사진은 막은 뒤에 찍는다 — 막는 도중에 찍으면 그 몇 프레임 동안 적 쪽으로 못 돌아 옆에서 맞는다
                    yield return Shot("18c_block", 13f, 45f);
                    // 원화 3D 장비(A2)가 손에 들렸나: 무기·방패 오브젝트 아래 메시 이름
                    string MeshOf(string prefix) { var go = app.Player.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(prefix)); var mf = go != null ? go.GetComponentInChildren<MeshFilter>(true) : null; return go == null ? "없음" : mf != null ? mf.sharedMesh.name : "메시 없음"; }
                    string wm = MeshOf("Weapon_"), sm = MeshOf("Shield_");
                    Check(wm != "없음" && sm != "없음", $"손에 든 모델 — 무기 {wm} · 방패 {sm}");
                    yield return Wait(0.3f);
                    app.Input.Scripted.Hold(GameAction.Block, false);
                    Check(guards > 0, $"방패로 막음 {guards}번 (막는 비율 {S.Combat.BlockReduce:P0}) · 체력 {S.Hp:0} · 막는 중 {S.Blocking} · 방패 {S.Combat.CanBlock}");
                    if (!bfoe.Dead) yield return Hunt(bfoe, "18d_after_block");
                }
                S.CreatureStatus -= onStatus; S.Blocked -= onBlock; S.Parried -= onParry;
            }

            // 9w) 지역 (M8): 출정 문 앞 E → 지역 창(잠김) → 우두머리 랩터 처치로 열림 → 뼈 골짜기 늪 → 화톳불에서 마을로
            {
                var gate = S.Buildings.Values.First(b => b.Type == RegionSystem.Gate);
                yield return WalkTo(gate.Center + new Vec2(0, -1.6f), 0.5f, 6f);
                app.Hud.CloseAll();
                app.Input.Scripted.Hold(GameAction.Interact, true);
                yield return Wait(0.2f);
                app.Input.Scripted.Hold(GameAction.Interact, false);
                yield return Wait(0.3f);
                Check(app.Hud.RegionsOpen, "출정 문 앞에서 E → 지역 창");
                bool alphaEarly = S.Bosses.Contains("AlphaRaptor");   // 앞 사냥에서 우두머리가 끼어 쓰러졌으면 이미 열려 있음
                Check(alphaEarly || !S.Regions.CanTravel("bonevale", out var rwhy0), "뼈 골짜기 늪은 처음엔 잠김" + (alphaEarly ? " (앞 사냥에서 우두머리를 이미 잡아 열려 있음)" : ""));
                yield return Shot("20_regions_locked");
                var alpha = S.Creatures.First(c => c.Def.Species == "AlphaRaptor");
                while (!alpha.Dead) S.Combat.HitCreature(alpha, 9999);   // 우두머리 처치는 시연에서 힘으로 바로
                yield return Wait(0.4f);
                Check(S.Regions.CanTravel("bonevale", out var rwhy1), "우두머리 늑대를 잡자 뼈 골짜기 늪이 열림 " + (rwhy1 ?? ""));
                yield return Shot("20b_regions_open");
                int stone0 = S.Inventory.Count("stone"), lv0 = S.Base.Level;
                string wep0 = S.Equipped.TryGetValue(EquipSlot.Weapon, out var rw0) ? rw0 : "";
                int buildings0 = S.Buildings.Count;
                yield return TravelTo("bonevale");
                Check(S.Region.Id == "bonevale" && S.Inventory.Count("stone") == stone0 && (S.Equipped.TryGetValue(EquipSlot.Weapon, out var rw1) ? rw1 : "") == wep0 && S.Base.Level == lv0,
                    $"뼈 골짜기 늪 도착: 맵 {S.Island.Field.Size}m · 캘 것 {S.Nodes.Count} · 짐승 {S.Creatures.Count} · 가방·장비 그대로 · 마을 {S.Base.Level}단계 · 용병 {app.Mercs.Live.Count()}명");
                yield return Shot("21_bonevale", 30f, 55f);
                yield return WalkTo(S.Island.Field.Pond + new Vec2(9, -5), 1.5f, 10f);
                yield return Shot("22_bonevale_swamp", 26f, 50f);
                var fire = S.Buildings.Values.First(b => b.Type == "campfire");
                yield return WalkTo(fire.Center + new Vec2(1.4f, -1.2f), 0.5f, 8f);
                Check(S.Regions.CanTravel(GameData.VillageId, out var rwhy2), "화톳불 곁에서 마을로 갈 수 있음 " + (rwhy2 ?? ""));
                yield return TravelTo(GameData.VillageId);
                Check(S.InVillage && S.Buildings.Count == buildings0 && S.Bosses.Contains("AlphaRaptor"),
                    $"마을로 돌아옴 — 건물 {S.Buildings.Count}채 그대로, 우두머리 기록 유지");
                yield return Shot("23_back_home");
                // 잿불 산도 한 번 (화산 트리케라톱스 처치는 기록만 넣어서)
                S.Bosses.Add("VolcanicTrike");
                yield return WalkTo(gate.Center + new Vec2(0, -1.6f), 0.5f, 6f);
                yield return TravelTo("emberpeak");
                Check(S.Region.Id == "emberpeak" && S.Creatures.Any(c => c.Def.Species == "TyrantKing") && S.Nodes.Values.Count(n => n.Def.Kind == "rock_dark") > 5,
                    $"잿불 산 도착: 맵 {S.Island.Field.Size}m · 흑요석 바위 {S.Nodes.Values.Count(n => n.Def.Kind == "rock_dark")} · 짐승 {S.Creatures.Count}");
                yield return Shot("24_emberpeak", 30f, 55f);
                yield return WalkTo(S.Island.Field.Badlands + new Vec2(-4, -10), 1.5f, 10f);
                yield return Shot("25_emberpeak_ash", 26f, 50f);
                var fire2 = S.Buildings.Values.First(b => b.Type == "campfire");
                yield return WalkTo(fire2.Center + new Vec2(1.4f, -1.2f), 0.5f, 8f);
                yield return TravelTo(GameData.VillageId);
                Check(S.InVillage, "잿불 산에서도 마을로 돌아옴");

                // 던전 (M10): 드라우그 무덤 — 전투방(문) → 무덤왕 → 보상 상자 → 귀환
                yield return WalkTo(gate.Center + new Vec2(0, -1.6f), 0.5f, 6f);
                yield return TravelTo("barrow");
                var DL = S.Regions.Layout;
                Check(S.Region.Dungeon && DL != null && S.Buildings.Values.Any(b => b.Type == RegionSystem.Door),
                    $"드라우그 무덤 입장: 방 {DL?.Rooms.Count} ({string.Join("·", DL?.Rooms.Select(r => r.Kind.ToString()) ?? new string[0])}) · 적 {S.Creatures.Count} · 문 {S.Buildings.Values.Count(b => b.Type == RegionSystem.Door)}칸");
                yield return Shot("26_barrow_entrance", 26f, 55f);
                var room1 = DL.Rooms.First(r => r.Kind == RoomKind.Battle);
                var dfoe = S.Creatures.First(c => c.Spawn.Room == room1.Index && !c.Dead);
                S.Hp = S.MaxHp;
                yield return Hunt(dfoe, "27_draugr_fight");
                S.Hp = S.MaxHp;
                yield return WalkTo(new Vec2(room1.DoorX - 3.5f, room1.DoorZ + 0.5f), 0.8f, 8f);
                yield return Shot("27b_grave_door", 24f, 45f);
                foreach (var c in S.Creatures.Where(c => c.Spawn.Room == room1.Index && !c.Dead)) while (!c.Dead) S.Combat.HitCreature(c, 9999);
                yield return Wait(0.5f);
                Check(!S.Buildings.Values.Any(b => b.Type == RegionSystem.Door && b.X == room1.DoorX), $"첫 전투방을 비우자 문이 열림 (드라우그 {(dfoe.Dead ? "직접 쓰러뜨림" : "남음")})");
                var bossRoom = DL.Rooms.Last();
                foreach (var c in S.Creatures.Where(c => c.Spawn.Room != bossRoom.Index && !c.Dead)) while (!c.Dead) S.Combat.HitCreature(c, 9999);
                S.Hp = S.MaxHp;
                // 열린 문 너머 통로와 보물방 (던전 벽·횃불 확인용 사진)
                yield return WalkTo(new Vec2(room1.DoorX + 2.5f, room1.DoorZ + 0.5f), 0.8f, 8f);
                yield return Shot("27c_barrow_hall", 17f, 40f);
                var troom = DL.Rooms.FirstOrDefault(r => r.Kind == RoomKind.Treasure);
                if (troom != null)
                {
                    yield return WalkTo(troom.Center + new Vec2(-1.5f, -1.2f), 1f, 6f);
                    yield return Shot("27d_barrow_treasure", 17f, 40f);
                }
                yield return WalkTo(bossRoom.Center + new Vec2(-7f, 0), 1.2f, 8f);
                yield return Wait(0.6f);
                yield return Shot("28_grave_king", 20f, 50f);
                var king = S.Creatures.First(c => c.Def.Species == "GraveKing");
                while (!king.Dead) S.Combat.HitCreature(king, 9999);
                yield return Wait(0.8f);
                var rchest = S.Buildings.Values.FirstOrDefault(b => b.Storage != null && bossRoom.Contains(b.Center, 1));
                Check(S.Regions.DungeonCleared && rchest != null && rchest.Storage.Count("rune_stone") > 0,
                    $"무덤왕 처치 → 보상 상자(룬석 {rchest?.Storage.Count("rune_stone")}·무덤 은 {rchest?.Storage.Count("grave_silver")})와 화톳불");
                yield return Shot("29_barrow_cleared", 22f, 55f);
                var exitFire = S.Buildings.Values.First(b => b.Type == "campfire" && bossRoom.Contains(b.Center, 2));
                yield return WalkTo(exitFire.Center + new Vec2(1.4f, -1.2f), 0.5f, 6f);
                yield return TravelTo(GameData.VillageId);
                Check(S.InVillage, "던전에서 마을로 돌아옴");

                // 룬 (M10b): 보상 상자 룬을 챙겨 마을 룬 제단에서 무기에 새김
                foreach (var rn in S.Data.Runes) { int k = rchest.Storage.Count(rn.Id); if (k > 0) S.Inventory.Add(rn.Id, k); }
                S.Inventory.Add("rune_stone", rchest.Storage.Count("rune_stone"));
                S.Inventory.Add("rune_might", 1);
                var (ax, az) = S.Map.NearestFree((int)S.PlayerPos.X + 2, (int)S.PlayerPos.Z + 1);
                S.Construction.AddBuilding(RuneSystem.Altar, ax, az, 0);
                yield return Wait(0.5f);
                int rscore0 = S.Gear.Score;
                string wpn = S.Equipped.TryGetValue(EquipSlot.Weapon, out var ww) ? ww : null;
                var rr = S.Gear.Use("rune_might");
                Check(rr.Ok && S.Gear.Score > rscore0, $"룬 제단에서 {S.Data.NameOf(wpn)}에 힘 룬 새김: {rr.Message} · 챙긴 룬 {string.Join("·", S.Data.Runes.Where(x => S.Inventory.Count(x.Id) > 0).Select(x => S.Data.NameOf(x.Id)))}");
                yield return Shot("30_rune_altar", 12f, 50f);

                // 장비 스킬 (M11a): 스킬석을 제단에서 낀 무기에 새기고, 스킬 칸을 눌러 앞의 짐승에게 씀
                var wdef = S.Gear.EquippedDef(EquipSlot.Weapon);
                var skill = S.Data.GearSkills.FirstOrDefault(k => k.Shape != SkillShape.Buff && GearSkillSystem.Fits(k, wdef));
                if (skill == null) Check(false, $"낀 무기({wdef?.Id ?? "없음"})에 새길 스킬이 없음");
                else
                {
                    S.Inventory.Add(skill.Id, 1);
                    int sscore0 = S.Gear.Score;
                    var sr = S.Gear.Use(skill.Id);
                    yield return Wait(0.3f);
                    Check(sr.Ok && S.Skill.At(0) == skill && S.Gear.Score > sscore0 && app.Hud.Skills.SlotVisible(0),
                        $"스킬석을 {S.Data.NameOf(wdef.Id)}에 새김: {sr.Message} · 장비 점수 {sscore0} → {S.Gear.Score} · 스킬 칸 표시 {app.Hud.Skills.SlotVisible(0)}");
                    var skillPrey = S.Creatures.Where(c => !c.Dead).OrderBy(c => Vec2.Distance(c.Pos, S.PlayerPos)).First();
                    float yaw = app.Player.Yaw * Mathf.Deg2Rad;
                    skillPrey.Pos = S.PlayerPos + new Vec2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * (1.6f + skillPrey.Radius);
                    skillPrey.Hp = Mathf.Max(skillPrey.Hp, skillPrey.Def.Hp);
                    S.Stamina.Refill();
                    while (app.Player.View.Busy) yield return null;
                    yield return Wait(0.2f);
                    int casts0 = Horango.Player.PlayerSkills.Casts, landed0 = Horango.Player.PlayerSkills.Landed, hp0 = skillPrey.Hp;
                    float skillSt0 = S.Stamina.Value;
                    int fx0 = Horango.Fx.SkillFx.Played;
                    app.Hud.SkillUse(0);
                    // 이펙트가 뜬 직후(판정 순간) 사진
                    for (float w = 0; w < 2f && Horango.Fx.SkillFx.Played == fx0; w += Time.deltaTime) yield return null;
                    yield return Wait(0.1f);
                    yield return Shot("31_skill_cast", 11f, 48f);
                    yield return Wait(0.6f);
                    Check(Horango.Fx.SkillFx.Played > fx0 && Horango.Player.PlayerSkills.Casts == casts0 + 1 && Horango.Player.PlayerSkills.Landed > landed0 && (skillPrey.Hp < hp0 || skillPrey.Dead) && S.Skill.CooldownLeft(skill) > 0,
                        $"스킬 '{skill.Name}' 사용: 맞힌 적 {Horango.Player.PlayerSkills.Landed - landed0} · {skillPrey.Def.Name} 체력 {hp0} → {(skillPrey.Dead ? 0 : skillPrey.Hp)} · 기력 {skillSt0:0} → {S.Stamina.Value:0} · 쿨타임 {S.Skill.CooldownLeft(skill):0.0}초");
                    bool again = app.Player.UseSkill(0);
                    Check(!again, "쿨타임 중에는 다시 못 씀");
                    // 터치 모드에서 스킬 버튼 자리 (다른 버튼과 겹치지 않는지 사진으로)
                    app.Hud.SetTouchMode(true, false);
                    yield return Wait(0.3f);
                    yield return Shot("31b_touch_skill", 21f, 50f, 1600, 720);
                    app.Hud.SetTouchMode(false, false);
                    yield return Wait(0.2f);
                }

                // 뼈비늘 방어구 세트를 실제로 입은 모습 (원화 모델 — 머리·몸·방패가 몸에 맞는지 사진으로 확인)
                foreach (var id in new[] { "bone_scale_helmet", "bone_scale_armor", "bone_scale_shield" })
                {
                    if (S.Inventory.Count(id) == 0) S.Inventory.Add(id, 1);
                    S.Gear.Equip(id);
                }
                foreach (var c in S.Creatures) if (!c.Dead && Vec2.Distance(c.Pos, S.PlayerPos) < 6f) c.Pos = S.PlayerPos + new Vec2(-14f, 10f);
                while (app.Player.View.Busy) yield return null;
                yield return Face(200f);
                yield return Wait(0.4f);
                Check(S.Equipped.TryGetValue(EquipSlot.Head, out var bh) && bh == "bone_scale_helmet" && S.Equipped.TryGetValue(EquipSlot.Offhand, out var bo) && bo == "bone_scale_shield",
                    $"뼈비늘 세트 착용: 방어 {S.Gear.Armor} · 장비 점수 {S.Gear.Score}");
                yield return Shot("32_bone_scale_worn", 6.5f, 32f);
            }

            // 9z) 효과음 (M8 일부): 실제 게임 동작이 소리를 냈는지 (배치 모드라 귀로는 못 듣고 횟수만)
            {
                var sp = Horango.Fx.Sfx.Played;
                int N(string k) => sp.TryGetValue(k, out var n) ? n : 0;
                Check(N("chop") > 0 && N("hit") > 0 && N("step") > 0 && N("loot") > 0 && N("bow") + N("magic") > 0,
                    "효과음: " + string.Join(" ", sp.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}{kv.Value}")));
            }

            // 10) 저장 → 불러오기 점검
            var save = SaveData.From(S);
            var back = SaveData.FromJson(save.ToJson()).Restore(S.Data, IslandGenerator.Generate(S.Data));
            Check(back.Buildings.Count == S.Buildings.Count && back.Inventory.Count("wood") == S.Inventory.Count("wood")
                  && back.Equipped[EquipSlot.Weapon] == "stone_hammer" && back.Tools.TryGetValue(ToolType.Axe, out var axe) && axe == "stone_axe",
                  $"저장·불러오기 (건물 {back.Buildings.Count}, 나무 {back.Inventory.Count("wood")}, 생산도구 {back.Tools.Count}칸)");

            // 11) 터치 모드 — 휴대폰 비율(20:9) 화면에서 조이스틱·버튼을 실제 화면 이벤트로 눌러 봄
            app.Hud.SetTouchMode(true, false);
            yield return Wait(0.3f);
            var p0 = S.PlayerPos;
            yield return TouchStickHold(new Vector2(-1f, 0.2f), 0.9f);
            float moved = Vec2.Distance(p0, S.PlayerPos);
            Check(moved > 1f, $"터치 조이스틱으로 걷기 {moved:0.0}m");
            yield return Shot("13_touch_hud", 21f, 50f, 1600, 720);
            yield return TouchTap(GameAction.Inventory);
            Check(app.Hud.AnyPanelOpen, "터치 [가방] → 가방 창");
            yield return Shot("14_touch_inventory", 21f, 50f, 1600, 720);
            // 손가락 크기: 터치 모드 가방 칸은 창째로 커짐 (PC 58)
            TopUp(("berry", 3));
            app.Hud.RefreshAll();
            yield return Wait(0.1f);
            var tipSlot = app.Hud.InventorySlotOf("berry");
            float units = tipSlot != null ? app.Hud.SlotUnits(tipSlot) : 0;
            Check(units >= 80, $"터치 가방 칸 크기 {units:0} (PC 58 · 20:9 휴대폰 400dpi면 약 {units * 1.578f / 157.5f:0.00}cm)");
            // 길게 누르기 = 설명 (먹지 않음)
            if (tipSlot != null)
            {
                int berryN = S.Inventory.Count("berry");
                var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(tipSlot.gameObject, ev, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(SlotView.LongPressSec + 0.25f);   // 길게 누르기는 실제 시간으로 잰다 (시연은 빨리 돌림)
                Check(app.Hud.TipShown && app.Hud.TipText.Contains("열매"), "터치 가방 칸 길게 누르기 → 설명 뜸");
                yield return Shot("14b_touch_tip", 21f, 50f, 1600, 720);
                ExecuteEvents.Execute(tipSlot.gameObject, ev, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(tipSlot.gameObject, ev, ExecuteEvents.pointerClickHandler);
                yield return Wait(0.1f);
                Check(!app.Hud.TipShown && S.Inventory.Count("berry") == berryN, "손 떼면 설명 닫힘 · 길게 누른 건 먹지 않음");
            }
            // 터치에선 가방·제작이 하나씩 (둘 다 화면 가운데에 크게)
            Check(app.Hud.Touch.ButtonFor(GameAction.Attack) == null && app.Hud.Touch.ButtonFor(GameAction.Cancel) != null,
                  "창이 열리면 창 뒤 오른쪽 버튼은 숨김 ([닫기]만)");
            yield return TouchTap(GameAction.Cancel);
            yield return TouchTap(GameAction.Craft);
            Check(app.Hud.CraftOpen, "터치 [제작] → 제작 창");
            yield return Shot("14c_touch_craft", 21f, 50f, 1600, 720);
            app.Hud.ToggleInventory();   // 키보드 I (터치 모드에선 둘 다 화면 가운데라 하나씩)
            Check(app.Hud.InventoryOpen && !app.Hud.CraftOpen, "터치 모드에서 가방을 열면 제작 창은 닫힘");
            yield return TouchTap(GameAction.Cancel);
            Check(!app.Hud.AnyPanelOpen, "터치 [닫기] → 창 닫힘");
            TopUp(("wood_wall", 2));
            yield return TouchTap(GameAction.Build);
            var placeBtn = app.Hud.Touch.ButtonFor(GameAction.Attack);
            Check(app.Player.Building && placeBtn != null && placeBtn.Label == "짓기" && app.Hud.Touch.ButtonFor(GameAction.Demolish) != null,
                  "터치 [건축] → 건축 모드, 버튼이 짓기·돌리기·◀▶·끝·철거로 바뀜");
            yield return Shot("15_touch_build", 14f, 50f, 1600, 720);
            yield return TouchTap(GameAction.Build);
            Check(!app.Player.Building, "터치 [끝] → 건축 모드 끝");
            S.Stamina.Refill();
            yield return Wait(0.7f);
            float stTouch = S.Stamina.Value;
            yield return TouchTap(GameAction.Roll);
            Check(S.Stamina.Value < stTouch, "터치 [구르기] → 구름 (기력 씀)");
            Check(app.Hud.Touch.ButtonFor(GameAction.Target) != null, "터치 [타겟] 버튼 있음 (누를 때마다 다음 적, 마지막 다음은 끔)");
            app.Hud.SetTouchMode(false, false);
            yield return Wait(0.2f);

            yield return Shot("12_base_overview", 26f, 55f);
            File.WriteAllLines(Path.Combine(OutDir, "demo_report.txt"), Report);
            Debug.Log($"[demo] 끝: 실패 {Failures.Count} / 점검 {Report.Count}");
            Time.timeScale = 1f;
            Done = true;
            if (QuitWhenDone && !Application.isEditor) Application.Quit(Failures.Count == 0 ? 0 : 1);
        }

        // ───────────────────────── 동작

        NodeState NearestNode(System.Func<string, bool> kind)
        {
            return S.Nodes.Values.Where(n => !n.Depleted && kind(n.Def.Kind))
                .OrderBy(n => Vec2.Distance(S.PlayerPos, new Vec2(n.Spawn.X, n.Spawn.Z))).First();
        }

        /// <summary>구르기를 옆에서 보이게: 동쪽이나 서쪽 중 트인 쪽 (둘 다 막히면 가장 트인 쪽).</summary>
        Vector2 SideDir()
        {
            foreach (var d in new[] { new Vector2(1, 0), new Vector2(-1, 0) })
            {
                bool free = true;
                for (int k = 1; k <= 5 && free; k++)
                    if (S.Map.IsSolid(Mathf.FloorToInt(S.PlayerPos.X + d.x * k * 0.8f), Mathf.FloorToInt(S.PlayerPos.Z))) free = false;
                if (free) return d;
            }
            return OpenDir();
        }

        /// <summary>지금 자리에서 가장 멀리 막힘 없는 방향 (8방향 중, steps×0.8m 까지 보면 바로 그 방향).</summary>
        Vector2 OpenDir(int steps = 6)
        {
            Vector2 best = new Vector2(0, 1);
            int bestFree = -1;
            for (int a = 0; a < 8; a++)
            {
                float ang = a * Mathf.PI / 4;
                var d = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                int free = 0;
                while (free < steps)
                {
                    int x = Mathf.FloorToInt(S.PlayerPos.X + d.x * (free + 1) * 0.8f), z = Mathf.FloorToInt(S.PlayerPos.Z + d.y * (free + 1) * 0.8f);
                    if (S.Map.IsSolid(x, z)) break;
                    free++;
                }
                if (free >= steps) return d;
                if (free > bestFree) { bestFree = free; best = d; }
            }
            return best;
        }

        void TopUp(params (string id, int n)[] items)
        {
            foreach (var (id, n) in items)
            {
                int add = Mathf.Max(0, n - S.Inventory.Count(id));
                if (add > 0) { S.Inventory.Add(id, add); Report.Add($"  (보충: {S.Data.NameOf(id)} +{add})"); }
            }
        }

        bool Craft(string id)
        {
            var r = S.Data.Recipes.First(x => x.Out == id);
            var res = S.Crafting.Craft(r);
            if (!res.Ok) Debug.Log($"[demo] {id} 제작 실패: {res.Message}");
            return res.Ok;
        }

        IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        /// <summary>지역 옮기기 (화면을 통째로 다시 지음) — 끝나면 새 HUD·카메라로 다시 찍게 묶는다.</summary>
        IEnumerator TravelTo(string id)
        {
            bool ok = app.Travel(id);
            if (!ok) { Check(false, "지역 이동 실패: " + id); yield break; }
            while (app.Traveling || app.Player == null || app.Rig == null) yield return null;
            if (renderToTexture) app.Hud.UseCamera(app.Rig.Camera);
            yield return Wait(1.2f);
        }

        IEnumerator WalkTo(Vec2 goal, float stop, float teleportIfFar = 999f, float timeout = 12f)
        {
            if (Vec2.Distance(S.PlayerPos, goal) > teleportIfFar)
            {
                var dir = S.PlayerPos - goal;
                float len = Mathf.Max(0.01f, dir.Length);
                var near = goal + dir * (4f / len);
                var (fx, fz) = S.Map.NearestFree((int)near.X, (int)near.Z);
                S.PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
                app.Rig.Snap();
                yield return null;
            }
            float end = Time.time + timeout, lastProgress = Time.time;
            float best = float.MaxValue;
            while (Vec2.Distance(S.PlayerPos, goal) > stop && Time.time < end)
            {
                var to = goal - S.PlayerPos;
                float d = to.Length;
                if (d < best - 0.05f) { best = d; lastProgress = Time.time; }
                if (Time.time - lastProgress > 1.5f)
                {
                    // 막힘: 옆으로 비켜 가기
                    app.Input.Scripted.MoveOverride = new Vector2(-to.Z / d, to.X / d);
                    yield return Wait(0.35f);
                    lastProgress = Time.time;
                    continue;
                }
                app.Input.Scripted.MoveOverride = new Vector2(to.X / d, to.Z / d);
                yield return null;
            }
            app.Input.Scripted.MoveOverride = Vector2.zero;
            yield return null;
            app.Input.Scripted.MoveOverride = null;
        }

        IEnumerator GoToCamp(Vec2? offset = null)
        {
            var c = S.Island.Field.Camp + (offset ?? new Vec2(2f, -2f));
            var (fx, fz) = S.Map.NearestFree((int)c.X, (int)c.Z);
            S.PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
            app.Rig.Snap();
            yield return Wait(0.2f);
        }

        IEnumerator Face(float yawDeg)
        {
            var dir = new Vector2(Mathf.Sin(yawDeg * Mathf.Deg2Rad), Mathf.Cos(yawDeg * Mathf.Deg2Rad));
            for (int i = 0; i < 30 && Mathf.Abs(Mathf.DeltaAngle(app.Player.Yaw, yawDeg)) > 3f; i++)
            {
                app.Input.Scripted.MoveOverride = dir * 0.16f; // 거의 제자리에서 몸만 돌림
                yield return null;
            }
            app.Input.Scripted.MoveOverride = null;
            yield return null;
        }

        IEnumerator GatherUntilDone(NodeState node, string shotName, System.Action<int> swings = null)
        {
            int count = 0, lastHp = node.Hp;
            bool shot = false;
            float start = Time.time, end = start + 25f;
            app.Input.Scripted.Hold(GameAction.Interact, true);
            while (!node.Depleted && Time.time < end)
            {
                if (node.Hp != lastHp) { count++; lastHp = node.Hp; }
                // 휘두르는 중에 한 장 (생산도구는 한두 번에 끝나서 첫 휘두르기에서 찍음)
                if (!shot && shotName != null && app.Player.GetComponent<CharacterView>().Busy && Time.time > start + 0.25f)
                {
                    shot = true;
                    app.Input.Scripted.Hold(GameAction.Interact, false);
                    yield return Wait(0.25f);
                    yield return Shot(shotName, 9f, 40f);
                    app.Input.Scripted.Hold(GameAction.Interact, true);
                }
                yield return null;
            }
            if (node.Depleted) count++;
            app.Input.Scripted.Hold(GameAction.Interact, false);
            swings?.Invoke(count);
            yield return Wait(0.5f);
        }

        IEnumerator PlaceWithBuildMode(string type, string shotName = null)
        {
            if (!app.Player.Building) app.Player.ToggleBuild();
            app.Player.SelectBuild(type);
            yield return null;
            yield return Wait(0.3f);
            if (shotName != null) yield return Shot(shotName, 12f, 48f);
            app.Input.Scripted.Hold(GameAction.Attack, true);
            yield return null;
            yield return null;
            app.Input.Scripted.Hold(GameAction.Attack, false);
            yield return Wait(0.6f);
            app.Player.ExitBuild();
        }

        IEnumerator Hunt(CreatureState target, string shotName)
        {
            var view = app.World.Creatures.First(c => c.State == target);
            yield return WalkTo(target.Pos, view.Radius + 2.5f, teleportIfFar: 10f);
            float end = Time.time + 40f;
            bool shot = false;
            while (!target.Dead && Time.time < end)
            {
                if (S.Dead) { yield return Wait(4f); S.Hp = S.MaxHp; }
                var to = target.Pos - S.PlayerPos;
                float d = to.Length;
                if (d > view.Radius + 1.6f)
                {
                    app.Input.Scripted.Hold(GameAction.Attack, false);
                    app.Input.Scripted.MoveOverride = new Vector2(to.X / d, to.Z / d);
                }
                else
                {
                    app.Input.Scripted.MoveOverride = null;
                    app.Input.Scripted.Hold(GameAction.Attack, true);
                    if (!shot && target.Hp < target.Def.Hp * 0.75f)
                    {
                        shot = true;
                        app.Input.Scripted.Hold(GameAction.Attack, false);
                        yield return Wait(0.2f);
                        yield return Shot(shotName, 13f, 45f);
                    }
                }
                yield return null;
            }
            app.Input.Scripted.Hold(GameAction.Attack, false);
            app.Input.Scripted.MoveOverride = null;
            yield return Wait(1.2f);
        }

        // ───────────────────────── 사진

        /// <summary>가상 키보드의 눌린 키를 바꾼다 (Key.None = 모두 뗌). 다음 프레임에 들어감.</summary>
        IEnumerator KeyState(Keyboard kb, Key key, Key with = Key.None)
        {
            // 시연 도중 진짜 키보드에 입력이 들어오면(사용자가 PC를 쓰는 중) "지금 키보드"가 그쪽으로 넘어가 가상 키가 안 읽힌다 → 누를 때마다 되찾는다
            kb.MakeCurrent();
            InputSystem.QueueStateEvent(kb, key == Key.None ? new KeyboardState() : with == Key.None ? new KeyboardState(key) : new KeyboardState(key, with));
            yield return null;
            yield return null;
        }

        /// <summary>칸(가방·장비)을 실제 UI 끌기 이벤트로 퀵슬롯 k 번 칸에 끌어다 놓는다.</summary>
        IEnumerator DragToQuick(SlotView src, int k)
        {
            if (src == null) { Check(false, $"끌 칸 없음 → 퀵슬롯 {k + 1}"); yield break; }
            yield return DragTo(src, app.Hud.Quick.Slot(k).gameObject);
        }

        /// <summary>칸을 실제 UI 끌기 이벤트로 다른 칸(퀵슬롯·버리기) 위에 끌어다 놓는다.</summary>
        IEnumerator DragTo(SlotView src, GameObject dst)
        {
            if (src == null) { Check(false, "끌 칸 없음 → " + dst.name); yield break; }
            var ev = new PointerEventData(EventSystem.current) { pointerDrag = src.gameObject, position = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            ExecuteEvents.Execute(src.gameObject, ev, ExecuteEvents.beginDragHandler);
            yield return null;
            ExecuteEvents.Execute(src.gameObject, ev, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(dst, ev, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(src.gameObject, ev, ExecuteEvents.endDragHandler);
            yield return null;
        }

        /// <summary>터치 버튼을 실제 화면 이벤트(누르기→떼기)로 한 번 누른다.</summary>
        IEnumerator TouchTap(GameAction action)
        {
            var b = app.Hud.Touch.ButtonFor(action);
            if (b == null) { Check(false, $"터치 버튼 없음: {action}"); yield break; }
            var ev = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerDownHandler);
            yield return null;
            yield return null;
            ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerUpHandler);
            yield return Wait(0.3f);
        }

        /// <summary>조이스틱 구역의 기본 자리를 누르고 dir 쪽 끝까지 끈 채 seconds 동안 있다가 뗀다.</summary>
        IEnumerator TouchStickHold(Vector2 dir, float seconds)
        {
            var st = app.Hud.Touch.Stick;
            var zone = st.Zone;
            var cam = st.EventCamera;
            Vector2 ToScreen(Vector2 local) => RectTransformUtility.WorldToScreenPoint(cam, zone.TransformPoint(local + zone.rect.min));
            var ev = new PointerEventData(EventSystem.current) { pointerId = 7, position = ToScreen(st.Home) };
            ExecuteEvents.Execute(st.gameObject, ev, ExecuteEvents.pointerDownHandler);
            yield return null;
            ev.position = ToScreen(st.Home + dir.normalized * TouchStick.Radius);
            ExecuteEvents.Execute(st.gameObject, ev, ExecuteEvents.dragHandler);
            yield return Wait(seconds);
            ExecuteEvents.Execute(st.gameObject, ev, ExecuteEvents.pointerUpHandler);
            yield return Wait(0.2f);
        }

        IEnumerator Shot(string name, float distance = 21f, float pitch = 50f, int w = 1600, int h = 900)
        {
            app.World.View.UpdateCutaway(app.Player.transform.position);
            var rig = app.Rig;
            float d0 = rig.Distance, p0 = rig.Pitch;
            rig.Distance = distance;
            rig.Pitch = pitch;
            rig.Snap();
            yield return null;
            string path = Path.Combine(OutDir, name + ".png");
            if (renderToTexture)
            {
                var cam = rig.Camera;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                if (w != 1600 || h != 900)
                {
                    // 다른 비율(휴대폰 20:9)이면 UI가 새 크기로 다시 놓일 때까지 한두 프레임 기다림
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                }
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                RenderTexture.active = null;
                cam.targetTexture = null;
                Destroy(rt);
                Destroy(tex);
            }
            else
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(path);
                yield return null;
            }
            rig.Distance = d0;
            rig.Pitch = p0;
            Report.Add("  [사진] " + name);
        }
    }
}
