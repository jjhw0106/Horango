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

        Image hpFill, staminaFill, manaFill;
        Image helpBg;
        bool helpShown = true;
        Text hpText, statText, baseText, prompt, deathText, saveText, help, targetMark;
        object target;
        GameObject deathOverlay;

        Toasts toasts;
        FloatingTexts floats;
        WorldBars bars;
        BuildBar buildBar;
        InventoryPanel inventory;
        CraftPanel craft;
        MercPanel mercs;
        RegionPanel regions;
        ChestPanel chest;
        TouchControls touch;
        QuickBar quick;
        MiniMap minimap;
        SkillBar skillBar;

        const string HelpKeys = "WASD 이동  ·  Shift 달리기  ·  Ctrl 구르기  ·  E 캐기/열기  ·  Space 공격  ·  Q·R·G 스킬  ·  Tab 타겟(Esc 취소)  ·  1~8 퀵슬롯\nI 가방  ·  C 제작  ·  M 용병  ·  B 건축  ·  Q 상자에 모두 넣기  ·  F5 저장  ·  F3 툰  ·  F4 카메라";

        /// <summary>퀵슬롯 칸을 눌렀을 때 (GameApp 이 캐릭터의 UseQuick 으로 이어 줌 — 먹는 동작까지).</summary>
        public System.Action<int> QuickUse;
        /// <summary>스킬 칸(0·1 = 무기, 2 = 방패)을 눌렀을 때.</summary>
        public System.Action<int> SkillUse;
        public SkillBar Skills => skillBar;
        /// <summary>퀵슬롯 막대를 숨길 때 (건축 모드).</summary>
        public System.Func<bool> QuickHidden;

        /// <summary>가방 창에서 마우스를 올려 둔 아이템 (숫자 키로 퀵슬롯 등록). 창이 닫혀 있으면 null.</summary>
        public string InventoryHoverId => inventory != null && inventory.IsOpen ? inventory.HoverId : null;
        /// <summary>가방 창에서 마우스를 올려 둔 가방 칸 번호 (Delete 로 버리기). 없으면 -1.</summary>
        public int InventoryHoverSlot => inventory != null && inventory.IsOpen ? inventory.HoverSlot : -1;
        public InventoryPanel Bag => inventory;
        public QuickBar Quick => quick;
        public MiniMap MiniMap => minimap;
        /// <summary>가방 창에서 이 아이템이 보이는 칸 (자동 시연용).</summary>
        public SlotView InventorySlotOf(string id) => inventory.SlotOf(id);
        const string TouchPref = "touch_mode";
        /// <summary>터치 모드 캔버스 기준 크기 — PC(1600×900)보다 UI가 약 1.18배 커진다.</summary>
        static readonly Vector2 TouchReference = new Vector2(1360, 765), PcReference = new Vector2(1600, 900);

        /// <summary>터치 모드: 화면 조이스틱·버튼을 보이고 UI를 키운다 (F2로 켜고 끔, 터치 화면이면 처음부터 켜짐).</summary>
        public bool TouchMode { get; private set; }
        public TouchControls Touch => touch;

        public bool AnyPanelOpen => inventory.IsOpen || craft.IsOpen || chest.IsOpen || mercs.IsOpen || regions.IsOpen;
        public bool RegionsOpen => regions.IsOpen;
        /// <summary>지역 창 [떠나기] → GameApp.Travel (M8).</summary>
        public System.Action<string> Travel;
        public bool MercsOpen => mercs.IsOpen;
        public bool InventoryOpen => inventory.IsOpen;
        public bool CraftOpen => craft.IsOpen;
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
            var top = UiKit.Panel("Status", Root, new Color(0, 0, 0, 0.45f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -16), new Vector2(390, 136));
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
            // 마나 (마법 지팡이) — 기력 아래 파란 막대
            var mnBg = UiKit.Panel("ManaBg", top, new Color(0.03f, 0.05f, 0.12f, 0.9f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -52), new Vector2(316, 9));
            manaFill = UiKit.Panel("ManaFill", mnBg, new Color(0.35f, 0.6f, 1f), null);
            manaFill.rectTransform.Fill(1);
            manaFill.type = Image.Type.Filled;
            manaFill.fillMethod = Image.FillMethod.Horizontal;
            statText = UiKit.Label("Stats", top, "", 15);
            statText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -66), new Vector2(370, 40));
            statText.alignment = TextAnchor.UpperLeft;
            statText.horizontalOverflow = HorizontalWrapMode.Overflow;   // 두 줄로 나눠 적는다 — 저절로 줄이 바뀌면 아래 줄과 겹침
            // 기지 등급·다음 목표 (M6)
            baseText = UiKit.Label("Base", top, "", 13);
            baseText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -110), new Vector2(370, 20));
            baseText.color = UiKit.Gold;

            // 조작 안내 (오른쪽 위)
            // 밝은 풀밭 위에서도 읽히게 어두운 바탕을 깐다
            helpBg = UiKit.Panel("HelpBg", Root, new Color(0, 0, 0, 0.45f), null);
            help = UiKit.Label("Help", helpBg.transform, HelpKeys, 14, TextAnchor.MiddleRight);
            help.rectTransform.Fill(8);
            help.horizontalOverflow = HorizontalWrapMode.Overflow;
            help.color = new Color(1, 1, 1, 0.95f);
            FitHelp();
            saveText = UiKit.Label("Save", Root, "", 13, TextAnchor.UpperRight);
            saveText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -58), new Vector2(400, 20));
            saveText.color = UiKit.Dim;
            // 미니맵 (오른쪽 위, 터치 모드는 왼쪽 위) — 창들보다 먼저 만들어 창이 위에 뜬다
            minimap = new MiniMap(this);

            // 안내 문구 (아래 가운데)
            prompt = UiKit.Label("Prompt", Root, "", 20, TextAnchor.MiddleCenter, true);
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(900, 34));

            toasts = new Toasts(Root);
            floats = new FloatingTexts(this);
            bars = new WorldBars(this);
            // 타겟 표시: 고른 적 머리 위 금색 ▼ (체력 막대는 고른 동안 계속 보임)
            targetMark = UiKit.Label("Target", Root, "▼", 30, TextAnchor.MiddleCenter, true);
            targetMark.rectTransform.sizeDelta = new Vector2(60, 40);
            targetMark.color = UiKit.Gold;
            targetMark.raycastTarget = false;
            targetMark.gameObject.SetActive(false);
            buildBar = new BuildBar(Root);
            // 터치 버튼은 창보다 먼저(아래에) 만든다 — 창이 열리면 창이 위에서 터치를 받는다
            touch = new TouchControls(Root, input.Touch);
            quick = new QuickBar(this);
            skillBar = new SkillBar(this);
            inventory = new InventoryPanel(this);
            craft = new CraftPanel(this);
            chest = new ChestPanel(this);
            mercs = new MercPanel(this);
            regions = new RegionPanel(this);

            // 길게 눌러 보는 아이템 설명 (맨 위에 뜸)
            tipBg = UiKit.Panel("Tip", Root, new Color(0.09f, 0.07f, 0.05f, 0.95f), null);
            tipBg.raycastTarget = false;
            tipText = UiKit.Label("Text", tipBg.transform, "", 17, TextAnchor.UpperLeft);
            tipText.supportRichText = true;
            tipText.raycastTarget = false;
            tipText.rectTransform.Fill(12);
            tipBg.gameObject.SetActive(false);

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

        // 터치 모드에선 창이 화면 가운데에 크게 뜨므로 가방·제작은 하나씩
        public void ToggleInventory() { bool on = !inventory.IsOpen; Fx.Sfx.Play(on ? "open" : "close"); CloseChest(); if (on) mercs.SetOpen(false); if (on && TouchMode) craft.SetOpen(false); inventory.SetOpen(on); RefreshAll(); }
        public void ToggleCraft() { bool on = !craft.IsOpen; Fx.Sfx.Play(on ? "open" : "close"); CloseChest(); if (on) mercs.SetOpen(false); if (on && TouchMode) inventory.SetOpen(false); craft.Show(on); RefreshAll(); }
        /// <summary>용병 창 (다른 창은 닫음 — 화면 왼쪽 같은 자리).</summary>
        public void ToggleMercs()
        {
            bool on = !mercs.IsOpen;
            Fx.Sfx.Play(on ? "open" : "close");
            if (on) { inventory.SetOpen(false); craft.SetOpen(false); CloseChest(); }
            mercs.Show(on);
            RefreshAll();
        }
        string DungeonProgress()
        {
            var L = State.Regions.Layout;
            if (L == null) return "";
            if (State.Regions.DungeonCleared) return "정복!";
            int cleared = 0, battles = 0;
            foreach (var r in L.Rooms)
                if (r.Kind == RoomKind.Battle || r.Kind == RoomKind.Boss) { battles++; if (State.Regions.RoomCleared(r.Index)) cleared++; }
            var here = L.RoomAt(State.PlayerPos);
            string room = here == null ? "통로" : here.Kind switch { RoomKind.Entrance => "입구", RoomKind.Battle => "전투방", RoomKind.Treasure => "보물방", RoomKind.Rest => "쉼터", _ => "보스방" };
            return $"{room} · 방 {cleared}/{battles}";
        }

        /// <summary>지역 창 (출정 문·화톳불 앞 E) — 다른 창은 닫음.</summary>
        public void ShowRegions(bool on)
        {
            Fx.Sfx.Play(on ? "open" : "close");
            if (on) { inventory.SetOpen(false); craft.SetOpen(false); mercs.SetOpen(false); CloseChest(); }
            regions.Show(on);
        }
        public void ShowMercs(bool on) { if (on) { inventory.SetOpen(false); craft.SetOpen(false); } mercs.Show(on); }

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
            mercs.SetOpen(false);
            regions.SetOpen(false);
            CloseChest();
        }

        /// <summary>조작 안내 바탕을 글 크기에 맞추고, 글이 없거나 숨길 때는 바탕도 끈다.</summary>
        void FitHelp()
        {
            helpBg.gameObject.SetActive(helpShown && !string.IsNullOrEmpty(help.text));
            helpBg.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -16), new Vector2(help.preferredWidth + 20, help.preferredHeight + 12));
        }

        /// <summary>영상 찍기용: 조작 안내 글(오른쪽 위)·아래 안내 문구를 숨김.</summary>
        public void SetCinematic(bool on)
        {
            helpShown = !on;
            FitHelp();
            prompt.enabled = !on;
            saveText.enabled = !on;
            minimap.SetShown(!on);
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
            quick.Layout(on);
            minimap.Layout(on);
            skillBar.Layout(on);
            LayoutPanels();
            help.text = on ? (Application.isMobilePlatform ? "" : "터치 모드 — F2로 끄기") : HelpKeys;
            FitHelp();
            if (remember) { PlayerPrefs.SetInt(TouchPref, on ? 1 : 0); PlayerPrefs.Save(); }
        }
        public void SetSaveNote(string text) => saveText.text = text ?? "";

        // ───────────────────────── 알림·떠오르는 숫자·체력 막대

        public void Toast(string text, Color color) => toasts.Add(text, color);
        public void Float(Vector3 world, string text, Color color, int size = 22) => floats.Add(world, text, color, size);

        /// <summary>공룡 머리 위 체력 막대를 몇 초 보여 준다.</summary>
        public void ShowBar(object key, string name) => bars.Show(key, name);
        /// <summary>내 편(용병) 체력 막대: 초록, 조금 짧게.</summary>
        public void ShowAllyBar(object key, string name) => bars.Show(key, name, new Color(0.45f, 0.85f, 0.35f), 80);

        /// <summary>타겟 표시(▼)가 지금 켜져 있나 (자동 시연 점검용).</summary>
        public bool TargetMarkShown => targetMark.gameObject.activeSelf;

        /// <summary>고른 적(타겟) 표시 — key 가 null 이면 끔. 고른 동안 체력 막대도 계속 보인다.</summary>
        /// <summary>공룡 이름 + 권장 장비 점수 (내 점수가 모자라면 빨갛게).</summary>
        public string CreatureLabel(CreatureDef d)
        {
            if (d == null) return null;
            string name = d.Rank == CreatureRank.Boss ? $"<color=#FF9A5A>[우두머리] {d.Name}</color>"
                : d.Rank == CreatureRank.Elite ? $"<color=#FFD27A>[정예] {d.Name}</color>" : d.Name;
            if (d.Recommended <= 0) return name;
            string c = State.Gear.Score >= d.Recommended ? "#C8BBA0" : "#F08A7A";
            return $"{name} <size=11><color={c}>권장 {d.Recommended}</color></size>";
        }

        public void SetTarget(object key, string name)
        {
            target = key;
            if (key != null) bars.Show(key, name);
            else if (targetMark.gameObject.activeSelf) targetMark.gameObject.SetActive(false);
        }

        // ───────────────────────── 갱신

        /// <summary>행동 결과를 알림으로 보이고 창을 새로 그린다 (가방·제작 버튼).</summary>
        internal void Report(ActionResult r, string okSound = "click")
        {
            Fx.Sfx.Play(r.Ok ? okSound : "error");
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (inventory == null) return;
            inventory.Refresh();
            quick?.Refresh();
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
            var rg = State.Ranged;
            manaFill.fillAmount = rg.MaxMana > 0 ? rg.Mana / rg.MaxMana : 0;
            var w = State.Gear.EquippedDef(EquipSlot.Weapon);
            string extra = w == null || !w.IsRanged ? ""
                : w.IsMagic ? $" · 마나 {w.Mana}/발"
                : $" · {State.Data.NameOf(w.Ammo)} {rg.AmmoLeft}";
            statText.text = $"<b><color=#FFD27A>장비 점수 {State.Gear.Score}</color></b> · {(w != null ? State.Upgrade.DisplayName(w.Id) : "맨손")}{extra}\n공격 {State.Gear.AttackDamage} · 사거리 {State.Gear.AttackRange:0.#}m · 방어 {State.Gear.Armor}";
            baseText.text = State.InVillage ? $"{State.Region.Name} · {State.Base.Summary}"
                : State.Region.Dungeon ? $"{State.Region.Name} · {DungeonProgress()}"
                : $"{State.Region.Name} · 마을 {State.Base.Level}단계";
            quick.Tick();
            skillBar.Tick();
            minimap.Tick();

            toasts.Tick();
            touch.Tick(AnyPanelOpen);
            var cam = Camera.main;
            floats.Tick(cam);
            bars.Tick(cam);
            if (target != null && cam != null && BarSource?.Invoke(target) is var src && src != null && src.Value.alive)
                PlaceOnScreen(targetMark.rectTransform, cam, src.Value.pos + Vector3.up * 0.55f);
            else if (targetMark.gameObject.activeSelf) targetMark.gameObject.SetActive(false);
            craft.Tick();
            mercs.Tick();
            if (Root.rect.size != lastRootSize) LayoutPanels();   // 화면 크기·비율이 바뀌면(회전·창 크기) 창 배율 다시
        }

        // ───────────────────────── 터치 모드: 창 키우기

        Vector2 lastRootSize;

        /// <summary>창이 쓸 수 있는 자리에서 빼는 부분: 가로 = 오른쪽 위 [닫기] 버튼 양쪽, 세로 = 위 퀵슬롯 + 아래 여백.</summary>
        static readonly Vector2 TouchReserve = new Vector2(2 * 128, QuickBar.TouchHeight + 22);
        /// <summary>창 가운데 높이 (퀵슬롯 아래 남은 자리의 가운데).</summary>
        internal static float TouchCenterY => -(QuickBar.TouchHeight + 12 - 10) / 2f;

        /// <summary>화면 dpi (책상 모니터·모를 때는 400dpi 휴대폰으로 셈 — PC에서 F2로 본 모양 = 휴대폰 모양).</summary>
        static float Dpi => Screen.dpi >= 200 ? Screen.dpi : 400f;

        /// <summary>UI 단위 → 실제 cm (지금 화면 기준).</summary>
        public float UnitsToCm(float units) => units * Mathf.Max(0.01f, canvas.scaleFactor) / (Dpi / 2.54f);

        /// <summary>
        /// 터치 모드 창 배율: 칸(<paramref name="slot"/> 단위)이 약 1cm가 되게 — 단 창(<paramref name="size"/>)이 화면에 들어가는 만큼만(최소 1배).
        /// </summary>
        internal float TouchPanelScale(Vector2 size, float slot)
        {
            var r = Root.rect.size;
            float cm = (Dpi / 2.54f) / Mathf.Max(0.01f, canvas.scaleFactor);
            float want = cm / slot;
            float fit = Mathf.Min((r.x - TouchReserve.x) / size.x, (r.y - TouchReserve.y) / size.y);
            return Mathf.Max(1f, Mathf.Min(want, fit));
        }

        /// <summary>터치 모드 창 세로 길이 (배율 k일 때 퀵슬롯 아래 남은 높이를 다 씀 — 제작 목록처럼 늘어나는 창).</summary>
        internal float TouchPanelHeight(float k) => (Root.rect.height - TouchReserve.y) / k;

        void LayoutPanels()
        {
            if (inventory == null) return;   // 만들기 전(처음 SetTouchMode) — 다 만든 뒤 Update 가 다시 부름
            lastRootSize = Root.rect.size;
            inventory.Layout(TouchMode);
            craft.Layout(TouchMode);
            chest.Layout(TouchMode);
            mercs.Layout(TouchMode);
            regions.Layout(TouchMode);
            if (TipShown && tipFor != null) ShowTip(tipFor);
        }

        /// <summary>가방 창 칸 하나의 지금 크기 (UI 단위, 자동 시연 점검용).</summary>
        public float SlotUnits(SlotView sv) => sv.Rect.rect.width * sv.Rect.lossyScale.x / Root.lossyScale.x;

        // ───────────────────────── 길게 눌러 아이템 설명

        Image tipBg;
        Text tipText;
        SlotView tipFor;
        public bool TipShown => tipBg != null && tipBg.gameObject.activeSelf;
        public string TipText => tipText != null ? tipText.text : "";

        /// <summary>이 칸을 길게 누르면 설명이 뜨고, 떼면 사라진다.</summary>
        public void AttachTip(SlotView sv)
        {
            sv.OnLongPress = ShowTip;
            sv.OnLongRelease = HideTip;
        }

        public void ShowTip(SlotView sv)
        {
            var text = DescribeItem(sv.ItemId);
            if (text == null || tipBg == null) return;
            tipText.text = text;
            tipFor = sv;
            var rt = tipBg.rectTransform;
            // 글 양에 맞춘 높이 (너비 480 고정, 안쪽 여백 12)
            var gen = tipText.GetGenerationSettings(new Vector2(480 - 24, 0));
            float h = tipText.cachedTextGeneratorForLayout.GetPreferredHeight(text, gen) / tipText.pixelsPerUnit;
            var size = new Vector2(480, Mathf.Max(64, h + 26));
            var c = new Vector3[4];
            sv.Rect.GetWorldCorners(c);
            Vector2 top = Root.InverseTransformPoint((c[1] + c[2]) * 0.5f), bottom = Root.InverseTransformPoint((c[0] + c[3]) * 0.5f);
            var half = Root.rect.size * 0.5f;
            bool above = top.y + 10 + size.y < half.y - 4;   // 위에 자리가 없으면 칸 아래에
            float x = Mathf.Clamp(top.x, -half.x + size.x / 2 + 8, half.x - size.x / 2 - 8);
            rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, above ? 0 : 1), new Vector2(x, above ? top.y + 10 : bottom.y - 10), size);
            tipBg.transform.SetAsLastSibling();
            tipBg.gameObject.SetActive(true);
        }

        public void HideTip() { if (tipBg != null) tipBg.gameObject.SetActive(false); }

        /// <summary>아이템 설명 (가방 아래 설명 줄·길게 누르기 공용). 없는 칸이면 null.</summary>
        public string DescribeItem(string id)
        {
            var d = State.Data.Item(id);
            if (d == null) return null;
            var parts = new System.Collections.Generic.List<string>();
            int lv = State.Upgrade.LevelOf(id);
            if (lv > 0) parts.Add($"<color=#FFD27A>강화 +{lv}</color>");
            var carved = State.Rune.RuneOn(id);
            if (carved != null) parts.Add($"<color=#9FD8C8>{State.Data.NameOf(carved.Id)}: {RuneSystem.Describe(carved)}</color>");
            if (d.Kind == ItemKind.Rune) parts.Add($"<color=#9FD8C8>{RuneSystem.Describe(State.Data.Rune(id))}</color>");
            foreach (var sid in State.Skill.On(id))
            {
                var k = State.Data.GearSkill(sid);
                if (k != null) parts.Add($"<color=#FFB27A>스킬 {k.Name}: {GearSkillSystem.Describe(k)}</color>");
            }
            int skillSlots = GearSkillSystem.SlotsOf(d);
            if (skillSlots > 0 && State.Skill.On(id).Count < skillSlots) parts.Add($"<color=#C8BBA0>빈 스킬 칸 {skillSlots - State.Skill.On(id).Count}</color>");
            if (d.Kind == ItemKind.SkillStone)
            {
                var k = State.Data.GearSkill(id);
                if (k != null) parts.Add($"<color=#FFB27A>{GearSkillSystem.Describe(k)}</color> · {GearSkillSystem.FamilyNames(k)}에 새김");
            }
            if (d.Kind == ItemKind.Tool)
            {
                parts.Add($"공격 {State.Upgrade.DamageOf(d)}");
                string what = d.Tool == ToolType.Axe ? "나무" : d.Tool == ToolType.Pick ? "바위" : State.Data.ToolName(d.Tool) + " 대상";
                parts.Add($"{what}에 {State.Gear.ToolDamage(d)} (×{State.Data.Player.ToolBonus:0.#})");
            }
            else if (d.Damage > 0) parts.Add($"공격 {State.Upgrade.DamageOf(d)}");
            if (d.Range > 0) parts.Add($"사거리 {d.Range:0.0}m");
            if (d.Armor > 0) parts.Add($"방어 {State.Upgrade.ArmorOf(d)}");
            if (d.Heal > 0) parts.Add($"회복 {d.Heal}");
            if (d.Speed != 1f) parts.Add($"속도 ×{d.Speed:0.##}");
            int score = State.Gear.ScoreOf(d);
            if (score > 0)
            {
                int diff = State.Gear.ScoreChangeIfEquipped(d);
                bool worn = State.Equipped.TryGetValue(d.Slot, out var cur) && cur == d.Id;
                string cmp = worn ? " <color=#C8BBA0>(착용 중)</color>"
                    : diff > 0 ? $" <color=#A8E890>(바꾸면 +{diff})</color>"
                    : diff < 0 ? $" <color=#F08A7A>(바꾸면 {diff})</color>" : "";
                parts.Insert(0, $"<color=#FFD27A>점수 {score}</color>{cmp}");
            }
            if (!string.IsNullOrEmpty(d.Ammo)) parts.Add($"{State.Data.NameOf(d.Ammo)} 1개/발");
            if (d.Mana > 0) parts.Add($"마나 {d.Mana}/발");
            if (d.Cooldown > 0) parts.Add($"쿨타임 {d.Cooldown:0.0#}초");
            string action = d.Heal > 0 ? "누르면 먹기"
                : d.Kind == ItemKind.Tool ? "누르면 생산도구 칸에 끼우기"
                : d.Kind == ItemKind.Bag ? (d.BagSlots > State.Inventory.Slots.Length ? "누르면 메기" : "지금 가방이 더 크거나 같아요")
                : d.Kind == ItemKind.Rune ? "룬 제단 가까이에서 누르면 낀 장비에 새기기(룬석 1)"
                : d.Kind == ItemKind.SkillStone ? "룬 제단 가까이에서 누르면 낀 무기·방패에 새기기"
                : d.Slot != EquipSlot.None ? "누르면 장착"
                : d.Kind == ItemKind.Building ? (TouchMode ? "[건축] 버튼으로 짓기" : "B 키로 짓기") : "";
            if (QuickbarSystem.CanHold(d)) action += (action.Length > 0 ? " · " : "") + (TouchMode ? "퀵슬롯: 위 칸으로 끌어다 놓기" : "퀵슬롯: 끌어다 놓기 / 숫자 키");
            var stats = parts.Count > 0 ? "\n" + string.Join(" · ", parts) : "";
            return $"<b>{State.Upgrade.DisplayName(id)}</b>  <color=#C8BBA0>{d.Tier}단계</color>{stats}\n<color=#C8BBA0>{d.Desc}</color>  <color=#FFD27A>{action}</color>";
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
