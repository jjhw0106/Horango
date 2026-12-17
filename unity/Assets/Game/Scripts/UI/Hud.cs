using Horango.Core;
using Horango.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 화면 UI 조립과 창구. 씬 편집 없이 코드로 만든다.
    /// 여기에는 체력·능력치, 조작 안내, 저장 표시, 안내 문구, 쓰러짐 화면만 있고, 나머지는 창별 클래스에 있다 —
    /// 가방 <see cref="InventoryPanel"/> · 제작 <see cref="CraftPanel"/> · 상자 <see cref="ChestPanel"/> · 건축 막대 <see cref="BuildBar"/>
    /// · 알림 <see cref="Toasts"/> · 떠오르는 숫자 <see cref="FloatingTexts"/> · 공룡 체력 막대 <see cref="WorldBars"/>
    /// · 터치 조이스틱·버튼 <see cref="TouchControls"/>(터치 모드일 때만).
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        internal GameState State;
        internal RectTransform Root;
        Canvas canvas;
        CanvasScaler scaler;
        InputReader input;

        Image hpFill, staminaFill;
        Text hpText, statText, prompt, deathText, saveText, help;
        GameObject deathOverlay;

        Toasts toasts;
        FloatingTexts floats;
        WorldBars bars;
        BuildBar buildBar;
        InventoryPanel inventory;
        CraftPanel craft;
        ChestPanel chest;
        TouchControls touch;

        const string HelpKeys = "WASD 이동(두 번: 달리기)  ·  Shift 구르기  ·  E 캐기/열기  ·  Space 공격  ·  Tab 가방  ·  C 제작  ·  B 건축  ·  Q 상자에 모두 넣기  ·  F5 저장  ·  F3 툰  ·  F4 카메라";
        const string TouchPref = "touch_mode";
        /// <summary>터치 모드 캔버스 기준 크기 — PC(1600×900)보다 UI가 약 1.18배 커진다.</summary>
        static readonly Vector2 TouchReference = new Vector2(1360, 765), PcReference = new Vector2(1600, 900);

        /// <summary>터치 모드: 화면 조이스틱·버튼을 보이고 UI를 키운다 (F2로 켜고 끔, 터치 화면이면 처음부터 켜짐).</summary>
        public bool TouchMode { get; private set; }
        public TouchControls Touch => touch;

        public bool AnyPanelOpen => inventory.IsOpen || craft.IsOpen || chest.IsOpen;
        public Building OpenChest => chest.Target;

        /// <summary>공룡 체력 막대 위치·체력 비율·살았나 (GameApp이 정해 줌).</summary>
        public System.Func<object, (Vector3 pos, float hp01, bool alive)?> BarSource;

        public static Hud Create(GameState state, InputReader input)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var hud = go.AddComponent<Hud>();
            hud.State = state;
            hud.input = input;
            hud.canvas = go.GetComponent<Canvas>();
            hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.canvas.sortingOrder = 10;
            var scaler = hud.scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = PcReference;
            scaler.matchWidthOrHeight = 0.5f;
            hud.Root = (RectTransform)go.transform;
            hud.Build();
            hud.SetTouchMode(DefaultTouchMode(), false);
            state.Inventory.Changed += hud.RefreshAll;
            state.EquipmentChanged += hud.RefreshAll;
            state.Message += m => hud.Toast(m, UiKit.Gold);
            return hud;
        }

        /// <summary>에디터 사진용: 카메라 화면에 UI도 같이 찍히게.</summary>
        public void UseCamera(Camera cam)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }

        /// <summary>UI 만들기. 순서가 곧 겹치는 순서(뒤에 만든 것이 위)라서 바꾸지 말 것.</summary>
        void Build()
        {
            // 체력·능력치 (왼쪽 위)
            var top = UiKit.Panel("Status", Root, new Color(0, 0, 0, 0.45f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -16), new Vector2(340, 84));
            var hpBg = UiKit.Panel("HpBg", top, new Color(0.15f, 0.05f, 0.05f, 0.9f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(316, 24));
            hpFill = UiKit.Panel("HpFill", hpBg, new Color(0.85f, 0.28f, 0.22f), null);
            hpFill.rectTransform.Fill(2);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpText = UiKit.Label("HpText", hpBg, "", 15, TextAnchor.MiddleCenter, true);
            hpText.rectTransform.Fill();
            // 기력 (구르기·달리기) — 체력 막대 아래 가는 막대, 구르기에 모자라면 주황
            var stBg = UiKit.Panel("StaminaBg", top, new Color(0.08f, 0.1f, 0.04f, 0.9f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -40), new Vector2(316, 9));
            staminaFill = UiKit.Panel("StaminaFill", stBg, new Color(0.72f, 0.86f, 0.3f), null);
            staminaFill.rectTransform.Fill(1);
            staminaFill.type = Image.Type.Filled;
            staminaFill.fillMethod = Image.FillMethod.Horizontal;
            statText = UiKit.Label("Stats", top, "", 15);
            statText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -52), new Vector2(316, 24));

            // 조작 안내 (오른쪽 위)
            help = UiKit.Label("Help", Root, HelpKeys, 14, TextAnchor.UpperRight);
            help.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -14), new Vector2(1180, 24));
            help.color = new Color(1, 1, 1, 0.8f);
            saveText = UiKit.Label("Save", Root, "", 13, TextAnchor.UpperRight);
            saveText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -36), new Vector2(400, 20));
            saveText.color = UiKit.Dim;

            // 안내 문구 (아래 가운데)
            prompt = UiKit.Label("Prompt", Root, "", 20, TextAnchor.MiddleCenter, true);
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(900, 34));

            toasts = new Toasts(Root);
            floats = new FloatingTexts(this);
            bars = new WorldBars(this);
            buildBar = new BuildBar(Root);
            // 터치 버튼은 창보다 먼저(아래에) 만든다 — 창이 열리면 창이 위에서 터치를 받는다
            touch = new TouchControls(Root, input.Touch);
            inventory = new InventoryPanel(this);
            craft = new CraftPanel(this);
            chest = new ChestPanel(this);

            // 쓰러짐
            var dim = UiKit.Panel("Death", Root, new Color(0.08f, 0.02f, 0.02f, 0.6f), null);
            dim.rectTransform.Fill();
            deathOverlay = dim.gameObject;
            deathText = UiKit.Label("Text", dim.transform, "쓰러졌어요…\n모닥불 옆에서 다시 일어납니다", 34, TextAnchor.MiddleCenter, true);
            deathText.rectTransform.Fill();
            deathOverlay.SetActive(false);
            RefreshAll();
        }

        // ───────────────────────── 창 열고 닫기

        public void ToggleInventory() { bool on = !inventory.IsOpen; CloseChest(); inventory.SetOpen(on); RefreshAll(); }
        public void ToggleCraft() { bool on = !craft.IsOpen; CloseChest(); craft.Show(on); RefreshAll(); }
        public void ShowInventory(bool on) { inventory.SetOpen(on); RefreshAll(); }
        public void SetInventoryTab(ItemTab tab) => inventory.SetTab(tab);
        public void ShowCraft(bool on) { craft.Show(on); RefreshAll(); }

        public void OpenChestPanel(Building b)
        {
            inventory.SetOpen(false);
            craft.SetOpen(false);
            chest.Open(b);
            RefreshAll();
        }

        public void CloseChest() => chest.Close();

        /// <summary>열린 상자에 가방 물건을 모두 넣는다 (Q · 상자 창 버튼). 상자 창이 닫혀 있으면 아무것도 안 함.</summary>
        public void DepositAllToChest() { if (chest.IsOpen) chest.DepositAll(); }

        public void CloseAll()
        {
            inventory.SetOpen(false);
            craft.SetOpen(false);
            CloseChest();
        }

        /// <summary>영상 찍기용: 조작 안내 글(오른쪽 위)·아래 안내 문구를 숨김.</summary>
        public void SetCinematic(bool on)
        {
            help.enabled = !on;
            prompt.enabled = !on;
            saveText.enabled = !on;
        }

        public void ShowBuild(string text) => buildBar.Show(TouchMode ? ForTouch(text) : text);
        public void ShowDeath(bool on) => deathOverlay.SetActive(on);
        public void SetPrompt(string text) => prompt.text = (TouchMode ? ForTouch(text) : text) ?? "";

        /// <summary>터치 모드에선 키 안내("E  ", "Space  ", 건축 막대의 키 줄)를 뺀다 — 화면 버튼에 글자가 있으니.</summary>
        static string ForTouch(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            int nl = text.IndexOf('\n');
            if (nl > 0) text = text.Substring(0, nl);
            int gap = text.IndexOf("  ");
            if (gap > 0 && gap <= 5) text = text.Substring(gap + 2);
            return text.Replace("X 키로 ", "");
        }

        // ───────────────────────── 터치 모드

        /// <summary>처음 켤 때: -touch 인자 → 저장된 선택(F2) → 휴대폰이거나 터치 화면이 있으면 켬.</summary>
        public static bool DefaultTouchMode()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-touch") >= 0) return true;
            if (PlayerPrefs.HasKey(TouchPref)) return PlayerPrefs.GetInt(TouchPref) == 1;
            return Application.isMobilePlatform || Touchscreen.current != null;
        }

        /// <summary>터치 모드 켜고 끄기. remember 면 다음 실행에도 그대로 (F2).</summary>
        public void SetTouchMode(bool on, bool remember)
        {
            TouchMode = on;
            touch.SetVisible(on);
            scaler.referenceResolution = on ? TouchReference : PcReference;
            // 안내 문구는 버튼 사이로 올리고 좁게, 건축 막대는 위로, 알림은 조이스틱 위로
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, on ? 270 : 150), new Vector2(on ? 620 : 900, 34));
            buildBar.SetTop(on);
            toasts.SetLift(on ? 130 : 0);
            help.text = on ? (Application.isMobilePlatform ? "" : "터치 모드 — F2로 끄기") : HelpKeys;
            if (remember) { PlayerPrefs.SetInt(TouchPref, on ? 1 : 0); PlayerPrefs.Save(); }
        }
        public void SetSaveNote(string text) => saveText.text = text ?? "";

        // ───────────────────────── 알림·떠오르는 숫자·체력 막대

        public void Toast(string text, Color color) => toasts.Add(text, color);
        public void Float(Vector3 world, string text, Color color, int size = 22) => floats.Add(world, text, color, size);

        /// <summary>공룡 머리 위 체력 막대를 몇 초 보여 준다.</summary>
        public void ShowBar(object key, string name) => bars.Show(key, name);

        // ───────────────────────── 갱신

        /// <summary>행동 결과를 알림으로 보이고 창을 새로 그린다 (가방·제작 버튼).</summary>
        internal void Report(ActionResult r)
        {
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (inventory == null) return;
            inventory.Refresh();
            if (chest.IsOpen && chest.Target != null) chest.Refresh();
            if (craft.IsOpen) craft.Refresh();
        }

        void Update()
        {
            hpFill.fillAmount = State.Hp / State.MaxHp;
            hpText.text = $"체력 {Mathf.CeilToInt(State.Hp)} / {State.MaxHp}";
            var st = State.Stamina;
            staminaFill.fillAmount = st.Max > 0 ? st.Value / st.Max : 0;
            staminaFill.color = st.Value >= State.Data.Player.RollCost ? new Color(0.72f, 0.86f, 0.3f) : new Color(0.95f, 0.55f, 0.2f);
            var w = State.Gear.EquippedDef(EquipSlot.Weapon);
            statText.text = $"공격 {State.Gear.AttackDamage} · 사거리 {State.Gear.AttackRange:0.0}m · 방어 {State.Gear.Armor} · {(w != null ? w.Name : "맨손")}";

            toasts.Tick();
            touch.Tick(AnyPanelOpen);
            var cam = Camera.main;
            floats.Tick(cam);
            bars.Tick(cam);
            craft.Tick();
        }

        /// <summary>세상 위치를 화면 UI 위치로 (카메라 뒤면 숨김).</summary>
        internal void PlaceOnScreen(RectTransform rt, Camera cam, Vector3 world)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { rt.gameObject.SetActive(false); return; }
            rt.gameObject.SetActive(true);
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sp, null, out var local);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = local;
            }
            else
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sp, canvas.worldCamera, out var local);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = local;
            }
        }
    }
}
