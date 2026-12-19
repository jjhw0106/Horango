using System.Collections;
using Horango.Core;
using Horango.Fx;
using Horango.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Horango
{
    /// <summary>
    /// 자동 시연의 메뉴 구간 (DemoDirector 가 첫 장면 바로 뒤에 부른다): 일시정지 열기 → 설정 → 음량·품질·흔들림·터치 모드 바꾸기 →
    /// 닫으면 게임이 다시 흐름 → 터치 ☰ 버튼 → 타이틀 화면. 키는 가상 키보드로 실제 입력 경로를 탄다.
    /// 멈춘 동안은 게임 시간이 안 흐르므로 기다릴 때 실제 시간(프레임)으로 센다. 바꾼 설정·PlayerPrefs 는 끝에 원래대로 돌려놓는다.
    /// 사진: 01b_pause · 01c_settings · 01d_help (PC) · 01e_settings_touch(세로) · 01f_pause_touch · 01g_help_touch(가로) · 01h_title · 01j_confirm · 01i_title_touch(세로)
    /// </summary>
    public static class DemoMenuSteps
    {
        public delegate IEnumerator ShotFn(string name, float distance, float pitch, int w, int h);

        const string TouchPref = "touch_mode";   // Hud 가 터치 모드를 기억하는 키 (설정 줄이 F2 처럼 저장하므로 끝에 되돌린다)

        public static IEnumerator Run(GameApp app, System.Action<bool, string> check, ShotFn shot)
        {
            var menus = app.Menus;
            if (menus == null) { check(false, "메뉴가 없음 (GameApp.Menus)"); yield break; }
            var s = app.State;
            float scale0 = Time.timeScale;

            // 바꿀 PlayerPrefs 값을 기억해 두었다가 끝에 되돌림
            var keep = new PrefKeep(GameSettings.KeyMaster, GameSettings.KeySfx, GameSettings.KeyQuality, GameSettings.KeyShake, TouchPref);
            float master0 = GameOptions.Current.Master, sfx0 = GameOptions.Current.Sfx;

            // 배치 모드엔 게임 화면 포커스가 없어 키보드 입력이 버려진다 → 이 구간 동안만 포커스를 무시
            var settings = InputSystem.settings;
            var oldBg = settings.backgroundBehavior;
            var oldEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var kb = InputSystem.AddDevice<Keyboard>("DemoMenuKeyboard");
            kb.MakeCurrent();

            // 1) Esc → 일시정지: 시간 배율 0, 게임 시계 멈춤
            yield return Tap(kb, Key.Escape);
            double clock0 = s.Time;
            app.Input.Scripted.Hold(Horango.Input.GameAction.Attack, true);   // 멈춘 동안 누른 것은 게임에 안 들어감
            yield return Frames(20);
            bool leaked = app.Input.Held(Horango.Input.GameAction.Attack) || !app.Input.Blocked;
            app.Input.Scripted.Hold(Horango.Input.GameAction.Attack, false);
            check(menus.PauseOpen && GamePause.Paused && Time.timeScale == 0f && s.Time == clock0 && !leaked,
                  $"Esc → 일시정지 메뉴: 게임 멈춤 (시간 배율 {Time.timeScale}, 게임 시계 {s.Time - clock0:0.###}초 흐름, 게임 입력 막힘 {!leaked})");
            yield return shot("01b_pause", 21f, 50f, 1600, 900);

            // 2) ↓ Enter → 설정
            yield return Tap(kb, Key.DownArrow);
            yield return Tap(kb, Key.Enter);
            check(menus.TopKind == GameMenus.Kind.Settings, "키보드 ↓ · Enter → 설정 화면");

            // 3) 전체 음량 ← 세 번, 효과음 ← 두 번 → 실제 음량과 PlayerPrefs
            for (int i = 0; i < 3; i++) yield return Tap(kb, Key.LeftArrow);
            float wantMaster = Mathf.Max(0, master0 - 0.3f);
            check(Mathf.Abs(AudioListener.volume - wantMaster) < 0.01f && Mathf.Abs(PlayerPrefs.GetFloat(GameSettings.KeyMaster, -1) - wantMaster) < 0.01f,
                  $"설정 전체 음량 ← 3번: {GameSettings.Percent(master0)}% → {GameSettings.Percent(AudioListener.volume)}% (실제 음량·PlayerPrefs {PlayerPrefs.GetFloat(GameSettings.KeyMaster, -1):0.0#})");
            yield return Tap(kb, Key.DownArrow);
            for (int i = 0; i < 2; i++) yield return Tap(kb, Key.LeftArrow);
            float wantSfx = Mathf.Max(0, sfx0 - 0.2f);
            check(Mathf.Abs(Sfx.Volume - wantSfx) < 0.01f && Mathf.Abs(PlayerPrefs.GetFloat(GameSettings.KeySfx, -1) - wantSfx) < 0.01f,
                  $"설정 효과음 음량 ← 2번: {GameSettings.Percent(sfx0)}% → {GameSettings.Percent(Sfx.Volume)}% (Sfx.Volume·PlayerPrefs)");
            yield return shot("01c_settings", 21f, 50f, 1600, 900);

            // 4) 화면 품질 낮음 = 해 그림자 끔, 다시 높음
            var sun = app.World.Sun;
            yield return Tap(kb, Key.DownArrow);
            yield return Tap(kb, Key.Enter);
            bool low = sun.shadows == LightShadows.None && PlayerPrefs.GetInt(GameSettings.KeyQuality, -1) == GameSettings.QualityLow;
            yield return Tap(kb, Key.RightArrow);
            check(low && sun.shadows == LightShadows.Soft, $"설정 화면 품질: 낮음 = 그림자 끔({low}) → 높음 = 그림자 켬({sun.shadows})");

            // 5) 화면 흔들림 끔 = 흔들지 않음, 다시 켬
            var screen = menus.Top;
            screen.Select("shake");
            yield return Tap(kb, Key.Enter);
            CameraShake.Amount = 0;
            CameraShake.Kick(1f);
            bool still = CameraShake.Amount == 0f;
            yield return Tap(kb, Key.Enter);
            CameraShake.Kick(1f);
            bool shakes = CameraShake.Amount > 0f;
            CameraShake.Amount = 0;
            check(still && shakes, $"설정 화면 흔들림: 끔 = 안 흔들림({still}) → 켬 = 흔들림({shakes})");

            // 6) 터치 모드 줄 = F2 와 같음 → 메뉴가 손가락 크기로 다시 만들어짐 (세로 휴대폰 화면)
            screen.Select("touch");
            yield return Tap(kb, Key.Enter);
            yield return Frames(3);
            check(app.Hud.TouchMode && menus.TopKind == GameMenus.Kind.Settings && menus.Top.Touch,
                  "설정 터치 모드 켬 → 터치 모드, 메뉴를 터치 크기로 다시 만듦");
            yield return shot("01e_settings_touch", 21f, 50f, 720, 1600);
            float rowTall = menus.Top.RowUnits;
            check(rowTall >= 76, $"터치 설정 줄 높이 {rowTall:0} (PC 48 · 세로 휴대폰 400dpi면 약 {rowTall * 1.578f / 157.5f:0.00}cm)");

            // 7) Esc → 일시정지 메뉴로 (가로 휴대폰 화면), 조작 안내
            yield return Tap(kb, Key.Escape);
            check(menus.TopKind == GameMenus.Kind.Pause && menus.PauseOpen, "설정에서 Esc → 일시정지 메뉴로 돌아옴");
            yield return shot("01f_pause_touch", 21f, 50f, 1600, 720);
            check(menus.Top.RowUnits >= 76, $"터치 일시정지 단추 높이 {menus.Top.RowUnits:0} (가로 휴대폰 20:9)");
            menus.Top.Select("help");
            yield return Tap(kb, Key.Enter);
            check(menus.TopKind == GameMenus.Kind.Help, "일시정지 → 조작 안내");
            yield return shot("01g_help_touch", 21f, 50f, 1600, 720);
            // [돌아가기]를 화면 이벤트로 누름
            Click(menus.Top.Find("back").Button.gameObject);
            yield return Frames(2);
            // 터치 모드 끄고(설정 줄로) PC 조작 안내
            menus.Top.Select("settings");
            yield return Tap(kb, Key.Enter);
            menus.Top.Select("touch");
            yield return Tap(kb, Key.Enter);
            yield return Frames(3);
            check(!app.Hud.TouchMode && !menus.Top.Touch, "설정 터치 모드 끔 → PC 크기로");
            yield return Tap(kb, Key.Escape);
            menus.Top.Select("help");
            yield return Tap(kb, Key.Enter);
            yield return shot("01d_help", 21f, 50f, 1600, 900);
            yield return Tap(kb, Key.Escape);

            // 8) 값 되돌리고 Esc → 닫힘: 시간 배율이 돌아오고 게임 시계가 다시 흐름
            GameOptions.SetMaster(master0);
            GameOptions.SetSfx(sfx0);
            yield return Tap(kb, Key.Escape);
            yield return Frames(4);
            double clock1 = s.Time;
            yield return GameSeconds(0.4f);
            check(!menus.AnyOpen && !GamePause.Paused && Mathf.Approximately(Time.timeScale, scale0) && s.Time > clock1 && !app.Input.Blocked,
                  $"Esc → 메뉴 닫힘: 시간 배율 {Time.timeScale:0.0#} 로 돌아오고 게임 시계가 다시 흐름 (+{s.Time - clock1:0.00}초)");

            // 9) 터치 모드의 ☰ 버튼 → 일시정지 → [계속하기]
            app.Hud.SetTouchMode(true, false);
            yield return Frames(3);
            bool buttonShown = menus.MenuButton.activeInHierarchy;
            Click(menus.MenuButton);
            yield return Frames(3);
            bool opened = menus.PauseOpen && GamePause.Paused && !menus.MenuButton.activeInHierarchy;
            if (opened) Click(menus.Top.Find("resume").Button.gameObject);
            yield return Frames(4);
            check(buttonShown && opened && !menus.AnyOpen && !GamePause.Paused, $"터치 ☰ 버튼({buttonShown}) → 일시정지({opened}) → [계속하기] → 게임으로");
            app.Hud.SetTouchMode(false, false);
            yield return Frames(3);

            // 10) 타이틀 화면 (시연은 건너뛰고 시작하므로 여기서 띄워 봄): HUD 숨김, 저장 없으면 [이어하기] 없음, [새 게임] → 게임으로
            float pitch0 = app.Rig.Pitch, yaw0 = app.Rig.Yaw;
            menus.ShowTitle();
            yield return Frames(30);
            for (float giveUp = Time.realtimeSinceStartup + 3f; !GamePause.Paused && Time.realtimeSinceStartup < giveUp;) yield return null;   // 멈춤은 0.4초 뒤에 걸린다
            var hudCanvas = app.Hud.GetComponent<Canvas>();
            bool spins = !Mathf.Approximately(app.Rig.Yaw, yaw0);
            check(menus.TitleOpen && GamePause.Paused && !hudCanvas.enabled && menus.Top.Find("continue") == null && menus.Top.Find("new") != null && spins,
                  $"타이틀 화면: 게임 멈춤 · HUD 숨김 · 저장 없어 [이어하기] 없음 · 카메라가 천천히 돎({spins})");
            yield return shot("01h_title", GameMenus.TitleDistance, GameMenus.TitlePitch, 1600, 900);
            // 저장이 있을 때 [새 게임]이 띄우는 확인 창 (시연엔 저장이 없어 직접 띄움) — 기본은 [취소], Esc 로 타이틀로 돌아감
            menus.Push(GameMenus.Kind.Confirm);
            menus.Top.Select("no");
            yield return Frames(3);
            bool asks = menus.TopKind == GameMenus.Kind.Confirm && menus.Top.Selected != null && menus.Top.Selected.Id == "no" && menus.Top.Find("yes") != null;
            yield return shot("01j_confirm", GameMenus.TitleDistance, GameMenus.TitlePitch, 1600, 900);
            yield return Tap(kb, Key.Escape);
            check(asks && menus.TopKind == GameMenus.Kind.Title, "새 게임 확인 창(\"지금 저장을 지울까요?\"): 기본 [취소] · Esc → 타이틀로");
            app.Hud.SetTouchMode(true, false);
            yield return Frames(3);
            yield return shot("01i_title_touch", GameMenus.TitleDistance, GameMenus.TitlePitch, 720, 1600);
            app.Hud.SetTouchMode(false, false);
            yield return Frames(3);
            menus.Top.Select("new");
            yield return Tap(kb, Key.Enter);
            yield return Frames(4);
            check(!menus.AnyOpen && !GamePause.Paused && hudCanvas.enabled && Mathf.Approximately(app.Rig.Pitch, pitch0) && Mathf.Approximately(app.Rig.Yaw, yaw0)
                  && Mathf.Approximately(Time.timeScale, scale0),
                  "타이틀 [새 게임](저장 없음) → 바로 게임으로: HUD·카메라·시간 배율 원래대로");

            keep.Restore();
            InputSystem.RemoveDevice(kb);
            settings.backgroundBehavior = oldBg;
            settings.editorInputBehaviorInPlayMode = oldEditor;
            yield return Frames(2);
        }

        /// <summary>가상 키보드로 키 하나를 눌렀다 뗀다 (멈춘 동안에도 프레임은 돈다).</summary>
        static IEnumerator Tap(Keyboard kb, Key key)
        {
            kb.MakeCurrent();   // 진짜 키보드 입력이 끼어들어도 가상 키가 읽히게
            InputSystem.QueueStateEvent(kb, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
            yield return null;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>게임 시간으로 기다림 — 게임이 멈춰 있어도 실제 3초 뒤엔 끝남.</summary>
        static IEnumerator GameSeconds(float seconds)
        {
            float until = Time.time + seconds, giveUp = Time.realtimeSinceStartup + 3f;
            while (Time.time < until && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void Click(GameObject go)
        {
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>PlayerPrefs 몇 칸의 지금 값(없음 포함)을 기억했다가 되돌린다.</summary>
        sealed class PrefKeep
        {
            readonly string[] keys;
            readonly bool[] had;
            readonly float[] floats;
            readonly int[] ints;

            public PrefKeep(params string[] keys)
            {
                this.keys = keys;
                had = new bool[keys.Length];
                floats = new float[keys.Length];
                ints = new int[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    had[i] = PlayerPrefs.HasKey(keys[i]);
                    floats[i] = PlayerPrefs.GetFloat(keys[i], float.NaN);
                    ints[i] = PlayerPrefs.GetInt(keys[i], int.MinValue);
                }
            }

            public void Restore()
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (!had[i]) PlayerPrefs.DeleteKey(keys[i]);
                    else if (!float.IsNaN(floats[i])) PlayerPrefs.SetFloat(keys[i], floats[i]);
                    else PlayerPrefs.SetInt(keys[i], ints[i]);
                }
                PlayerPrefs.Save();
            }
        }
    }
}
