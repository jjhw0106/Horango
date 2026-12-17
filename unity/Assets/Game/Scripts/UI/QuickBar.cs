using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 퀵슬롯 1~8 막대 (w13). PC = 아래 가운데, 터치 모드 = 위 가운데(아래는 조이스틱·버튼 자리).
    /// 칸 누르기 = 쓰기(먹을 것 먹기·무기 바꿔 들기), 가방 칸을 끌어다 놓기 = 등록, 칸끼리 끌기 = 맞바꾸기, 바 밖에 놓기 = 비우기.
    /// 0개가 된 칸은 흐리게 남고, 지금 손에 든 무기 칸은 밝은 테두리. 건축 모드에선 숨김(건축 막대 자리).
    /// </summary>
    public sealed class QuickBar
    {
        const float PcSlot = 54, TouchSlot = 70, Gap = 6;

        readonly Hud hud;
        readonly RectTransform box;
        readonly SlotView[] slots = new SlotView[QuickbarSystem.Size];
        readonly Text[] numbers = new Text[QuickbarSystem.Size];
        bool touch;

        GameState State => hud.State;

        public QuickBar(Hud owner)
        {
            hud = owner;
            box = UiKit.Rect("QuickBar", hud.Root);
            for (int i = 0; i < slots.Length; i++)
            {
                int k = i;
                var sv = SlotView.Create(box, PcSlot);
                sv.OnClick = () => hud.QuickUse?.Invoke(k);
                sv.OnHover = id => { };
                var drag = sv.gameObject.AddComponent<ItemDrag>();
                drag.Root = hud.Root;
                drag.QuickIndex = k;
                drag.Id = () => State.Quick.IdAt(k);
                drag.OnDropFrom = src =>
                {
                    if (src.QuickIndex >= 0) State.Quick.Swap(src.QuickIndex, k);
                    else hud.Report(State.Quick.Assign(k, src.DraggingId));
                };
                drag.OnDragOff = () => State.Quick.Clear(k);
                var num = UiKit.Label("Num", sv.transform, (i + 1).ToString(), 13, TextAnchor.UpperLeft, true);
                num.rectTransform.Fill(4);
                num.raycastTarget = false;
                slots[i] = sv;
                numbers[i] = num;
            }
            Layout(false);
            State.QuickbarChanged += Refresh;
            Refresh();
        }

        /// <summary>터치 모드면 위 가운데에 크게(손가락), 아니면 아래 가운데.</summary>
        public void Layout(bool touchMode)
        {
            touch = touchMode;
            float s = touchMode ? TouchSlot : PcSlot;
            float w = slots.Length * s + (slots.Length - 1) * Gap;
            if (touchMode) box.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(w, s));
            else box.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(w, s));
            for (int i = 0; i < slots.Length; i++)
            {
                var rt = (RectTransform)slots[i].transform;
                rt.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * (s + Gap), 0), new Vector2(s, s));
                numbers[i].fontSize = touchMode ? 15 : 13;
            }
        }

        public void Refresh()
        {
            var q = State.Quick;
            for (int i = 0; i < slots.Length; i++)
            {
                var id = q.IdAt(i);
                int n = q.CountAt(i);
                slots[i].Set(id, n, State.Data);
                slots[i].SetDim(id != null && n == 0);
                slots[i].SetSelected(q.IsHeld(i));
            }
        }

        public void Tick()
        {
            bool show = !(hud.QuickHidden?.Invoke() ?? false);
            if (box.gameObject.activeSelf != show) box.gameObject.SetActive(show);
        }

        /// <summary>i 번 칸 (자동 시연이 끌어 놓기를 흉내 낼 때).</summary>
        public SlotView Slot(int i) => slots[i];
    }
}
