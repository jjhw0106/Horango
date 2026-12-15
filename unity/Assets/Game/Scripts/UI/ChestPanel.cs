using Horango.Core;
using UnityEngine;

namespace Horango.UI
{
    /// <summary>상자 창: 왼쪽 가방(누르면 상자로), 오른쪽 보관 상자(누르면 가방으로), 모두 넣기 버튼(Q).</summary>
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
                hud.AttachTip(sv);
                invSlots[i] = sv;
            }
            chestSlots = new SlotView[12];
            for (int i = 0; i < chestSlots.Length; i++)
            {
                int idx = i;
                var sv = SlotView.Create(p.transform, s);
                ((RectTransform)sv.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448 + (i % 4) * (s + gap), -54 - (i / 4) * (s + gap)), new Vector2(s, s));
                sv.OnClick = () => { if (Target != null && idx < Target.Storage.Slots.Length) { Target.Storage.MoveSlotTo(idx, State.Inventory); hud.RefreshAll(); } };
                hud.AttachTip(sv);
                chestSlots[i] = sv;
            }
            // 모두 넣기: 장착 안 한 장비까지 가방 물건 전부 → 상자 (같은 종류는 합쳐짐). 터치에서도 버튼으로
            var all = UiKit.Button("DepositAll", p.transform, "모두 넣기  (Q)", DepositAll, 17);
            ((RectTransform)all.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448, -240), new Vector2(226, 44));
            var note = UiKit.Label("Note", p.transform, "끼고 있는 무기·방어구·생산도구는 그대로", 13, TextAnchor.UpperLeft);
            note.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(448, -290), new Vector2(300, 20));
            note.color = UiKit.Dim;
            panel.SetActive(false);
        }

        /// <summary>PC = 가운데 그대로. 터치 = 퀵슬롯 아래 가운데에 크게(칸 약 1cm 목표).</summary>
        public void Layout(bool touch)
        {
            var rt = (RectTransform)panel.transform;
            var size = new Vector2(760, 330);
            if (touch)
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, Hud.TouchCenterY), size);
                rt.localScale = Vector3.one * hud.TouchPanelScale(size, 52);
            }
            else
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), size);
                rt.localScale = Vector3.one;
            }
        }

        public void Open(Building b)
        {
            Target = b;
            panel.SetActive(true);
        }

        /// <summary>가방의 모든 물건을 열린 상자로 옮긴다.</summary>
        public void DepositAll()
        {
            if (Target == null) return;
            int moved = State.Inventory.MoveAllTo(Target.Storage);
            int left = 0;
            foreach (var s in State.Inventory.All()) left += s.Count;
            if (moved == 0 && left == 0) hud.Toast("가방이 비어 있어요", UiKit.Dim);
            else if (left > 0) hud.Toast($"{moved}개 넣음 — 상자가 가득 차서 {left}개는 남았어요", UiKit.Bad);
            else hud.Toast($"모두 넣음 ({moved}개)", UiKit.Good);
            hud.RefreshAll();
        }

        public void Close()
        {
            Target = null;
            panel.SetActive(false);
            hud.HideTip();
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
