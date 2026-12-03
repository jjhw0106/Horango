using Horango.Core;
using UnityEngine;

namespace Horango.UI
{
    /// <summary>상자 창: 왼쪽 가방(누르면 상자로), 오른쪽 보관 상자(누르면 가방으로).</summary>
    public sealed class ChestPanel
    {
        readonly Hud hud;
        readonly GameObject panel;
        readonly SlotView[] invSlots, chestSlots;

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;
        public Building Target { get; private set; }

        public ChestPanel(Hud owner)
        {
            hud = owner;
            var p = UiKit.Panel("Chest", hud.Root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(760, 330));
            panel = p.gameObject;
            var t1 = UiKit.Label("T1", p.transform, "가방 (누르면 상자로)", 18, TextAnchor.UpperLeft, true);
            t1.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -16), new Vector2(330, 26));
            var t2 = UiKit.Label("T2", p.transform, "보관 상자 (누르면 가방으로)", 18, TextAnchor.UpperLeft, true);
            t2.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448, -16), new Vector2(300, 26));
            const float s = 52, gap = 6;
            invSlots = new SlotView[State.Inventory.Slots.Length];
            for (int i = 0; i < invSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + (i % 6) * (s + gap), -54 - (i / 6) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { if (Target != null) { State.Inventory.MoveSlotTo(idx, Target.Storage); hud.RefreshAll(); } };
                invSlots[i] = sv;
            }
            chestSlots = new SlotView[12];
            for (int i = 0; i < chestSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448 + (i % 4) * (s + gap), -54 - (i / 4) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { if (Target != null && idx < Target.Storage.Slots.Length) { Target.Storage.MoveSlotTo(idx, State.Inventory); hud.RefreshAll(); } };
                chestSlots[i] = sv;
            }
            panel.SetActive(false);
        }

        public void Open(Building b)
        {
            Target = b;
            panel.SetActive(true);
        }

        public void Close()
        {
            Target = null;
            panel.SetActive(false);
        }

        public void Refresh()
        {
            var inv = State.Inventory;
            for (int i = 0; i < invSlots.Length; i++) { var s = inv.Slots[i]; invSlots[i].Set(s?.Id, s?.Count ?? 0, State.Data); }
            for (int i = 0; i < chestSlots.Length; i++)
            {
                var s = i < Target.Storage.Slots.Length ? Target.Storage.Slots[i] : null;
                chestSlots[i].Set(s?.Id, s?.Count ?? 0, State.Data);
            }
        }
    }
}
