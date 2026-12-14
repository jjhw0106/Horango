using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 가방 창: 탭(전체·장비·재료·식량) + 정렬, 칸 24개(누르면 장착·끼우기·먹기),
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
        readonly Text stats, tooltip, empty;
        ItemTab tab = ItemTab.All;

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
            var title = UiKit.Label("Title", p.transform, "가방", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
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

            slots = new SlotView[state.Inventory.Slots.Length];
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
                sv.OnHover = ShowTooltip;
                // 끌어다 퀵슬롯 칸에 놓기 (먹을 것·무기만)
                var drag = sv.gameObject.AddComponent<ItemDrag>();
                drag.Root = hud.Root;
                drag.Id = () => sv.ItemId;
                drag.CanDrag = id => QuickbarSystem.CanHold(State.Data.Item(id));
                slots[i] = sv;
            }
            empty = UiKit.Label("Empty", p.transform, "", 15, TextAnchor.MiddleCenter);
            empty.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(gridX, gridY - 70), new Vector2(6 * (s + gap) - gap, 40));
            empty.color = UiKit.Dim;

            // 오른쪽: 장비 3칸, 생산도구 칸
            const float colX = 428;
            var eqLabel = UiKit.Label("EqTitle", p.transform, "장비 (누르면 벗기)", 15, TextAnchor.MiddleLeft, true);
            eqLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -58), new Vector2(190, 22));
            var kinds = new[] { (EquipSlot.Weapon, "무기"), (EquipSlot.Head, "머리"), (EquipSlot.Body, "몸") };
            for (int i = 0; i < kinds.Length; i++)
            {
                var (slot, cap) = kinds[i];
                var sv = SlotView.Create(p.transform, s, cap);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + i * (s + gap), -84), new Vector2(s, s));
                sv.OnClick = () => hud.Report(State.Gear.Unequip(slot));
                sv.OnHover = ShowTooltip;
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
            var toolLabel = UiKit.Label("ToolTitle", p.transform, "생산도구 (캘 때 자동)", 15, TextAnchor.MiddleLeft, true);
            toolLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -158), new Vector2(200, 22));
            var tools = state.Data.ToolSlots;
            for (int i = 0; i < tools.Count; i++)
            {
                var def = tools[i];
                var sv = SlotView.Create(p.transform, s, def.Name);
                // 2칸씩 줄바꿈 — 칸이 늘어나도(새 도구 종류) 아래로 쌓인다
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX + (i % 2) * (s + gap), -184 - (i / 2) * (s + gap)), new Vector2(s, s));
                var tool = def.Tool;
                sv.OnClick = () => hud.Report(State.Gear.UnequipTool(tool));
                sv.OnHover = ShowTooltip;
                toolSlots[tool] = sv;
            }
            // 아직 도구 아이템이 없는 칸(삽·낚싯대) 안내
            var missing = new List<string>();
            foreach (var def in tools) if (!State.Data.Items.Exists(d => d.Kind == ItemKind.Tool && d.Tool == def.Tool)) missing.Add(def.Name);
            if (missing.Count > 0)
            {
                var soon = UiKit.Label("ToolSoon", p.transform, string.Join("·", missing) + ": 칸만 먼저 — 도구는 나중에", 12, TextAnchor.UpperLeft);
                soon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(colX, -184 - ((tools.Count + 1) / 2) * (s + gap) - 2), new Vector2(200, 20));
                soon.color = UiKit.Dim;
            }

            tooltip = UiKit.Label("Tooltip", p.transform, "", 15, TextAnchor.UpperLeft);
            tooltip.supportRichText = true;
            tooltip.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 14), new Vector2(592, 96));
            panel.SetActive(false);
        }

        /// <summary>이 아이템이 보이는 칸 (가방 칸 먼저, 없으면 장비 칸) — 자동 시연이 끌기·마우스 올리기를 흉내 낼 때.</summary>
        public SlotView SlotOf(string id)
        {
            foreach (var sv in slots) if (sv.ItemId == id) return sv;
            foreach (var sv in equipSlots.Values) if (sv.ItemId == id) return sv;
            return null;
        }

        public void SetOpen(bool on)
        {
            panel.SetActive(on);
            if (!on) HoverId = null;
        }

        public void SetTab(ItemTab t)
        {
            tab = t;
            Refresh();
        }

        void ShowTooltip(string id)
        {
            HoverId = id;
            var d = State.Data.Item(id);
            if (d == null) { tooltip.text = ""; return; }
            var parts = new List<string>();
            if (d.Kind == ItemKind.Tool)
            {
                parts.Add($"공격 {d.Damage}");
                string what = d.Tool == ToolType.Axe ? "나무" : d.Tool == ToolType.Pick ? "바위" : State.Data.ToolName(d.Tool) + " 대상";
                parts.Add($"{what}에 {State.Gear.ToolDamage(d)} (×{State.Data.Player.ToolBonus:0.#})");
            }
            else if (d.Damage > 0) parts.Add($"공격 {d.Damage}");
            if (d.Range > 0) parts.Add($"사거리 {d.Range:0.0}m");
            if (d.Armor > 0) parts.Add($"방어 {d.Armor}");
            if (d.Heal > 0) parts.Add($"회복 {d.Heal}");
            if (d.Speed != 1f) parts.Add($"속도 ×{d.Speed:0.##}");
            if (!string.IsNullOrEmpty(d.Ammo)) parts.Add($"{State.Data.NameOf(d.Ammo)} 1개/발");
            if (d.Mana > 0) parts.Add($"마나 {d.Mana}/발");
            if (d.Cooldown > 0) parts.Add($"쿨타임 {d.Cooldown:0.0#}초");
            string action = d.Heal > 0 ? "누르면 먹기"
                : d.Kind == ItemKind.Tool ? "누르면 생산도구 칸에 끼우기"
                : d.Slot != EquipSlot.None ? "누르면 장착"
                : d.Kind == ItemKind.Building ? "B 키로 짓기" : "";
            if (QuickbarSystem.CanHold(d)) action += (action.Length > 0 ? " · " : "") + "퀵슬롯: 끌어다 놓기 / 숫자 키";
            tooltip.text = $"<b>{d.Name}</b>  <color=#C8BBA0>{d.Tier}단계</color>\n{string.Join(" · ", parts)}\n<color=#C8BBA0>{d.Desc}</color>  <color=#FFD27A>{action}</color>";
        }

        public void Refresh()
        {
            var state = State;
            var inv = state.Inventory;
            var shown = inv.SlotsIn(tab);
            for (int i = 0; i < slots.Length; i++)
            {
                slotIndex[i] = i < shown.Count ? shown[i] : -1;
                var st = slotIndex[i] >= 0 ? inv.Slots[slotIndex[i]] : null;
                slots[i].Set(st?.Id, st?.Count ?? 0, state.Data);
            }
            empty.text = tab != ItemTab.All && shown.Count == 0 ? "이 탭에 넣을 물건이 없어요" : "";
            foreach (var (t, bg, label) in tabButtons)
            {
                bool on = t == tab;
                bg.color = on ? new Color(0.78f, 0.55f, 0.24f) : new Color(0.3f, 0.24f, 0.18f);
                label.color = on ? Color.white : UiKit.Dim;
            }
            foreach (var kv in equipSlots) kv.Value.Set(state.Equipped.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            foreach (var kv in toolSlots) kv.Value.Set(state.Tools.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            stats.text = $"공격 {state.Gear.AttackDamage}  ·  방어 {state.Gear.Armor}  ·  체력 {Mathf.CeilToInt(state.Hp)}/{state.MaxHp}";
        }
    }
}
