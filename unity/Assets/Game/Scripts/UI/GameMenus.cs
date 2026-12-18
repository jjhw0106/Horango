using System.Collections.Generic;
using Horango.Fx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 게임 바깥 틀: 타이틀 화면·일시정지 메뉴·설정·조작 안내. HUD와 따로 떨어진 캔버스(HUD 위)에 그리고, 지역을 옮겨도(HUD는 새로 지음) 그대로 남는다.
    /// 화면 내용은 화면별 파일에 있다 — <see cref="TitleScreen"/> · <see cref="PauseMenu"/> · <see cref="SettingsPanel"/> · <see cref="HelpPanel"/>,
    /// 줄 쌓기·고르기는 <see cref="MenuScreen"/>.
    /// 메뉴가 하나라도 떠 있으면 게임을 멈추고(<see cref="GamePause"/>) 게임 입력을 막는다. 터치 모드에선 오른쪽 위 작은 ☰ 버튼으로 연다.
    /// 화면은 한 번에 한 장만 보이고(쌓았다가 [돌아가기]로 되돌아감), 터치 모드가 바뀌면 손가락 크기로 다시 만든다.
    /// </summary>
    public sealed class GameMenus : MonoBehaviour
    {
        public enum Kind { Title, Pause, Settings, Help, Confirm }

        /// <summary>타이틀 화면 카메라: 낮게 내려다보며 천천히 돈다 (도/초).</summary>
        public const float TitlePitch = 30f, TitleDistance = 24f, TitleSpin = 3.5f;
        const float TitleSettle = 0.4f;
        static readonly Color TitleVeil = new Color(0.03f, 0.02f, 0.02f, 0.5f), PauseVeil = new Color(0.03f, 0.02f, 0.02f, 0.62f);

        GameApp app;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform root, safe;
        Image veil;
        GameObject menuButton;

        readonly List<Kind> stack = new List<Kind>();
        readonly Dictionary<Kind, MenuScreen> built = new Dictionary<Kind, MenuScreen>();
        readonly Dictionary<Kind, int> lastIndex = new Dictionary<Kind, int>();
        bool builtTouch, builtTall, waitRelease;
        Rect lastSafe;
        Vector2Int lastScreen;
        Hud hudSeen;
        Canvas hudCanvas;
        CanvasScaler hudScaler;

        bool titleCam;
        float camPitch, camDistance, camYaw;
        float titleSettle;   // 타이틀을 띄운 뒤 게임을 멈추기까지 남은 시간

        internal GameApp App => app;
        internal RectTransform Safe => safe;
        public bool TouchMode => app.Hud != null && app.Hud.TouchMode;
        /// <summary>세로로 긴 화면인가 (세로로 든 휴대폰) — 타이틀 화면 배치가 달라진다.</summary>
        internal bool Tall => safe.rect.height > safe.rect.width;
        public bool AnyOpen => stack.Count > 0;
        public bool TitleOpen => stack.Contains(Kind.Title);
        public bool PauseOpen => stack.Contains(Kind.Pause);
        /// <summary>지금 맨 위에 보이는 화면 종류 (없으면 null).</summary>
        public Kind? TopKind => stack.Count > 0 ? stack[stack.Count - 1] : (Kind?)null;
        public MenuScreen Top => stack.Count > 0 ? Get(stack[stack.Count - 1]) : null;
        /// <summary>터치 모드의 ☰ 버튼 (자동 시연용).</summary>
        public GameObject MenuButton => menuButton;
        /// <summary>일시정지 메뉴의 [저장] 결과 한마디 (단추 글자에 보임).</summary>
        internal string SaveNote;

        public static GameMenus Create(GameApp app)
        {
            var go = new GameObject("Menus", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var m = go.AddComponent<GameMenus>();
            m.app = app;
            m.canvas = go.GetComponent<Canvas>();
            m.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m.canvas.sortingOrder = 20;   // HUD(10) 위
            m.scaler = go.GetComponent<CanvasScaler>();
            m.scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            m.scaler.referenceResolution = new Vector2(1600, 900);
            m.scaler.matchWidthOrHeight = 0.5f;
            m.root = (RectTransform)go.transform;
            m.veil = UiKit.Panel("Veil", m.root, PauseVeil, null);
            m.veil.rectTransform.Fill();
            m.veil.raycastTarget = true;   // 뒤의 HUD·터치 버튼이 눌리지 않게
            m.veil.gameObject.SetActive(false);
            m.safe = UiKit.Rect("Safe", m.root).Fill();
            m.BuildMenuButton();
            // 메뉴는 키를 직접 읽어 고른다 — uGUI가 따로 "눌린 단추에 Enter"를 보내 두 번 실행되지 않게
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
            m.builtTouch = m.TouchMode;
            m.SyncCanvas();
            Canvas.ForceUpdateCanvases();   // 화면 크기를 알아야 세로·가로 배치를 고른다
            m.builtTall = m.Tall;
            return m;
        }

        void BuildMenuButton()
        {
            var img = UiKit.Panel("MenuButton", safe, null, null);
            img.sprite = UiKit.Circle;
            img.type = Image.Type.Simple;
            img.color = new Color(0.16f, 0.12f, 0.08f, 0.62f);
            img.raycastTarget = true;
            // 오른쪽 위, 저장 표시·터치 모드 안내 글 바로 아래
            img.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-56, -126), new Vector2(80, 80));
            var b = img.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(OpenPause);
            // ☰ 는 글꼴에 없을 수 있어 막대 세 개로 그린다
            for (int i = -1; i <= 1; i++)
            {
                var bar = UiKit.Panel("Bar", img.transform, UiKit.TextColor, null);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, i * 12), new Vector2(34, 5));
            }
            menuButton = img.gameObject;
            menuButton.SetActive(false);
        }

        // ───────────────────────── 화면 쌓기

        MenuScreen Get(Kind k)
        {
            if (built.TryGetValue(k, out var s) && s.Go != null) return s;
            s = k switch
            {
                Kind.Title => TitleScreen.Build(this),
                Kind.Pause => PauseMenu.Build(this),
                Kind.Settings => SettingsPanel.Build(this),
                Kind.Help => HelpPanel.Build(this),
                _ => TitleScreen.BuildConfirm(this),
            };
            built[k] = s;
            if (lastIndex.TryGetValue(k, out int i)) s.Select(i);
            s.Go.SetActive(false);
            return s;
        }

        /// <summary>새 메뉴 화면 틀 (화면별 Build 가 씀).</summary>
        internal MenuScreen NewScreen(string name, float pcWidth, float touchWidth, bool panel = true)
            => new MenuScreen(name, safe, builtTouch ? touchWidth : pcWidth, builtTouch, panel);

        public void Push(Kind k)
        {
            if (stack.Contains(k)) return;
            Remember();
            stack.Add(k);
            lastIndex.Remove(k);
            if (built.TryGetValue(k, out var old) && old.Go != null) Destroy(old.Go);   // 열 때마다 새로 (값·저장 여부가 바뀌었을 수 있음)
            built.Remove(k);
            ShowTop();
        }

        /// <summary>맨 위 화면을 닫고 그 아래 화면으로.</summary>
        public void Pop()
        {
            if (stack.Count == 0) return;
            stack.RemoveAt(stack.Count - 1);
            Sfx.Play("close");
            ShowTop();
        }

        void Remember()
        {
            foreach (var kv in built)
                if (kv.Value.Go != null) lastIndex[kv.Key] = kv.Value.Index;
        }

        void ShowTop()
        {
            var top = Top;   // 필요하면 여기서 만든다
            foreach (var kv in built)
                if (kv.Value.Go != null) kv.Value.Go.SetActive(kv.Value == top);
            veil.gameObject.SetActive(top != null);
            veil.color = TitleOpen ? TitleVeil : PauseVeil;
            if (top != null)
            {
                top.Refresh();
                top.Fit(safe.rect.size);
            }
        }

        void Rebuild()
        {
            Remember();
            foreach (var kv in built)
                if (kv.Value.Go != null) Destroy(kv.Value.Go);
            built.Clear();
            builtTouch = TouchMode;
            builtTall = Tall;
            ShowTop();
        }

        // ───────────────────────── 일시정지

        /// <summary>일시정지 메뉴 열기 (Esc · 패드 Start · 터치 ☰). 게임이 멈춘다.</summary>
        public void OpenPause()
        {
            if (AnyOpen || app.State == null || app.Traveling) return;
            SaveNote = null;
            Sfx.Play("open");
            GamePause.Set(true);
            Push(Kind.Pause);
        }

        /// <summary>메뉴를 모두 닫고 게임으로 (계속하기). 닫은 키를 뗄 때까지는 게임 입력을 막아 둔다.</summary>
        public void Resume()
        {
            if (!AnyOpen) return;
            Remember();
            stack.Clear();
            ShowTop();
            if (titleCam) RestoreCamera();
            SetHudVisible(true);
            GamePause.Set(false);
            waitRelease = true;
            Sfx.Play("close");
        }

        internal void SaveNow()
        {
            if (!app.UseSave) { SaveNote = "저장을 쓰지 않는 실행이에요"; return; }
            app.Save();
            SaveNote = "저장했어요 ✔";
        }

        internal void ToTitle() => app.ReturnToTitle();
        internal void Quit() => app.Quit();

        // ───────────────────────── 타이틀

        /// <summary>
        /// 타이틀 화면 띄우기: 게임을 멈추고 HUD를 숨긴 채, 마을을 낮은 각도로 천천히 돌려 보여 준다.
        /// 멈춤은 잠깐(<see cref="TitleSettle"/>초) 뒤에 건다 — 켜자마자 멈추면 막 세운 건물·화톳불이 톡 튀어나오는 연출(PopIn) 도중의 작은 크기로 굳는다.
        /// 그 사이에도 게임 입력·게임 시계는 막혀 있다.
        /// </summary>
        public void ShowTitle()
        {
            if (AnyOpen) return;
            titleSettle = TitleSettle;
            SetHudVisible(false);
            var rig = app.Rig;
            if (rig != null && !titleCam)
            {
                titleCam = true;
                camPitch = rig.Pitch; camDistance = rig.Distance; camYaw = rig.Yaw;
                rig.Pitch = TitlePitch;
                rig.Distance = TitleDistance;
                rig.Snap();
            }
            Push(Kind.Title);
        }

        void RestoreCamera()
        {
            titleCam = false;
            var rig = app.Rig;
            if (rig == null) return;
            rig.Pitch = camPitch; rig.Distance = camDistance; rig.Yaw = camYaw;
            rig.Snap();
        }

        void SetHudVisible(bool on)
        {
            if (app.Hud == null) return;
            var c = app.Hud.GetComponent<Canvas>();
            if (c != null && c.enabled != on) c.enabled = on;
        }

        // ───────────────────────── 매 프레임

        /// <summary>
        /// GameApp 이 매 프레임 맨 먼저 부른다. 메뉴 조작을 처리하고, 이번 프레임에 게임 쪽 입력·시계를 막아야 하면 true.
        /// </summary>
        public bool Tick()
        {
            if (app.Hud == null) return AnyOpen;
            SyncCanvas();
            FitSafeArea();
            if (TouchMode != builtTouch || Tall != builtTall) Rebuild();   // 터치 모드·화면 방향이 바뀌면 다시 만든다
            bool blocked = AnyOpen || waitRelease;
            if (AnyOpen)
            {
                HandleKeys();
                var top = Top;
                if (top != null) top.Fit(safe.rect.size);
                if (titleCam && app.Rig != null) app.Rig.Yaw += TitleSpin * Time.unscaledDeltaTime;
                if (TitleOpen && !GamePause.Paused)
                {
                    titleSettle -= Time.deltaTime;
                    if (titleSettle <= 0) GamePause.Set(true);
                }
            }
            else if (waitRelease && !MenuNav.AnyHeld) waitRelease = false;
            bool showButton = TouchMode && !AnyOpen && !app.Hud.AnyPanelOpen && !(app.Player != null && app.Player.Building);
            if (menuButton.activeSelf != showButton) menuButton.SetActive(showButton);
            return blocked;
        }

        void HandleKeys()
        {
            var top = Top;
            if (top == null) return;
            int v = MenuNav.Vertical;
            if (v != 0) { top.Move(v); Sfx.Play("click", 0.6f); }
            int h = MenuNav.Horizontal;
            if (h != 0) top.Adjust(h);
            if (MenuNav.Submit) top.Submit();
            else if (MenuNav.Back) GoBack();
            else if (MenuNav.Menu && PauseOpen) Resume();
        }

        /// <summary>뒤로 (Esc·패드 동쪽): 설정 → 메뉴 → 게임. 타이틀 첫 화면에선 아무 일도 없다.</summary>
        public void GoBack() => Top?.Back?.Invoke();

        /// <summary>HUD 캔버스와 같은 배율(터치 모드면 더 크게)·같은 카메라(사진 찍을 때)로 맞춘다.</summary>
        void SyncCanvas()
        {
            var hud = app.Hud;
            if (hud == null) return;
            if (hud != hudSeen)
            {
                hudSeen = hud;
                hudCanvas = hud.GetComponent<Canvas>();
                hudScaler = hud.GetComponent<CanvasScaler>();
            }
            if (hudScaler != null && scaler.referenceResolution != hudScaler.referenceResolution)
                scaler.referenceResolution = hudScaler.referenceResolution;
            if (hudCanvas == null) return;
            if (canvas.renderMode != hudCanvas.renderMode) canvas.renderMode = hudCanvas.renderMode;
            if (hudCanvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera != hudCanvas.worldCamera)
            {
                canvas.worldCamera = hudCanvas.worldCamera;
                canvas.planeDistance = hudCanvas.planeDistance;
            }
        }

        void FitSafeArea()
        {
            var sa = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (sa == lastSafe && size == lastScreen) return;
            lastSafe = sa;
            lastScreen = size;
            if (size.x <= 0 || size.y <= 0) return;
            safe.anchorMin = new Vector2(sa.xMin / size.x, sa.yMin / size.y);
            safe.anchorMax = new Vector2(sa.xMax / size.x, sa.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            // 장면을 다시 불러올 때(타이틀로·새 게임) 멈춤이 남지 않게
            GamePause.Set(false);
        }
    }
}
