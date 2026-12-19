using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 칸 끌어다 놓기 (퀵슬롯 등록 w13 · 버리기 w20): 가방 칸 → 퀵슬롯 칸이면 등록, 퀵슬롯 칸끼리면 맞바꾸기, 퀵슬롯 칸을 바 밖에 놓으면 비우기,
    /// 가방 칸 → 버리기 칸이면 버리기.
    /// 마우스·터치 둘 다 같은 이벤트(uGUI 끌기)라 휴대폰에서도 그대로 된다. 끄는 동안 아이콘 그림자가 손가락을 따라온다.
    /// 끌지 않고 누르기만 하면 칸의 원래 누르기(장착·먹기·쓰기)가 그대로 동작한다.
    /// </summary>
    public sealed class ItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        /// <summary>끌 아이템 id (null 이면 끌지 않음).</summary>
        public System.Func<string> Id;
        /// <summary>이 칸에 끌어 놓을 수 있는 아이템인가 (null 이면 아무거나).</summary>
        public System.Func<string, bool> CanDrag;
        /// <summary>퀵슬롯 칸이면 그 번호, 가방 칸이면 -1.</summary>
        public int QuickIndex = -1;
        /// <summary>가방 칸이면 지금 가리키는 가방 칸 번호 (버리기 칸이 씀). 가방 칸이 아니면 null.</summary>
        public System.Func<int> BagIndex;
        /// <summary>이 칸 위에 다른 칸을 놓았을 때 (퀵슬롯 칸만).</summary>
        public System.Action<ItemDrag> OnDropFrom;
        /// <summary>이 칸을 끌어 어디에도 못 놓았을 때 (퀵슬롯 칸 = 비우기).</summary>
        public System.Action OnDragOff;
        public RectTransform Root;

        static RectTransform ghost;
        static bool dropped;
        string dragging;

        public string DraggingId => dragging;

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = Id?.Invoke();
            if (dragging == null || (CanDrag != null && !CanDrag(dragging))) { dragging = null; e.pointerDrag = null; return; }
            dropped = false;
            if (ghost != null) Destroy(ghost.gameObject);
            var img = new GameObject("DragGhost", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ghost = img.rectTransform;
            ghost.SetParent(Root, false);
            ghost.SetAsLastSibling();
            ghost.sizeDelta = new Vector2(60, 60);
            img.raycastTarget = false;
            var sp = Icons.Get(dragging);
            if (sp != null) { img.sprite = sp; img.preserveAspect = true; img.color = new Color(1, 1, 1, 0.85f); }
            else img.color = new Color(1f, 0.82f, 0.4f, 0.6f);
            Move(e);
        }

        public void OnDrag(PointerEventData e) { if (dragging != null) Move(e); }

        void Move(PointerEventData e)
        {
            if (ghost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, e.position, e.pressEventCamera, out var local);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.anchoredPosition = local + new Vector2(0, 24);   // 손가락에 안 가리게 조금 위
        }

        public void OnDrop(PointerEventData e)
        {
            var src = e.pointerDrag != null ? e.pointerDrag.GetComponent<ItemDrag>() : null;
            if (src == null || src == this || src.dragging == null || OnDropFrom == null) return;
            dropped = true;
            OnDropFrom(src);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (dragging == null) return;
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            if (!dropped && QuickIndex >= 0) OnDragOff?.Invoke();
            dragging = null;
            dropped = false;
        }
    }
}
