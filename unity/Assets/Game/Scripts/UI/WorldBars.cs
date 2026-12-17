using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>공룡 머리 위 체력 막대: 때리면 5초 보이고, 위치·체력은 Hud.BarSource 로 받는다.</summary>
    public sealed class WorldBars
    {
        readonly Hud hud;
        readonly RectTransform box;
        readonly Dictionary<object, (RectTransform bar, Image fill, Text name, float until)> bars = new Dictionary<object, (RectTransform, Image, Text, float)>();

        public WorldBars(Hud owner)
        {
            hud = owner;
            box = UiKit.Rect("Bars", hud.Root).Fill();
        }

        public void Show(object key, string name, Color? color = null, float width = 110)
        {
            if (!bars.TryGetValue(key, out var b))
            {
                var bg = UiKit.Panel("Bar", box, new Color(0, 0, 0, 0.6f), null).rectTransform;
                bg.sizeDelta = new Vector2(width, 12);
                var fill = UiKit.Panel("Fill", bg, color ?? new Color(0.9f, 0.3f, 0.25f), null);
                fill.rectTransform.Fill(2);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                var label = UiKit.Label("Name", bg, name, 13, TextAnchor.LowerCenter, true);
                label.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(200, 18));
                b = (bg, fill, label, 0);
            }
            b.until = Time.time + 5f;
            bars[key] = b;
        }

        public void Tick(Camera cam)
        {
            var dead = new List<object>();
            foreach (var kv in bars)
            {
                var (bar, fill, _, until) = kv.Value;
                var src = hud.BarSource?.Invoke(kv.Key);
                if (Time.time > until || src == null || !src.Value.alive || cam == null) { Object.Destroy(bar.gameObject); dead.Add(kv.Key); continue; }
                fill.fillAmount = src.Value.hp01;
                hud.PlaceOnScreen(bar, cam, src.Value.pos);
            }
            foreach (var k in dead) bars.Remove(k);
        }
    }
}
