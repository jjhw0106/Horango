using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 칸 줄 스크롤 (가방·상자 창의 가방 쪽): 보이는 칸은 그대로 두고 "맨 윗줄이 몇째 줄인가"만 바꾼다 — 한 줄씩 딱딱 넘어간다.
    /// 창 위에서 마우스 휠을 굴리거나, 칸 옆 스크롤 막대를 끌거나 누른다(터치도 같음).
    /// 칸을 끄는 동작은 퀵슬롯 등록·버리기가 쓰고 있어서, 칸을 밀어서 넘기지는 않는다.
    /// </summary>
    public sealed class RowScroll : MonoBehaviour, IScrollHandler
    {
        /// <summary>맨 윗줄 (0부터).</summary>
        public int Top { get; private set; }
        /// <summary>넘길 수 있는 마지막 윗줄 (0이면 스크롤할 것이 없음).</summary>
        public int Max { get; private set; }
        /// <summary>윗줄이 바뀌었을 때.</summary>
        public System.Action Changed;

        int total = 1, visible = 1;
        RectTransform track, thumb;
        float lastWheel;

        /// <summary>창(휠을 받을 곳)에 붙이고, 그 안의 주어진 자리에 스크롤 막대를 만든다. pos·size 는 창 왼쪽 위 기준.</summary>
        public static RowScroll Create(Transform panel, Vector2 pos, Vector2 size)
        {
            var scroll = panel.gameObject.AddComponent<RowScroll>();
            var bg = new GameObject("ScrollBar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(panel, false);
            bg.color = new Color(0.09f, 0.07f, 0.05f, 0.85f);
            bg.raycastPadding = new Vector4(-8, 0, -4, 0);   // 눌리는 폭은 보이는 것보다 넓게 (손가락) — 옆 칸 가장자리를 몇 픽셀 덮는다
            scroll.track = bg.rectTransform;
            scroll.track.Place(new Vector2(0, 1), new Vector2(0, 1), pos, size);
            bg.gameObject.AddComponent<Bar>().Owner = scroll;
            var th = new GameObject("Thumb", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            th.transform.SetParent(bg.transform, false);
            th.color = new Color(0.78f, 0.55f, 0.24f);
            th.raycastTarget = false;   // 누르기·끌기는 바닥(막대 전체)이 받는다
            scroll.thumb = th.rectTransform;
            scroll.Draw();
            return scroll;
        }

        /// <summary>전체 줄 수와 한 번에 보이는 줄 수를 알려 준다 (창을 새로 그릴 때마다).</summary>
        public void SetRows(int totalRows, int visibleRows)
        {
            total = Mathf.Max(1, totalRows);
            visible = Mathf.Max(1, visibleRows);
            Max = Mathf.Max(0, total - visible);
            Top = Mathf.Clamp(Top, 0, Max);
            Draw();
        }

        public void ScrollTo(int top)
        {
            top = Mathf.Clamp(top, 0, Max);
            if (top == Top) return;
            Top = top;
            Draw();
            Changed?.Invoke();
        }

        public void ScrollBy(int rows) => ScrollTo(Top + rows);

        /// <summary>그 줄이 보이게 (이미 보이면 그대로).</summary>
        public void Reveal(int row)
        {
            if (row < Top) ScrollTo(row);
            else if (row >= Top + visible) ScrollTo(row - visible + 1);
        }

        public bool BarShown => track != null && track.gameObject.activeSelf;
        /// <summary>스크롤 막대 (자동 시연이 누를 곳).</summary>
        public RectTransform BarRect => track;

        public void OnScroll(PointerEventData e)
        {
            if (Max == 0 || Mathf.Abs(e.scrollDelta.y) < 0.01f) return;
            // 터치패드는 한 번 미는 동안 신호가 수십 번 온다 — 너무 빨리 넘어가지 않게 간격을 둔다
            if (Time.unscaledTime - lastWheel < 0.04f) return;
            lastWheel = Time.unscaledTime;
            ScrollBy(e.scrollDelta.y < 0 ? 1 : -1);
        }

        /// <summary>막대 위의 화면 좌표를 윗줄로 바꿔 그리로 넘긴다 (손잡이 가운데가 그 자리에 오게).</summary>
        void Point(PointerEventData e)
        {
            if (Max == 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, e.pressEventCamera != null ? e.pressEventCamera : UiCamera, out var local)) return;
            float h = track.rect.height, th = h * visible / total;
            float fromTop = track.rect.yMax - local.y - th * 0.5f;
            ScrollTo(Mathf.RoundToInt(fromTop / Mathf.Max(1f, h - th) * Max));
        }

        /// <summary>이 창을 그리는 카메라 (화면에 바로 그리는 캔버스면 null).</summary>
        public Camera UiCamera
        {
            get
            {
                var canvas = track != null ? track.GetComponentInParent<Canvas>() : null;
                return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            }
        }

        void Draw()
        {
            if (track == null) return;
            bool show = Max > 0;
            if (track.gameObject.activeSelf != show) track.gameObject.SetActive(show);
            if (!show) return;
            float h = track.rect.height > 0 ? track.rect.height : track.sizeDelta.y;
            float th = h * visible / total;
            thumb.anchorMin = new Vector2(0, 1);
            thumb.anchorMax = new Vector2(1, 1);
            thumb.pivot = new Vector2(0.5f, 1);
            thumb.offsetMin = new Vector2(3, 0);
            thumb.offsetMax = new Vector2(-3, 0);
            thumb.sizeDelta = new Vector2(thumb.sizeDelta.x, th);
            thumb.anchoredPosition = new Vector2(0, -(h - th) * Top / Max);
        }

        /// <summary>스크롤 막대: 누르거나 끄는 자리로 넘긴다.</summary>
        sealed class Bar : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public RowScroll Owner;
            public void OnPointerDown(PointerEventData e) => Owner.Point(e);
            public void OnDrag(PointerEventData e) => Owner.Point(e);
        }
    }
}
