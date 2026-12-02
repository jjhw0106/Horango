using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>가방 창: 칸 24개(누르면 장착·먹기), 장비 3칸(누르면 벗기), 능력치, 설명.</summary>
    public sealed class InventoryPanel
    {
        readonly Hud hud;
        readonly GameObject panel;
        readonly SlotView[] slots;
        readonly Dictionary<EquipSlot, SlotView> equipSlots = new Dictionary<EquipSlot, SlotView>();
        readonly Text stats, tooltip;

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;

        public InventoryPanel(Hud owner)
        {
            hud = owner;
            var state = State;
            var p = UiKit.Panel("Inventory", hud.Root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10, 20), new Vector2(560, 470));
            panel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "가방", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
            stats = UiKit.Label("Stats", p.transform, "", 15, TextAnchor.UpperRight);
            stats.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(330, 24));

            const float s = 58, gap = 6;
            slots = new SlotView[state.Inventory.Slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + (i % 6) * (s + gap), -64 - (i / 6) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { var st = State.Inventory.Slots[idx]; if (st != null) hud.Report(State.Gear.Use(st.Id)); };
                sv.OnHover = ShowTooltip;
                slots[i] = sv;
            }
            var eqLabel = UiKit.Label("EqTitle", p.transform, "장비", 16, TextAnchor.MiddleCenter, true);
            eqLabel.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -58), new Vector2(110, 22));
            var kinds = new[] { (EquipSlot.Weapon, "무기"), (EquipSlot.Head, "머리"), (EquipSlot.Body, "몸") };
            for (int i = 0; i < kinds.Length; i++)
            {
                var (slot, cap) = kinds[i];
                var sv = SlotView.Create(p.transform, 70, cap);
                ((RectTransform)sv.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -86 - i * 80), new Vector2(70, 70));
                sv.OnClick = () => hud.Report(State.Gear.Unequip(slot));
                sv.OnHover = ShowTooltip;
                equipSlots[slot] = sv;
            }
            tooltip = UiKit.Label("Tooltip", p.transform, "", 15, TextAnchor.UpperLeft);
            tooltip.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 16), new Vector2(510, 96));
            panel.SetActive(false);
        }

        public void SetOpen(bool on) => panel.SetActive(on);

        void ShowTooltip(string id)
        {
            var d = State.Data.Item(id);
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

        public void Refresh()
        {
            var state = State;
            var inv = state.Inventory;
            for (int i = 0; i < slots.Length; i++) { var s = inv.Slots[i]; slots[i].Set(s?.Id, s?.Count ?? 0, state.Data); }
            foreach (var kv in equipSlots) kv.Value.Set(state.Equipped.TryGetValue(kv.Key, out var id) ? id : null, 1, state.Data);
            stats.text = $"공격 {state.Gear.AttackDamage}  ·  방어 {state.Gear.Armor}  ·  체력 {Mathf.CeilToInt(state.Hp)}/{state.MaxHp}";
        }
    }
}
