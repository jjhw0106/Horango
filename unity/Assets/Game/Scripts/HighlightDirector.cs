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
    /// 3단계 장비(용암 망치·비늘 투구·비늘 갑옷)를 갖추고 황무지 티라노 앞에서,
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
            foreach (var id in new[] { "lava_hammer", "scale_helmet", "scale_armor" })
            {
                S.Inventory.Add(id, 1);
                S.Gear.Equip(id);
            }
            S.Data.Player.CritChance = CritForVideo;

            // 티라노 앞 8m (빈 칸)
            var trex = S.Creatures.First(c => c.Def.Species == "Trex" && !c.Dead);
            var view = app.World.Creatures.First(c => c.State == trex);
            var spot = trex.Pos + new Vec2(0, -8f);
            var (fx, fz) = S.Map.NearestFree((int)spot.X, (int)spot.Z);
            S.PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
            var look = trex.Pos - S.PlayerPos;
            app.Player.Yaw = Mathf.Atan2(look.X, look.Z) * Mathf.Rad2Deg;
            app.Player.Apply();
            S.Hp = S.MaxHp;
            S.Stamina.Refill();

            // 화면: 가까이·낮게, 안내 글 숨김, UI도 영상에 찍히게
            var rig = app.Rig;
            rig.Distance = 15f;
            rig.Pitch = 40f;
            rig.Yaw = -12f;
            rig.Snap();
            app.Hud.SetCinematic(true);
            var cam = rig.Camera;
            rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            app.Hud.UseCamera(cam);
            tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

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

        int dodges;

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
                    retreatUntil = Time.time + 0.75f;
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
                // 카메라를 천천히 돌려 장면에 움직임을
                app.Rig.Yaw = Mathf.Lerp(-12f, 14f, Mathf.Clamp01((now - t0) / Seconds));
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
