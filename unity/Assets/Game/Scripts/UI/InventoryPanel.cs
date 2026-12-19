using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 가방 창: 탭(전체·장비·재료·식량) + 정렬, 한 쪽에 칸 24개(누르면 장착·끼우기·먹기) — 배낭을 메면 쪽이 늘어난다(쪽 넘김 단추),
    /// 버리기 칸(끌어다 놓으면 버림, 누르면 마지막 것 되돌림),
    /// 장비 3칸(무기·머리·몸) · 생산도구 칸(도끼·곡괭이·삽·낚싯대 — 누르면 빼기), 능력치, 설명.
    /// </summary>
    public sealed class InventoryPanel
    {
        static readonly (ItemTab tab, string name)[] Tabs = { (ItemTab.All, "전체"), (ItemTab.Gear, "장비"), (ItemTab.Material, "재료"), (ItemTab.Food, "식량") };

        readonly Hud hud;
        readonly GameObject panel;
        readonly SlotView[] slots;
        readonly int[] slotIndex;     // 보이는 칸 → 가방 칸 번호 (-1 = 비움)
        readonly Dictionary<EquipSlot, SlotView> equipSlots = new Dictionary<EquipSlot, SlotView>();
        readonly Dictionary<ToolType, SlotView> toolSlots = new Dictionary<ToolType, SlotView>();
        readonly List<(ItemTab tab, Image bg, Text label)> tabButtons = new List<(ItemTab, Image, Text)>();
        readonly Text stats, tooltip, empty, title, pagerText, trashNote;
        readonly GameObject pager;
        readonly SlotView trash;
        ItemTab tab = ItemTab.All;
        int page, hoverSlot = -1;

        /// <summary>한 쪽에 보이는 칸 수 (6칸 × 4줄). 상자 창의 가방 쪽도 같다.</summary>
        public const int Page = 24;
        const string TrashHelp = "<b>버리기</b>\n<color=#C8BBA0>가방 물건을 여기에 끌어다 놓으면 그 칸을 통째로 버려요 (PC: 물건에 마우스를 올리고 Delete).\n마지막에 버린 것 하나는 이 칸을 누르면 되돌아와요.</color>";

        /// <summary>마우스를 올려 둔 가방 칸 번호 (Delete 로 버리기). 없으면 -1.</summary>
        public int HoverSlot => hoverSlot;
        public int PageNow => page;
        public int PageCount { get; private set; } = 1;
        public bool TrashShown => trash != null && trash.gameObject.activeInHierarchy;

        /// <summary>마우스를 올려 둔 아이템 (숫자 키로 퀵슬롯 등록).</summary>
        public string HoverId { get; private set; }

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;
        public ItemTab Tab => tab;

        public InventoryPanel(Hud owner)
        {
            hud = owner;
            var state = State;
            var p = UiKit.Panel("Inventory", hud.Root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10, 20), new Vector2(640, 486));
            panel = p.gameObject;
            title = UiKit.Label("Title", p.transform, "가방", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
            // 쪽 넘김 — 배낭을 메서 칸이 한 쪽(24)을 넘을 때만 보인다. 누르면 다음 쪽(끝에서 처음으로)
            var pg = UiKit.Button("Page", p.transform, "1/2쪽 ▶", NextPage, 15);
            ((RectTransform)pg.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -14), new Vector2(84, 34));
            pager = pg.gameObject;
            pagerText = pg.GetComponentInChildren<Text>();
            stats = UiKit.Label("Stats", p.transform, "", 15, TextAnchor.UpperRight);
            stats.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(380, 24));

            const float s = 58, gap = 6, gridX = 24, gridY = -106;

            // 탭 + 정렬 (손가락으로도 누르기 쉬운 높이 36)
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (t, name) = Tabs[i];
                var b = UiKit.Button("Tab_" + t, p.transform, name, () => SetTab(t), 16);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(gridX + i * 74, -58), new Vector2(70, 36));
                tabButtons.Add((t, b.GetComponent<Image>(), b.GetComponentInChildren<Text>()));
            }
            var sort = UiKit.Button("Sort", p.transform, "정렬", () => { State.Inventory.Sort(); hud.Toast("가방 정리", UiKit.Good); hud.RefreshAll(); }, 16);
            ((RectTransform)sort.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(gridX + 6 * (s + gap) - gap - 70, -58), new Vector2(70, 36));

            slots = new SlotView[Page];
            slotIndex = new int[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int view = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(gridX + (i % 6) * (s + gap), gridY - (i / 6) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () =>
                {
                    int idx = slotIndex[view];
                    var st = idx >= 0 ? State.Inventory.Slots[idx] : null;
                    if (st != null) hud.Report(State.Gear.Use(st.Id));
                };
                sv.OnHover = id => { ShowTooltip(id); hoverSlot = sv.Hovered ? slotIndex[view] : -1; };
                hud.AttachTip(sv);
                // 끌어다 놓기: 퀵슬롯 칸(먹을 것·무기만 받음) · 버리기 칸(아무거나)
                var drag = sv.gameObject.AddComponent<ItemDrag>();
                drag.Root = hud.Root;
                drag.Id = () => sv.ItemId;
                drag.BagIndex = () => slotIndex[view];
                slots[i] = sv;
            }
            empty = UiKit.Label("Empty", p.transform, "", 15, TextAnchor.MiddleCenter);
            empty.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(gridX, gridY - 70), new Vector2(6 * (s + gap) - gap, 40));
            empty.color = UiKit.Dim;

            // 오른쪽: 장비 4칸(2×2), 생산도구 칸(3줄씩)
            const float colX = 428;
            var eqLabel = UiKit.Label("EqTitle", p.transform, "장비 (누르면 벗기)", 15, TextAnchor.MiddleLeft, true);
            eqLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -58), new Vector2(190, 22));
            var kinds = new[] { (EquipSlot.Weapon, "무기"), (EquipSlot.Offhand, "방패"), (EquipSlot.Head, "머리"), (EquipSlot.Body, "몸") };
            for (int i = 0; i < kinds.Length; i++)
            {
                var (slot, cap) = kinds[i];
                var sv = SlotView.Create(p.transform, s, cap);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + (i % 2) * (s + gap), -84 - (i / 2) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => hud.Report(State.Gear.Unequip(slot));
                sv.OnHover = ShowTooltip;
                hud.AttachTip(sv);
                if (slot == EquipSlot.Weapon)
                {
                    // 들고 있는 무기도 퀵슬롯 칸으로 끌어 등록할 수 있게
                    var drag = sv.gameObject.AddComponent<ItemDrag>();
                    drag.Root = hud.Root;
                    drag.Id = () => sv.ItemId;
                    drag.CanDrag = id => QuickbarSystem.CanHold(State.Data.Item(id));
                }
                equipSlots[slot] = sv;
            }
            // 버리기 칸 (w20) — 장비 칸 오른쪽. 비어 있으면 '버리기' 글, 버린 것이 있으면 그 그림(흐리게)
            trash = SlotView.Create(p.transform, s, "버리기");
            ((RectTransform)trash.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + 2 * (s + gap), -84), new Vector2(s, s));
            trash.OnClick = () => hud.Report(State.Gear.RestoreTrash());
            trash.OnHover = _ => { HoverId = null; hoverSlot = -1; tooltip.text = trash.Hovered ? TrashHelp : ""; };
            // 칸 아래 한마디 — 버린 것이 들어 있으면 장비 칸처럼 보여서 무슨 칸인지 늘 적어 둔다
            trashNote = UiKit.Label("TrashNote", p.transform, "", 11, TextAnchor.UpperCenter);
            trashNote.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + 2 * (s + gap) - 8, -84 - s - 3), new Vector2(s + 16, 32));
            var bin = trash.gameObject.AddComponent<ItemDrag>();
            bin.Root = hud.Root;
            bin.Id = () => null;   // 이 칸 자체는 끌지 않는다
            bin.OnDropFrom = src =>
            {
                if (src.QuickIndex >= 0) State.Quick.Clear(src.QuickIndex);   // 퀵슬롯 칸을 끌어 오면 등록만 지움(바 밖에 놓은 것과 같음)
                else if (src.BagIndex == null) hud.Toast("끼고 있는 것은 벗은 뒤에 버려요", UiKit.Dim);
                else Discard(src.BagIndex());
            };
            var toolLabel = UiKit.Label("ToolTitle", p.transform, "생산도구 (캘 때 자동)", 15, TextAnchor.MiddleLeft, true);
            toolLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -222), new Vector2(200, 22));
            var tools = state.Data.ToolSlots;
            for (int i = 0; i < tools.Count; i++)
            {
                var def = tools[i];
                var sv = SlotView.Create(p.transform, s, def.Name);
                // 3칸씩 줄바꿈 — 칸이 늘어나도(새 도구 종류) 아래로 쌓인다
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + (i % 3) * (s + gap), -248 - (i / 3) * (s + gap)), new Vector2(s, s));
                var tool = def.Tool;
                sv.OnClick = () => hud.Report(State.Gear.UnequipTool(tool));
                sv.OnHover = ShowTooltip;
                hud.AttachTip(sv);
                toolSlots[tool] = sv;
            }
            // 아직 도구 아이템이 없는 칸(삽·낚싯대) 안내
            var missing = new List<string>();
            foreach (var def in tools) if (!State.Data.Items.Exists(d => d.Kind == ItemKind.Tool && d.Tool == def.Tool)) missing.Add(def.Name);
            if (missing.Count > 0)
            {
                soon = UiKit.Label("ToolSoon", p.transform, string.Join("·", missing) + ": 칸만 먼저 — 도구는 나중에", 12, TextAnchor.UpperLeft);
                soon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -248 - ((tools.Count + 2) / 3) * (s + gap) - 2), new Vector2(200, 20));
                soon.color = UiKit.Dim;
            }

            tooltip = UiKit.Label("Tooltip", p.transform, "", 15, TextAnchor.UpperLeft);
            tooltip.supportRichText = true;
            tooltip.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 14), new Vector2(592, 96));
            panel.SetActive(false);
        }

        Text soon;

        /// <summary>이 아이템이 보이는 칸 (가방 칸 먼저, 없으면 장비 칸) — 자동 시연이 끌기·마우스 올리기를 흉내 낼 때.</summary>
        public SlotView SlotOf(string id)
        {
            // 다른 쪽에 있으면 그 쪽으로 넘긴다
            var shown = State.Inventory.SlotsIn(tab);
            int at = shown.FindIndex(i => State.Inventory.Slots[i]?.Id == id);
            if (at >= 0 && at / Page != page) { page = at / Page; Refresh(); }
            foreach (var sv in slots) if (sv.gameObject.activeSelf && sv.ItemId == id) return sv;
            foreach (var sv in equipSlots.Values) if (sv.ItemId == id) return sv;
            return null;
        }

        public void SetOpen(bool on)
        {
            panel.SetActive(on);
            if (!on) { HoverId = null; hoverSlot = -1; hud.HideTip(); }
        }

        /// <summary>버리기 칸 (자동 시연이 끌어다 놓을 곳).</summary>
        public SlotView TrashSlot => trash;

        /// <summary>가방 칸 하나를 통째로 버린다 (끌어다 놓기·Delete).</summary>
        public void Discard(int bagIndex)
        {
            if (bagIndex < 0) return;
            hud.Report(State.Gear.Discard(bagIndex));
        }

        /// <summary>다음 쪽 (끝에서 처음으로).</summary>
        public void NextPage()
        {
            page = PageCount > 1 ? (page + 1) % PageCount : 0;
            hoverSlot = -1;
            Refresh();
        }

        /// <summary>PC = 화면 오른쪽 반. 터치 = 퀵슬롯 아래 가운데에 크게(칸 약 1cm 목표) — 아래 설명 줄 대신 길게 눌러 보기.</summary>
        public void Layout(bool touch)
        {
            var rt = (RectTransform)panel.transform;
            if (touch)
            {
                var size = new Vector2(640, 372);
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, Hud.TouchCenterY), size);
                rt.localScale = Vector3.one * hud.TouchPanelScale(size, 58);
            }
            else
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10, 20), new Vector2(640, 486));
                rt.localScale = Vector3.one;
            }
            tooltip.gameObject.SetActive(!touch);
            if (soon != null) soon.gameObject.SetActive(!touch);   // 터치 창은 낮아서 안내 글이 넘침
        }

        /// <summary>터치 모드 창 배율 (자동 시연 점검용).</summary>
        public float Scale => panel.transform.localScale.x;

        public void SetTab(ItemTab t)
        {
            tab = t;
            page = 0;
            Refresh();
        }

        void ShowTooltip(string id)
        {
            HoverId = id;
            tooltip.text = hud.DescribeItem(id) ?? "";
        }

        public void Refresh()
        {
            var state = State;
            var inv = state.Inventory;
            var shown = inv.SlotsIn(tab);
            PageCount = Mathf.Max(1, (shown.Count + Page - 1) / Page);
            page = Mathf.Clamp(page, 0, PageCount - 1);
            for (int i = 0; i < slots.Length; i++)
            {
                int at = page * Page + i;
                slotIndex[i] = at < shown.Count ? shown[at] : -1;
                var st = slotIndex[i] >= 0 ? inv.Slots[slotIndex[i]] : null;
                slots[i].Set(st?.Id, st?.Count ?? 0, state.Data);
                // 전체 탭의 마지막 쪽: 가방에 없는 칸은 숨긴다 (36칸이면 둘째 쪽에 12칸만)
                bool real = tab != ItemTab.All || at < shown.Count;
                if (slots[i].gameObject.activeSelf != real) slots[i].gameObject.SetActive(real);
            }
            if (pager.activeSelf != PageCount > 1) pager.SetActive(PageCount > 1);
            pagerText.text = $"{page + 1}/{PageCount}쪽 ▶";
            title.text = inv.Slots.Length > state.Data.Player.InventorySlots ? $"가방 {inv.Slots.Length}칸" : "가방";
            trash.Set(state.Trash?.Id, state.Trash?.Count ?? 0, state.Data);
            trash.SetDim(state.Trash != null);
            trashNote.text = state.Trash != null ? "버린 것\n누르면 되돌림" : "여기로 끌면\n버려요";
            trashNote.color = state.Trash != null ? UiKit.Gold : UiKit.Dim;
            empty.text = tab != ItemTab.All && shown.Count == 0 ? "이 탭에 넣을 물건이 없어요" : "";
            foreach (var (t, bg, label) in tabButtons)
            {
                bool on = t == tab;
                bg.color = on ? new Color(0.78f, 0.55f, 0.24f) : new Color(0.3f, 0.24f, 0.18f);
                label.color = on ? Color.white : UiKit.Dim;
            }
            foreach (var kv in equipSlots) kv.Value.Set(state.Equipped.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            foreach (var kv in toolSlots) kv.Value.Set(state.Tools.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            stats.text = $"<color=#FFD27A>점수 {state.Gear.Score}</color>  ·  공격 {state.Gear.AttackDamage}  ·  방어 {state.Gear.Armor}  ·  체력 {Mathf.CeilToInt(state.Hp)}/{state.MaxHp}";
        }
    }
}
