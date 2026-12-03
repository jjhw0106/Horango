using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>떠오르는 숫자·글자: 세상 위치에서 1초쯤 위로 떠오르며 사라진다 (피해량·얻은 것).</summary>
    public sealed class FloatingTexts
    {
        readonly Hud hud;
        readonly RectTransform box;
        readonly List<(Text t, Vector3 pos, float born)> items = new List<(Text, Vector3, float)>();

        public FloatingTexts(Hud owner)
        {
            hud = owner;
            box = UiKit.Rect("Floats", hud.Root).Fill();
        }

        public void Add(Vector3 world, string text, Color color, int size)
        {
            var t = UiKit.Label("Float", box, text, size, TextAnchor.MiddleCenter, true);
            t.color = color;
            t.rectTransform.sizeDelta = new Vector2(300, 40);
            items.Add((t, world, Time.time));
        }

        public void Tick(Camera cam)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var (t, pos, born) = items[i];
                float age = Time.time - born;
                if (age > 1.1f || cam == null) { Object.Destroy(t.gameObject); items.RemoveAt(i); continue; }
                hud.PlaceOnScreen(t.rectTransform, cam, pos + Vector3.up * (age * 1.2f));
                var c = t.color; c.a = 1f - Mathf.Clamp01((age - 0.6f) / 0.5f); t.color = c;
            }
        }
    }
}
