using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>알림: 왼쪽에 한 줄씩 쌓였다가 3초쯤 뒤 사라지는 글 (최대 8줄).</summary>
    public sealed class Toasts
    {
        readonly RectTransform box;
        readonly List<(Text t, float until)> items = new List<(Text, float)>();

        public Toasts(RectTransform root)
        {
            box = UiKit.Rect("Toasts", root).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, -40), new Vector2(420, 300));
        }

        /// <summary>터치 모드: 왼쪽 아래 조이스틱을 피해 위로 올림.</summary>
        public void SetLift(float y) => box.anchoredPosition = new Vector2(24, -40 + y);

        public void Add(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            var t = UiKit.Label("Toast", box, text, 18, TextAnchor.MiddleLeft, true);
            t.color = color;
            t.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(420, 26));
            items.Add((t, Time.time + 3.2f));
            if (items.Count > 8) { Object.Destroy(items[0].t.gameObject); items.RemoveAt(0); }
        }

        public void Tick()
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var (t, until) = items[i];
                if (Time.time > until) { Object.Destroy(t.gameObject); items.RemoveAt(i); continue; }
                float a = Mathf.Clamp01((until - Time.time) / 0.6f);
                var c = t.color; c.a = a; t.color = c;
            }
            for (int i = 0; i < items.Count; i++)
            {
                var rt = items[i].t.rectTransform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0, (items.Count - 1 - i) * 28), Time.deltaTime * 12);
            }
        }
    }
}
