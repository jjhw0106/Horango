using System.Collections.Generic;
using System.Linq;
using Horango.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 화면 UI 전부: 체력·능력치, 안내 문구, 알림, 떠오르는 숫자, 공룡 체력 막대, 가방·제작·상자 창, 건축 막대, 쓰러짐 화면.
    /// 씬 편집 없이 코드로 만든다.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        GameState state;
        Canvas canvas;
        RectTransform root;

        Image hpFill;
        Text hpText, statText, prompt, buildText, deathText, saveText;
        RectTransform toastBox, floatBox, barBox;
        GameObject buildBar, deathOverlay;

        // 가방
        GameObject invPanel;
        SlotView[] invSlots;
        readonly Dictionary<EquipSlot, SlotView> equipSlots = new Dictionary<EquipSlot, SlotView>();
        Text invStats, tooltip;

        // 제작
        GameObject craftPanel;
        RectTransform craftList;
        readonly List<(RecipeDef r, Text inputs, Button button, Text tag)> craftRows = new List<(RecipeDef, Text, Button, Text)>();
        float craftRefresh;

        // 상자
        GameObject chestPanel;
        SlotView[] chestInvSlots, chestSlots;
        Building openChest;

        public bool AnyPanelOpen => invPanel.activeSelf || craftPanel.activeSelf || chestPanel.activeSelf;
        public Building OpenChest => openChest;

        public static Hud Create(GameState state)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var hud = go.AddComponent<Hud>();
            hud.state = state;
            hud.canvas = go.GetComponent<Canvas>();
            hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            hud.root = (RectTransform)go.transform;
            hud.Build();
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

        void Build()
        {
            // 체력·능력치 (왼쪽 위)
            var top = UiKit.Panel("Status", root, new Color(0, 0, 0, 0.45f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -16), new Vector2(340, 74));
            var hpBg = UiKit.Panel("HpBg", top, new Color(0.15f, 0.05f, 0.05f, 0.9f), null).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(316, 24));
            hpFill = UiKit.Panel("HpFill", hpBg, new Color(0.85f, 0.28f, 0.22f), null);
            hpFill.rectTransform.Fill(2);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpText = UiKit.Label("HpText", hpBg, "", 15, TextAnchor.MiddleCenter, true);
            hpText.rectTransform.Fill();
            statText = UiKit.Label("Stats", top, "", 15);
            statText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -42), new Vector2(316, 24));

            // 조작 안내 (오른쪽 위)
            var help = UiKit.Label("Help", root, "WASD 이동  ·  E 캐기/열기  ·  Space 공격  ·  Tab 가방  ·  C 제작  ·  B 건축  ·  F5 저장", 14, TextAnchor.UpperRight);
            help.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -14), new Vector2(900, 24));
            help.color = new Color(1, 1, 1, 0.8f);
            saveText = UiKit.Label("Save", root, "", 13, TextAnchor.UpperRight);
            saveText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -36), new Vector2(400, 20));
            saveText.color = UiKit.Dim;

            // 안내 문구 (아래 가운데)
            prompt = UiKit.Label("Prompt", root, "", 20, TextAnchor.MiddleCenter, true);
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(900, 34));

            toastBox = UiKit.Rect("Toasts", root).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, -40), new Vector2(420, 300));
            floatBox = UiKit.Rect("Floats", root).Fill();
            barBox = UiKit.Rect("Bars", root).Fill();

            // 건축 막대
            var bb = UiKit.Panel("BuildBar", root, new Color(0, 0, 0, 0.55f), null);
            bb.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(980, 70));
            buildBar = bb.gameObject;
            buildText = UiKit.Label("Text", bb.transform, "", 17, TextAnchor.MiddleCenter);
            buildText.rectTransform.Fill(8);
            buildBar.SetActive(false);

            BuildInventory();
            BuildCraft();
            BuildChest();

            // 쓰러짐
            var dim = UiKit.Panel("Death", root, new Color(0.08f, 0.02f, 0.02f, 0.6f), null);
            dim.rectTransform.Fill();
            deathOverlay = dim.gameObject;
            deathText = UiKit.Label("Text", dim.transform, "쓰러졌어요…\n모닥불 옆에서 다시 일어납니다", 34, TextAnchor.MiddleCenter, true);
            deathText.rectTransform.Fill();
            deathOverlay.SetActive(false);
            RefreshAll();
        }

        void BuildInventory()
        {
            var p = UiKit.Panel("Inventory", root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10, 20), new Vector2(560, 470));
            invPanel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "가방", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
            invStats = UiKit.Label("Stats", p.transform, "", 15, TextAnchor.UpperRight);
            invStats.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(330, 24));

            const float s = 58, gap = 6;
            invSlots = new SlotView[state.Inventory.Slots.Length];
            for (int i = 0; i < invSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + (i % 6) * (s + gap), -64 - (i / 6) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { var st = state.Inventory.Slots[idx]; if (st != null) Report(state.Use(st.Id)); };
                sv.OnHover = ShowTooltip;
                invSlots[i] = sv;
            }
            var eqLabel = UiKit.Label("EqTitle", p.transform, "장비", 16, TextAnchor.MiddleCenter, true);
            eqLabel.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -58), new Vector2(110, 22));
            var slots = new[] { (EquipSlot.Weapon, "무기"), (EquipSlot.Head, "머리"), (EquipSlot.Body, "몸") };
            for (int i = 0; i < slots.Length; i++)
            {
                var (slot, cap) = slots[i];
                var sv = SlotView.Create(p.transform, 70, cap);
                ((RectTransform)sv.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -86 - i * 80), new Vector2(70, 70));
                sv.OnClick = () => Report(state.Unequip(slot));
                sv.OnHover = ShowTooltip;
                equipSlots[slot] = sv;
            }
            tooltip = UiKit.Label("Tooltip", p.transform, "", 15, TextAnchor.UpperLeft);
            tooltip.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 16), new Vector2(510, 96));
            invPanel.SetActive(false);
        }

        void BuildCraft()
        {
            var p = UiKit.Panel("Craft", root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 20), new Vector2(560, 640));
            craftPanel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "제작", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
            var hint = UiKit.Label("Hint", p.transform, "작업대·화로·모루 가까이에 서면 더 많은 것을 만들 수 있어요", 13, TextAnchor.UpperRight);
            hint.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -28), new Vector2(330, 20));
            hint.color = UiKit.Dim;

            var view = UiKit.Rect("View", p.transform);
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(16, 16); view.offsetMax = new Vector2(-16, -60);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30;
            var bgImg = view.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0, 0, 0, 0.001f);
            craftList = UiKit.Rect("List", view);
            craftList.anchorMin = new Vector2(0, 1); craftList.anchorMax = new Vector2(1, 1); craftList.pivot = new Vector2(0.5f, 1);
            scroll.content = craftList;

            const float rowH = 66;
            int i = 0;
            foreach (var r in state.Data.Recipes.OrderBy(StationOrder))
            {
                var row = UiKit.Panel("Row", craftList, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.02f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -i * rowH); row.sizeDelta = new Vector2(0, rowH - 4);
                var icon = SlotView.Create(row, 54);
                ((RectTransform)icon.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(54, 54));
                icon.Set(r.Out, r.Count, state.Data);
                var recipe = r;
                icon.OnHover = id => { };
                var name = UiKit.Label("Name", row, state.Data.NameOf(r.Out) + (r.Count > 1 ? $" ×{r.Count}" : ""), 17, TextAnchor.UpperLeft, true);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -8), new Vector2(250, 24));
                var tag = UiKit.Label("Tag", row, r.Station != null ? state.StationName(r.Station) : "어디서나", 13, TextAnchor.UpperRight);
                tag.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-104, -10), new Vector2(150, 20));
                var inputs = UiKit.Label("Inputs", row, "", 14, TextAnchor.UpperLeft);
                inputs.supportRichText = true;
                inputs.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -34), new Vector2(330, 24));
                var btn = UiKit.Button("Make", row, "만들기", () => Report(state.Craft(recipe)), 15);
                ((RectTransform)btn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(88, 40));
                craftRows.Add((r, inputs, btn, tag));
                i++;
            }
            craftList.sizeDelta = new Vector2(0, i * rowH);
            craftPanel.SetActive(false);
        }

        static int StationOrder(RecipeDef r) => r.Station switch { null => 0, "campfire" => 1, "workbench" => 2, "forge" => 3, "anvil" => 4, _ => 5 };

        void BuildChest()
        {
            var p = UiKit.Panel("Chest", root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(760, 330));
            chestPanel = p.gameObject;
            var t1 = UiKit.Label("T1", p.transform, "가방 (누르면 상자로)", 18, TextAnchor.UpperLeft, true);
            t1.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -16), new Vector2(330, 26));
            var t2 = UiKit.Label("T2", p.transform, "보관 상자 (누르면 가방으로)", 18, TextAnchor.UpperLeft, true);
            t2.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448, -16), new Vector2(300, 26));
            const float s = 52, gap = 6;
            chestInvSlots = new SlotView[state.Inventory.Slots.Length];
            for (int i = 0; i < chestInvSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + (i % 6) * (s + gap), -54 - (i / 6) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { if (openChest != null) { state.Inventory.MoveSlotTo(idx, openChest.Storage); RefreshAll(); } };
                chestInvSlots[i] = sv;
            }
            chestSlots = new SlotView[12];
            for (int i = 0; i < chestSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448 + (i % 4) * (s + gap), -54 - (i / 4) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { if (openChest != null && idx < openChest.Storage.Slots.Length) { openChest.Storage.MoveSlotTo(idx, state.Inventory); RefreshAll(); } };
                chestSlots[i] = sv;
            }
            chestPanel.SetActive(false);
        }

        // ───────────────────────── 창 열고 닫기

        public void ToggleInventory() { bool on = !invPanel.activeSelf; CloseChest(); invPanel.SetActive(on); RefreshAll(); }
        public void ToggleCraft() { bool on = !craftPanel.activeSelf; CloseChest(); craftPanel.SetActive(on); craftRefresh = 0; RefreshAll(); }
        public void ShowInventory(bool on) { invPanel.SetActive(on); RefreshAll(); }
        public void ShowCraft(bool on) { craftPanel.SetActive(on); craftRefresh = 0; RefreshAll(); }

        public void OpenChestPanel(Building b)
        {
            invPanel.SetActive(false);
            craftPanel.SetActive(false);
            openChest = b;
            chestPanel.SetActive(true);
            RefreshAll();
        }

        public void CloseChest()
        {
            openChest = null;
            chestPanel.SetActive(false);
        }

        public void CloseAll()
        {
            invPanel.SetActive(false);
            craftPanel.SetActive(false);
            CloseChest();
        }

        public void ShowBuild(string text) { buildBar.SetActive(text != null); if (text != null) buildText.text = text; }
        public void ShowDeath(bool on) => deathOverlay.SetActive(on);
        public void SetPrompt(string text) => prompt.text = text ?? "";
        public void SetSaveNote(string text) => saveText.text = text ?? "";

        void Report(ActionResult r)
        {
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
            RefreshAll();
        }

        void ShowTooltip(string id)
        {
            var d = state.Data.Item(id);
            if (d == null) { tooltip.text = ""; return; }
            var parts = new List<string>();
            if (d.Damage > 0) parts.Add($"공격 {d.Damage}");
            if (d.Power > 1) parts.Add($"{(d.Tool == ToolType.Axe ? "베기" : "캐기")} 힘 {d.Power}");
            if (d.Armor > 0) parts.Add($"방어 {d.Armor}");
            if (d.Heal > 0) parts.Add($"회복 {d.Heal}");
            if (d.Speed != 1f) parts.Add($"속도 ×{d.Speed:0.##}");
            string action = d.Heal > 0 ? "누르면 먹기" : d.Slot != EquipSlot.None ? "누르면 장착" : d.Kind == ItemKind.Building ? "B 키로 짓기" : "";
            tooltip.text = $"<b>{d.Name}</b>  <color=#C8BBA0>{d.Tier}단계</color>\n{string.Join(" · ", parts)}\n<color=#C8BBA0>{d.Desc}</color>  <color=#FFD27A>{action}</color>";
            tooltip.supportRichText = true;
        }

        // ───────────────────────── 갱신

        public void RefreshAll()
        {
            if (invSlots == null) return;
            var inv = state.Inventory;
            for (int i = 0; i < invSlots.Length; i++) { var s = inv.Slots[i]; invSlots[i].Set(s?.Id, s?.Count ?? 0, state.Data); }
            foreach (var kv in equipSlots) kv.Value.Set(state.Equipped.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            invStats.text = $"공격 {state.AttackDamage}  ·  방어 {state.Armor}  ·  체력 {Mathf.CeilToInt(state.Hp)}/{state.MaxHp}";
            if (chestPanel.activeSelf && openChest != null)
            {
                for (int i = 0; i < chestInvSlots.Length; i++) { var s = inv.Slots[i]; chestInvSlots[i].Set(s?.Id, s?.Count ?? 0, state.Data); }
                for (int i = 0; i < chestSlots.Length; i++)
                {
                    var s = i < openChest.Storage.Slots.Length ? openChest.Storage.Slots[i] : null;
                    chestSlots[i].Set(s?.Id, s?.Count ?? 0, state.Data);
                }
            }
            if (craftPanel.activeSelf) RefreshCraft();
        }

        void RefreshCraft()
        {
            foreach (var (r, inputs, button, tag) in craftRows)
            {
                var parts = new List<string>();
                foreach (var kv in r.In)
                {
                    int have = state.Inventory.Count(kv.Key);
                    string col = have >= kv.Value ? "#A8E890" : "#FF9A8A";
                    parts.Add($"{state.Data.NameOf(kv.Key)} <color={col}>{have}/{kv.Value}</color>");
                }
                inputs.text = string.Join("  ", parts);
                bool can = state.CanCraft(r, out _);
                button.interactable = can;
                bool stationOk = r.Station == null || state.NearestStation(r.Station, state.PlayerPos, state.Data.Player.StationRange) != null;
                tag.color = stationOk ? UiKit.Good : UiKit.Dim;
            }
        }

        // ───────────────────────── 알림·떠오르는 숫자·체력 막대

        readonly List<(Text t, float until)> toasts = new List<(Text, float)>();

        public void Toast(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            var t = UiKit.Label("Toast", toastBox, text, 18, TextAnchor.MiddleLeft, true);
            t.color = color;
            t.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(420, 26));
            toasts.Add((t, Time.time + 3.2f));
            if (toasts.Count > 8) { Destroy(toasts[0].t.gameObject); toasts.RemoveAt(0); }
        }

        readonly List<(Text t, Vector3 pos, float born)> floats = new List<(Text, Vector3, float)>();

        public void Float(Vector3 world, string text, Color color, int size = 22)
        {
            var t = UiKit.Label("Float", floatBox, text, size, TextAnchor.MiddleCenter, true);
            t.color = color;
            t.rectTransform.sizeDelta = new Vector2(300, 40);
            floats.Add((t, world, Time.time));
        }

        readonly Dictionary<object, (RectTransform bar, Image fill, Text name, float until)> bars = new Dictionary<object, (RectTransform, Image, Text, float)>();

        /// <summary>공룡 머리 위 체력 막대를 몇 초 보여 준다.</summary>
        public void ShowBar(object key, string name)
        {
            if (!bars.TryGetValue(key, out var b))
            {
                var bg = UiKit.Panel("Bar", barBox, new Color(0, 0, 0, 0.6f), null).rectTransform;
                bg.sizeDelta = new Vector2(110, 12);
                var fill = UiKit.Panel("Fill", bg, new Color(0.9f, 0.3f, 0.25f), null);
                fill.rectTransform.Fill(2);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                var label = UiKit.Label("Name", bg, name, 13, TextAnchor.LowerCenter, true);
                label.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(200, 18));
                b = (bg, fill, label, 0);
            }
            b.until = Time.time + 5f;
            bars[key] = b;
        }

        public System.Func<object, (Vector3 pos, float hp01, bool alive)?> BarSource;

        void Update()
        {
            hpFill.fillAmount = state.Hp / state.MaxHp;
            hpText.text = $"체력 {Mathf.CeilToInt(state.Hp)} / {state.MaxHp}";
            var w = state.EquippedDef(EquipSlot.Weapon);
            statText.text = $"공격 {state.AttackDamage}  ·  방어 {state.Armor}  ·  {(w != null ? w.Name : "맨손")}";

            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var (t, until) = toasts[i];
                if (Time.time > until) { Destroy(t.gameObject); toasts.RemoveAt(i); continue; }
                float a = Mathf.Clamp01((until - Time.time) / 0.6f);
                var c = t.color; c.a = a; t.color = c;
            }
            for (int i = 0; i < toasts.Count; i++)
            {
                var rt = toasts[i].t.rectTransform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0, (toasts.Count - 1 - i) * 28), Time.deltaTime * 12);
            }

            var cam = Camera.main;
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var (t, pos, born) = floats[i];
                float age = Time.time - born;
                if (age > 1.1f || cam == null) { Destroy(t.gameObject); floats.RemoveAt(i); continue; }
                Place(t.rectTransform, cam, pos + Vector3.up * (age * 1.2f));
                var c = t.color; c.a = 1f - Mathf.Clamp01((age - 0.6f) / 0.5f); t.color = c;
            }

            var dead = new List<object>();
            foreach (var kv in bars)
            {
                var (bar, fill, _, until) = kv.Value;
                var src = BarSource?.Invoke(kv.Key);
                if (Time.time > until || src == null || !src.Value.alive || cam == null) { Destroy(bar.gameObject); dead.Add(kv.Key); continue; }
                fill.fillAmount = src.Value.hp01;
                Place(bar, cam, src.Value.pos);
            }
            foreach (var k in dead) bars.Remove(k);

            if (craftPanel.activeSelf)
            {
                craftRefresh -= Time.deltaTime;
                if (craftRefresh <= 0) { craftRefresh = 0.3f; RefreshCraft(); }
            }
        }

        void Place(RectTransform rt, Camera cam, Vector3 world)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { rt.gameObject.SetActive(false); return; }
            rt.gameObject.SetActive(true);
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = local;
            }
            else
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, canvas.worldCamera, out var local);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = local;
            }
        }
    }
}
