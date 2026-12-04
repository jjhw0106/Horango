using Horango.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 떠다니는 가상 조이스틱: 왼쪽 아래 구역 아무 데나 엄지를 대면 그 자리에 받침이 생기고, 끄는 방향·거리가 이동이 된다.
    /// 손을 떼면 받침은 기본 자리로 돌아간다. 값은 <see cref="TouchInput.Stick"/>에 넣는다.
    /// 떼고 0.35초 안에 다시 대면(두 번 톡) 그 손을 뗄 때까지 달리기(<see cref="TouchInput.Running"/>).
    /// </summary>
    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public const float Radius = 120f;   // 받침 반지름 (캔버스 단위) — 끝까지 밀면 길이 1

        TouchInput input;
        RectTransform zone, baseRt, knob;
        Canvas canvas;
        Vector2 home, center;
        int pointer = int.MinValue;
        float lastUp = -10f;

        /// <summary>받침의 기본 자리 (구역 안 좌표).</summary>
        public Vector2 Home => home;
        public RectTransform Zone => zone;
        public bool Active => pointer != int.MinValue;

        /// <summary>화면 좌표 ↔ 캔버스 좌표 변환에 쓰는 카메라 (화면 위에 바로 그리는 캔버스면 null).</summary>
        public Camera EventCamera => canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        public void Setup(TouchInput touch, Vector2 homeCenter)
        {
            input = touch;
            zone = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            home = center = homeCenter;
            var img = gameObject.AddComponent<Image>();
            img.color = new Color(0, 0, 0, 0.001f);   // 보이지 않지만 터치는 받음
            img.raycastTarget = true;
            var b = UiKit.Panel("Base", zone, null, null);
            b.sprite = UiKit.Circle;
            b.type = Image.Type.Simple;
            b.color = new Color(1f, 0.95f, 0.85f, 0.18f);
            b.raycastTarget = false;
            baseRt = b.rectTransform;
            baseRt.anchorMin = baseRt.anchorMax = Vector2.zero;
            baseRt.pivot = new Vector2(0.5f, 0.5f);
            baseRt.sizeDelta = Vector2.one * Radius * 2;
            var k = UiKit.Panel("Knob", baseRt, null, null);
            k.sprite = UiKit.Circle;
            k.type = Image.Type.Simple;
            k.color = new Color(1f, 0.95f, 0.85f, 0.55f);
            k.raycastTarget = false;
            knob = k.rectTransform;
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.sizeDelta = Vector2.one * 100f;
            Place(home, Vector2.zero);
        }

        void Place(Vector2 c, Vector2 offset)
        {
            baseRt.anchoredPosition = c;
            knob.anchoredPosition = offset;
        }

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, EventCamera, out var p);
            return p - zone.rect.min;   // 구역 왼쪽 아래 기준
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Active) return;
            pointer = e.pointerId;
            input.Running = Time.unscaledTime - lastUp < 0.35f;
            var p = Local(e);
            // 받침이 화면 밖으로 나가지 않게
            center = new Vector2(Mathf.Max(p.x, Radius * 0.8f), Mathf.Max(p.y, Radius * 0.8f));
            Move(p);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            Move(Local(e));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            Release();
        }

        void Move(Vector2 p)
        {
            var d = Vector2.ClampMagnitude(p - center, Radius);
            Place(center, d);
            input.Stick = d / Radius;
        }

        public void Release()
        {
            if (pointer != int.MinValue) lastUp = Time.unscaledTime;
            pointer = int.MinValue;
            center = home;
            Place(home, Vector2.zero);
            if (input != null) { input.Stick = Vector2.zero; input.Running = false; }
        }

        void OnDisable() => Release();
    }
}
