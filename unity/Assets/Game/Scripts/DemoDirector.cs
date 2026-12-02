using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Horango.Core;
using Horango.Input;
using Horango.UI;
using Horango.World;
using UnityEngine;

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
            yield return Wait(1.0f);
            yield return Shot("01_camp");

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

            // 4) 돌도끼로 나무 — 맨손보다 적게 휘두름
            var tree2 = NearestNode(k => k.StartsWith("tree_common"));
            yield return WalkTo(new Vec2(tree2.Spawn.X, tree2.Spawn.Z), 1.3f, teleportIfFar: 15f);
            int swings = 0;
            yield return GatherUntilDone(tree2, "05_chop_axe", n => swings = n);
            Check(swings > 0 && swings <= (tree2.Def.Hp + 1) / 2 + 1, $"돌도끼로 나무 베기: {swings}번 (맨손 {tree2.Def.Hp}번)");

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
            yield return Shot("07_chest");
            app.Hud.CloseChest();
            yield return Face(180f);
            yield return PlaceWithBuildMode("wood_wall");
            yield return Face(160f);
            yield return PlaceWithBuildMode("wood_wall");

            // 6) 돌창 들고 파라사우롤로푸스 사냥
            Check(S.Gear.Equip("stone_spear").Ok, "돌창 장착");
            var para = S.Creatures.First(c => c.Def.Species == "Parasaurolophus" && !c.Dead);
            yield return Hunt(para, "08_hunt_para");
            Check(para.Dead, "파라사우롤로푸스 사냥");
            Check(S.Inventory.Count("hide") > 0 && S.Inventory.Count("meat_raw") > 0, $"사냥 드랍 → 가죽 {S.Inventory.Count("hide")}, 생고기 {S.Inventory.Count("meat_raw")}, 뼈 {S.Inventory.Count("bone")}");

            // 7) 가죽옷·가죽 두건 + 고기 굽기
            TopUp(("hide", 8), ("fiber", 6));
            yield return GoToCamp(new Vec2(3f, -1f));
            Check(Craft("hide_armor") && Craft("hide_helmet"), "가죽옷·가죽 두건 제작");
            Check(S.Gear.Equip("hide_armor").Ok && S.Gear.Equip("hide_helmet").Ok, $"방어구 장착 → 방어 {S.Gear.Armor}");
            yield return GoToCamp(new Vec2(1.3f, -1.2f));
            Check(Craft("meat_cooked"), "모닥불에서 고기 굽기");
            app.Hud.ShowInventory(true);
            yield return Wait(0.4f);
            yield return Shot("09_inventory");
            app.Hud.ShowInventory(false);

            // 8) 숲의 랩터 (먼저 덤빔) — 이빨 얻기
            var raptor = S.Creatures.First(c => c.Def.Species == "Velociraptor" && !c.Dead);
            S.Hp = S.MaxHp;
            yield return Hunt(raptor, "10_hunt_raptor");
            Check(raptor.Dead, "벨로키랍토르 사냥");
            Check(S.Inventory.Count("raptor_fang") > 0, $"랩터 이빨 {S.Inventory.Count("raptor_fang")}개 (희귀 재료)");

            // 9) 뼈창으로 업그레이드
            TopUp(("bone", 4), ("raptor_fang", 2), ("fiber", 2));
            yield return GoToCamp(new Vec2(3f, -1f));
            Check(Craft("bone_spear"), "뼈창 제작 (랩터 이빨)");
            int before = S.Gear.AttackDamage;
            Check(S.Gear.Equip("bone_spear").Ok && S.Gear.AttackDamage > before, $"뼈창 장착 → 공격 {before} → {S.Gear.AttackDamage}");
            yield return Wait(0.6f);
            yield return Shot("11_upgraded", 9f, 38f);

            // 10) 저장 → 불러오기 점검
            var save = SaveData.From(S);
            var back = SaveData.FromJson(save.ToJson()).Restore(S.Data, IslandGenerator.Generate(S.Island.Field.Seed));
            Check(back.Buildings.Count == S.Buildings.Count && back.Inventory.Count("wood") == S.Inventory.Count("wood")
                  && back.Equipped[EquipSlot.Weapon] == "bone_spear", $"저장·불러오기 (건물 {back.Buildings.Count}, 나무 {back.Inventory.Count("wood")})");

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
            float end = Time.time + 25f;
            app.Input.Scripted.Hold(GameAction.Interact, true);
            while (!node.Depleted && Time.time < end)
            {
                if (node.Hp != lastHp) { count++; lastHp = node.Hp; }
                if (!shot && shotName != null && app.Player.GetComponent<CharacterView>().Busy && Time.time > end - 24f)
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

        IEnumerator Shot(string name, float distance = 21f, float pitch = 50f)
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
                const int w = 1600, h = 900;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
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
