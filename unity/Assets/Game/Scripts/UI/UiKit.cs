using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 코드로 uGUI를 만드는 도구 모음 + 색. 안티그래비티 UI 그림(Resources/UI/ui_panel 등)이 있으면 그걸 쓰고, 없으면 단색 판.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0.14f, 0.11f, 0.08f, 0.88f);
        public static readonly Color SlotColor = new Color(0.25f, 0.2f, 0.15f, 0.9f);
        public static readonly Color SlotHover = new Color(0.4f, 0.32f, 0.22f, 0.95f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        public static readonly Color TextColor = new Color(0.98f, 0.94f, 0.86f);
        public static readonly Color Dim = new Color(0.7f, 0.65f, 0.55f);
        public static readonly Color Bad = new Color(1f, 0.5f, 0.42f);
        public static readonly Color Good = new Color(0.62f, 0.92f, 0.5f);

        static Font font, bold;
        public static Font Font => font != null ? font : font = LoadFont("Fonts/NanumGothic-Regular");
        public static Font Bold => bold != null ? bold : bold = LoadFont("Fonts/NanumGothic-Bold");

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static Sprite white;

        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var t = new Texture2D(4, 4);
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                t.SetPixels(px);
                t.Apply();
                white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
                return white;
            }
        }

        static Sprite circle;

        /// <summary>가장자리가 부드러운 흰 원 (터치 버튼·조이스틱용, 코드로 만듦).</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int n = 128;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[n * n];
                float r = n / 2f - 1f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Mathf.Sqrt((x + 0.5f - n / 2f) * (x + 0.5f - n / 2f) + (y + 0.5f - n / 2f) * (y + 0.5f - n / 2f));
                        px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d));
                    }
                t.SetPixels(px);
                t.Apply();
                circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
                return circle;
            }
        }

        /// <summary>Resources/UI/&lt;name&gt; 그림을 9조각 늘이기용으로 (없으면 null).</summary>
        public static Sprite UiSprite(string name, float border = 128)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("UI/" + name);
            if (tex != null)
            {
                float b = Mathf.Min(border, tex.width / 3f);
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            }
            sprites[name] = s;
            return s;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Fill(this RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color? color = null, string uiSprite = "ui_panel")
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            var sp = uiSprite != null ? UiSprite(uiSprite) : null;
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 4f;
                img.color = Color.white;
            }
            else
            {
                img.sprite = White;
                img.type = Image.Type.Sliced;
                img.color = color ?? PanelColor;
            }
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size = 18, TextAnchor align = TextAnchor.MiddleLeft, bool isBold = false)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = isBold ? Bold : Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = TextColor;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f);
            sh.effectDistance = new Vector2(1, -1);
            return t;
        }

        public static Button Button(string name, Transform parent, string text, System.Action onClick, int size = 16)
        {
            var img = Panel(name, parent, new Color(0.45f, 0.33f, 0.2f, 1f), "ui_button");
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.15f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            var label = Label("Text", img.transform, text, size, TextAnchor.MiddleCenter, true);
            label.rectTransform.Fill();
            return b;
        }
    }

    /// <summary>
    /// 아이템 그림. 아이콘(Resources/Icons/&lt;id&gt;, 원본은 conceptArt/ui/icons → tools/make_icons.py)이 있으면 그걸, 없으면 단계 색 원판에 이름 앞 글자.
    /// </summary>
    public static class Icons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string id)
        {
            if (id == null) return null;
            if (cache.TryGetValue(id, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Icons/" + id);
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
            cache[id] = s;
            return s;
        }

        public static Color TierColor(int tier) => tier switch
        {
            2 => new Color(0.32f, 0.62f, 0.66f),
            3 => new Color(0.86f, 0.45f, 0.18f),
            _ => new Color(0.55f, 0.45f, 0.32f),
        };

        public static Color KindColor(ItemKind k) => k switch
        {
            ItemKind.Food => new Color(0.75f, 0.38f, 0.32f),
            ItemKind.Tool => new Color(0.5f, 0.52f, 0.55f),
            ItemKind.Weapon => new Color(0.62f, 0.34f, 0.3f),
            ItemKind.Armor => new Color(0.38f, 0.48f, 0.62f),
            ItemKind.Building => new Color(0.5f, 0.42f, 0.28f),
            ItemKind.Ammo => new Color(0.6f, 0.5f, 0.3f),
            ItemKind.SkillStone => new Color(0.72f, 0.4f, 0.2f),
            ItemKind.Bag => new Color(0.55f, 0.4f, 0.26f),
            _ => new Color(0.46f, 0.52f, 0.34f),
        };
    }

    /// <summary>아이템 칸 하나 (그림 + 개수 + 클릭).</summary>
    public sealed class SlotView : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.IPointerClickHandler,
        UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        Image bg, icon, fallback;
        Text initials, count, caption;
        public string ItemId { get; private set; }
        /// <summary>마우스가 지금 이 칸 위에 있나 (OnHover 가 불릴 때 이미 바뀌어 있음 — 빈 칸은 들어옴·나감이 둘 다 null 이라 이걸로 가린다).</summary>
        public bool Hovered { get; private set; }
        public System.Action OnClick;
        public System.Action<string> OnHover;
        /// <summary>길게 누름(손가락·마우스 <see cref="LongPressSec"/>초, 끌지 않고) — 설명 띄우기. 그 누름은 클릭으로 치지 않는다.</summary>
        public System.Action<SlotView> OnLongPress;
        public System.Action OnLongRelease;
        public const float LongPressSec = 0.45f;
        UnityEngine.EventSystems.PointerEventData press;
        float pressAt;
        bool longFired;
        public RectTransform Rect => (RectTransform)transform;

        public static SlotView Create(Transform parent, float size, string caption = null)
        {
            var bg = UiKit.Panel("Slot", parent, UiKit.SlotColor, "ui_slot");
            bg.raycastTarget = true;
            bg.rectTransform.sizeDelta = new Vector2(size, size);
            var v = bg.gameObject.AddComponent<SlotView>();
            v.bg = bg;
            v.fallback = UiKit.Panel("Fallback", bg.transform, Color.gray, null);
            v.fallback.rectTransform.Fill(size * 0.14f);
            v.fallback.raycastTarget = false;
            v.initials = UiKit.Label("Initials", v.fallback.transform, "", Mathf.RoundToInt(size * 0.26f), TextAnchor.MiddleCenter, true);
            v.initials.rectTransform.Fill();
            v.icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            v.icon.rectTransform.SetParent(bg.transform, false);
            v.icon.rectTransform.Fill(size * 0.08f);
            v.icon.preserveAspect = true;
            v.icon.raycastTarget = false;
            v.count = UiKit.Label("Count", bg.transform, "", Mathf.RoundToInt(size * 0.24f), TextAnchor.LowerRight, true);
            v.count.rectTransform.Fill(size * 0.06f);
            if (caption != null)
            {
                v.caption = UiKit.Label("Caption", bg.transform, caption, 12, TextAnchor.MiddleCenter);
                v.caption.color = UiKit.Dim;
                v.caption.rectTransform.Fill();
            }
            v.Set(null, 0, null);
            return v;
        }

        public void Set(string id, int n, GameData data)
        {
            ItemId = id;
            var def = data?.Item(id);
            var sp = Icons.Get(id);
            icon.enabled = sp != null;
            icon.sprite = sp;
            fallback.enabled = id != null && sp == null;
            if (fallback.enabled && def != null)
            {
                fallback.color = Icons.KindColor(def.Kind);
                initials.text = def.Name.Length <= 2 ? def.Name : def.Name.Substring(0, 2);
            }
            else initials.text = "";
            count.text = n > 1 ? n.ToString() : "";
            if (caption != null) caption.enabled = id == null;
        }

        /// <summary>흐리게 (퀵슬롯에 등록했지만 가방에 0개).</summary>
        public void SetDim(bool on)
        {
            float a = on ? 0.35f : 1f;
            icon.color = new Color(1, 1, 1, a);
            var f = fallback.color;
            fallback.color = new Color(f.r, f.g, f.b, on ? 0.35f : 1f);
        }

        public void SetSelected(bool on)
        {
            var sp = UiKit.UiSprite(on ? "ui_slot_selected" : "ui_slot");
            if (sp != null) bg.sprite = sp;
            else bg.color = on ? new Color(0.6f, 0.46f, 0.2f, 0.95f) : UiKit.SlotColor;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { if (UiKit.UiSprite("ui_slot") == null) bg.color = UiKit.SlotHover; Hovered = true; OnHover?.Invoke(ItemId); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { if (UiKit.UiSprite("ui_slot") == null) bg.color = UiKit.SlotColor; Hovered = false; OnHover?.Invoke(null); }
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e)
        {
            if (longFired) { longFired = false; return; }   // 길게 눌러 설명을 본 것 — 쓰지 않음
            OnClick?.Invoke();
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { press = e; pressAt = Time.unscaledTime; longFired = false; }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e)
        {
            if (longFired) OnLongRelease?.Invoke();
            press = null;
        }

        void Update()
        {
            if (press == null || longFired || OnLongPress == null) return;
            if (press.dragging) { press = null; return; }   // 끌기(퀵슬롯 등록·목록 스크롤)면 설명 안 띄움
            if (Time.unscaledTime - pressAt < LongPressSec) return;
            longFired = true;
            OnLongPress(this);
        }

        void OnDisable()
        {
            if (longFired) OnLongRelease?.Invoke();
            press = null;
            longFired = false;
        }
    }
}
