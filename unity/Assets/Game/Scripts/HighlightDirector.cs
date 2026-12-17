using System.Collections;
using System.IO;
using System.Linq;
using Horango.Core;
using Horango.Input;
using Horango.World;
using UnityEngine;

namespace Horango
{
    /// <summary>
    /// 하이라이트 영상 찍기: <c>Horango.exe -batchmode -highlight &lt;폴더&gt;</c>.
    /// 3단계 장비(흑요석 창·비늘 투구·비늘 갑옷)를 갖추고 황무지 근처 트인 땅에서 티라노와,
    /// 물려는 순간 옆으로 구르고(회피) → 달려 들어가 치고 → 다시 구르기를 되풀이하다 마지막 한 방으로 쓰러뜨린다.
    /// 조작은 자동 시연과 같은 "대신 누르는 입력"이라 게임 규칙은 그대로다(영상용으로 바꾸는 건 치명타 확률 하나 — 아래 CritForVideo).
    /// 게임 시간을 프레임마다 1/30초로 고정(Time.captureDeltaTime)해 매 프레임 JPG로 저장 → ffmpeg 로 mp4.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class HighlightDirector : MonoBehaviour
    {
        public string OutDir;
        public int Width = 1920, Height = 1080, Fps = 30;
        public float Seconds = 10.5f;
        /// <summary>영상에서 치명타가 보이게 확률만 올림 (게임 기본 0.1).</summary>
        public float CritForVideo = 0.3f;

        GameApp app;
        GameState S => app.State;
        RenderTexture rt;
        Texture2D tex;
        bool recording;
        int frame;

        public static string ArgDir()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-highlight");
            if (i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("-")) return args[i + 1];
            return Path.Combine(Application.persistentDataPath, "highlight");
        }

        IEnumerator Start()
        {
            app = GetComponent<GameApp>();
            while (app == null || app.State == null || app.Player == null || app.Rig == null) { yield return null; app = GetComponent<GameApp>(); }
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir, "f_*.jpg")) File.Delete(f);

            // 장비
            foreach (var id in new[] { "obsidian_spear", "lava_helmet", "lava_armor" })
            {
                S.Inventory.Add(id, 1);
                S.Gear.Equip(id);
            }
            S.Data.Player.CritChance = CritForVideo;

            // 화면을 파일로 찍을 준비 (UI도 영상에 찍히게)
            var cam = app.Rig.Camera;
            rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            app.Hud.UseCamera(cam);
            tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            // -showcase: 싸움 앞에 모델 점검용 장면(무기 바꿔 휘두르기·걷기·달리기·구르기)을 가까이서 먼저 찍는다
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-showcase") >= 0)
            {
                yield return new WaitForSeconds(3.5f);   // 시작 알림이 사라질 때까지
                yield return Showcase();
            }

            // 티라노 둥지 근처에서 가장 트인 땅(반지름 7m 안에 나무·바위 없음)을 찾아 티라노를 북쪽, 나를 남쪽에
            var trex = S.Creatures.First(c => c.Def.Species == "Trex" && !c.Dead);
            var view = app.World.Creatures.First(c => c.State == trex);
            var arena = OpenSpot(trex.Pos, 7, 30);
            trex.Pos = arena + new Vec2(0, 3.5f);
            S.PlayerPos = arena + new Vec2(0, -4.5f);
            center = arena;
            var look = trex.Pos - S.PlayerPos;
            app.Player.Yaw = Mathf.Atan2(look.X, look.Z) * Mathf.Rad2Deg;
            app.Player.Apply();
            S.Hp = S.MaxHp;
            S.Stamina.Refill();

            // 화면: 가까이·낮게, 안내 글 숨김, UI도 영상에 찍히게
            var rig = app.Rig;
            rig.Distance = 16f;
            rig.Pitch = 36f;
            yaw0 = ClearYaw(arena);         // 옆에서 — 카메라와 싸움터 사이에 나무·바위가 가장 적은 쪽
            rig.Yaw = yaw0;
            focus = Mid(trex);
            rig.LookAt(focus);
            app.Hud.SetCinematic(true);

            // 시작 알림이 사라지고 티라노가 알아챌 때까지
            yield return new WaitForSeconds(3.5f);
            S.Hp = S.MaxHp;
            S.Stamina.Refill();

            Time.captureDeltaTime = 1f / Fps;
            recording = true;
            float t0 = Time.time;
            yield return Fight(trex, view, t0);
            recording = false;
            Time.captureDeltaTime = 0;
            File.WriteAllText(Path.Combine(OutDir, "highlight_report.txt"),
                $"frames {frame} ({frame / (float)Fps:0.0}s @ {Fps}fps)\ntrex dead {trex.Dead}, hp left {trex.Hp}\nplayer hp {S.Hp:0}, stamina {S.Stamina.Value:0}\n" +
                $"hits {Horango.Player.PlayerCombat.Hits}, crits {Horango.Player.PlayerCombat.Crits}, dodges {dodges}\n");
            Debug.Log($"[highlight] 끝: 프레임 {frame}, 티라노 {(trex.Dead ? "쓰러짐" : "살아 있음")}, 회피 {dodges}");
            if (!Application.isEditor) Application.Quit(0);
        }

        /// <summary>
        /// 모델 점검 장면(약 15초): 가까이 앞에서 맨몸 → 방어구 → 무기 5종을 차례로 끼고 휘두르기 → 걷기·달리기 → 구르기 두 번.
        /// 새 캐릭터 모델로 바꿨을 때 관절·무기 붙는 자리를 한눈에 보려고.
        /// </summary>
        IEnumerator Showcase()
        {
            var input = app.Input.Scripted;
            var rig = app.Rig;
            var me = app.Player;
            foreach (var slot in new[] { EquipSlot.Weapon, EquipSlot.Offhand, EquipSlot.Head, EquipSlot.Body }) S.Gear.Unequip(slot);
            foreach (var id in new[] { "stone_spear", "stone_hammer", "stone_sword", "lava_hammer" }) S.Inventory.Add(id, 1);
            S.PlayerPos = OpenSpot(S.PlayerPos, 8, 40);   // 걷기·구르기가 덤불에 가리지 않게 트인 땅에서
            me.Apply();
            S.Hp = S.MaxHp; S.Stamina.Refill();
            rig.Target = me.transform;
            rig.Distance = 7f; rig.Pitch = 16f;
            float camYaw = rig.Yaw;
            me.Yaw = camYaw + 180f; me.Apply();      // 카메라를 마주 봄
            rig.Snap();
            app.Hud.SetCinematic(true);
            Time.captureDeltaTime = 1f / Fps;
            recording = true;

            IEnumerator Wait(float sec) { float end = Time.time + sec; while (Time.time < end) { if (S.Hp < 50) S.Hp = S.MaxHp; yield return null; } }

            yield return Wait(1.2f);                                   // 맨몸
            S.Gear.Equip("lava_helmet"); S.Gear.Equip("lava_armor"); // 방어구 (지금 모델은 겉모습 없음)
            yield return Wait(0.8f);
            rig.Yaw = camYaw + 40f;                                    // 비스듬히 — 휘두르는 팔이 잘 보이게
            foreach (var id in new[] { "stone_spear", "stone_hammer", "stone_sword", "lava_hammer", "obsidian_spear" })
            {
                S.Gear.Equip(id);
                input.Hold(GameAction.Attack, true);
                yield return Wait(1.15f);
                input.Hold(GameAction.Attack, false);
                yield return Wait(0.15f);
            }
            // 옆으로 걷기 → 달리기 → 구르기 두 번 (카메라는 따라감)
            var right = Quaternion.Euler(0, rig.Yaw, 0) * Vector3.right;
            var side = new Vector2(right.x, right.z);
            input.MoveOverride = side;
            yield return Wait(1.6f);
            input.Hold(GameAction.Run, true);
            yield return Wait(1.6f);
            input.Hold(GameAction.Run, false);
            for (int k = 0; k < 2; k++)
            {
                input.MoveOverride = k == 0 ? -side : side;
                input.Hold(GameAction.Roll, true);
                yield return null;
                input.Hold(GameAction.Roll, false);
                yield return Wait(0.8f);
            }
            input.MoveOverride = null;
            yield return Wait(0.6f);
            recording = false;
            Time.captureDeltaTime = 0;
            // 싸움 장면용 장비로 되돌림
            S.Gear.Equip("lava_helmet"); S.Gear.Equip("lava_armor");
        }

        int dodges;
        Vec2 center;
        Vector3 focus;
        float yaw0;

        /// <summary>옆에서 보는 방향들 중, 싸움터에서 카메라 쪽으로 2~12m 띠(폭 5m)에 막힌 칸이 가장 적은 방향.</summary>
        float ClearYaw(Vec2 at)
        {
            float best = 80f;
            int bestSolid = int.MaxValue;
            foreach (float yaw in new[] { 80f, 260f, 100f, 280f, 60f, 240f, 120f, 300f })
            {
                // 카메라는 rot*back 쪽에 있음 → 바닥에서 카메라 쪽 방향
                var back = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                var side = new Vector3(-back.z, 0, back.x);
                int solid = 0;
                for (float d = 2f; d <= 12f; d += 0.5f)
                    for (float w = -2.5f; w <= 2.5f; w += 0.5f)
                    {
                        var p = new Vector3(at.X, 0, at.Z) + back * d + side * w;
                        if (S.Map.IsSolid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z))) solid++;
                    }
                if (solid < bestSolid) { bestSolid = solid; best = yaw; }
            }
            return best;
        }

        Vector3 Mid(CreatureState trex)
        {
            var p = app.Player.transform.position;
            var t = new Vector3(trex.Pos.X, p.y, trex.Pos.Z);
            return Vector3.Lerp(p, t, 0.42f);
        }

        /// <summary>from 둘레 range m 안에서 반지름 r 칸에 막힌 칸이 가장 적은 곳 (같으면 가까운 곳).</summary>
        Vec2 OpenSpot(Vec2 from, int r, int range)
        {
            Vec2 best = from;
            float bestScore = float.MaxValue;
            for (int dz = -range; dz <= range; dz += 2)
                for (int dx = -range; dx <= range; dx += 2)
                {
                    int cx = (int)from.X + dx, cz = (int)from.Z + dz;
                    int solid = 0;
                    for (int z = -r; z <= r; z++)
                        for (int x = -r; x <= r; x++)
                            if (x * x + z * z <= r * r && S.Map.IsSolid(cx + x, cz + z)) solid++;
                    float score = solid * 100 + Mathf.Sqrt(dx * dx + dz * dz);
                    if (score < bestScore) { bestScore = score; best = new Vec2(cx + 0.5f, cz + 0.5f); }
                }
            return best;
        }

        /// <summary>
        /// 치고 빠지기: 티라노가 물기 직전(0.28초 안)이면 옆뒤로 구름(좌우 번갈아), 구른 직후 잠깐 숨 고르기,
        /// 손이 안 닿으면 달려 들어가고, 닿으면 휘두른다. 8.3초가 지나면 다음 한 방에 쓰러지게 체력을 낮춤.
        /// </summary>
        IEnumerator Fight(CreatureState trex, CreatureView view, float t0)
        {
            var input = app.Input.Scripted;
            S.PlayerDodged += () => dodges++;
            Horango.Player.PlayerCombat.Hits = Horango.Player.PlayerCombat.Crits = 0;
            float retreatUntil = -1, killAt = -1, endAt = t0 + Seconds;
            int side = 1;
            bool finisherSet = false;
            while (Time.time < endAt)
            {
                float now = Time.time;
                if (trex.Dead)
                {
                    focus = Vector3.Lerp(focus, Mid(trex), 1f - Mathf.Exp(-4f * Time.deltaTime));
                    app.Rig.LookAt(focus);
                    if (killAt < 0) { killAt = now; endAt = Mathf.Min(endAt + 0.5f, now + 1.6f); }
                    input.Hold(GameAction.Attack, false);
                    input.Hold(GameAction.Run, false);
                    input.MoveOverride = null;
                    yield return null;
                    continue;
                }
                if (!finisherSet && now - t0 > 8.3f) { finisherSet = true; trex.Hp = Mathf.Min(trex.Hp, 25); }
                if (S.Hp < 35) S.Hp = 60;   // 영상이 끊기지 않게 (실패한 회피가 겹칠 때만)

                var to = trex.Pos - S.PlayerPos;
                float dist = Mathf.Max(0.01f, to.Length);
                var dirTo = new Vector2(to.X / dist, to.Z / dist);
                float reach = S.Gear.AttackRange + view.Radius;          // 이만큼 안이면 휘두르면 닿음
                float bite = view.Brain.AttackHitAt;
                float toBite = bite > 0 ? bite - now : 99f;

                if (!app.Player.Rolling && toBite < 0.28f && dist < trex.Def.AttackRange + view.Radius + 1.2f && S.Stamina.CanRoll)
                {
                    // 옆뒤로 (몸 쪽 70°) 구르기 — 좌우 번갈아
                    float ang = side * 110f * Mathf.Deg2Rad;
                    var away = new Vector2(dirTo.x * Mathf.Cos(ang) - dirTo.y * Mathf.Sin(ang), dirTo.x * Mathf.Sin(ang) + dirTo.y * Mathf.Cos(ang));
                    side = -side;
                    input.Hold(GameAction.Attack, false);
                    input.Hold(GameAction.Run, false);
                    input.MoveOverride = away;
                    input.Hold(GameAction.Roll, true);
                    yield return null;
                    input.Hold(GameAction.Roll, false);
                    retreatUntil = Time.time + 0.6f;   // 구르기 0.5초 + 잠깐
                    continue;
                }
                if (app.Player.Rolling || now < retreatUntil)
                {
                    input.MoveOverride = null;
                    input.Hold(GameAction.Attack, false);
                }
                else if (dist > reach - 0.2f)
                {
                    input.Hold(GameAction.Attack, false);
                    input.MoveOverride = dirTo;
                    input.Hold(GameAction.Run, dist > reach + 1.2f);
                }
                else
                {
                    input.MoveOverride = null;
                    input.Hold(GameAction.Run, false);
                    input.Hold(GameAction.Attack, true);
                }
                // 카메라: 둘 사이를 부드럽게 따라가며 천천히 돈다
                focus = Vector3.Lerp(focus, Mid(trex), 1f - Mathf.Exp(-4f * Time.deltaTime));
                app.Rig.Yaw = yaw0 + Mathf.Lerp(-8f, 12f, Mathf.Clamp01((now - t0) / Seconds));
                app.Rig.LookAt(focus);
                yield return null;
            }
            input.Hold(GameAction.Attack, false);
            input.Hold(GameAction.Run, false);
            input.MoveOverride = null;
        }

        /// <summary>카메라·UI가 이번 프레임 자리를 잡은 뒤(실행 순서 맨 끝) 한 장 그려 저장.</summary>
        void LateUpdate()
        {
            if (!recording) return;
            var cam = app.Rig.Camera;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply(false);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(OutDir, $"f_{frame:0000}.jpg"), tex.EncodeToJPG(92));
            frame++;
        }

        void OnDestroy()
        {
            Time.captureDeltaTime = 0;
            if (rt != null) rt.Release();
        }
    }
}
