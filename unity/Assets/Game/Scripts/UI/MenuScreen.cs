using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 메뉴 조작을 장치에서 직접 읽는다 (타이틀·일시정지·설정). 메뉴가 떠 있는 동안 게임 입력(<c>InputReader</c>)은 막혀 있어서 따로 읽는다.
    ///   위·아래: 방향키·W/S·패드 십자키·왼쪽 스틱   좌·우(값 바꾸기): 방향키·A/D·십자키·스틱
    ///   고르기: Enter·Space·패드 남쪽   뒤로: Esc·패드 동쪽   메뉴 닫기: 패드 Start
    /// </summary>
    public static class MenuNav
    {
        static Keyboard Kb => Keyboard.current;
        static Gamepad Pad => Gamepad.current;
        static bool K(Key k) => Kb != null && Kb[k].wasPressedThisFrame;
        static bool H(Key k) => Kb != null && Kb[k].isPressed;

        public static int Vertical
        {
            get
            {
                int v = 0;
                if (K(Key.UpArrow) || K(Key.W)) v--;
                if (K(Key.DownArrow) || K(Key.S)) v++;
                if (Pad != null)
                {
                    if (Pad.dpad.up.wasPressedThisFrame || Pad.leftStick.up.wasPressedThisFrame) v--;
                    if (Pad.dpad.down.wasPressedThisFrame || Pad.leftStick.down.wasPressedThisFrame) v++;
                }
                return Math.Sign(v);
            }
        }

        public static int Horizontal
        {
            get
            {
                int h = 0;
                if (K(Key.LeftArrow) || K(Key.A)) h--;
                if (K(Key.RightArrow) || K(Key.D)) h++;
                if (Pad != null)
                {
                    if (Pad.dpad.left.wasPressedThisFrame || Pad.leftStick.left.wasPressedThisFrame) h--;
                    if (Pad.dpad.right.wasPressedThisFrame || Pad.leftStick.right.wasPressedThisFrame) h++;
                }
                return Math.Sign(h);
            }
        }

        public static bool Submit => K(Key.Enter) || K(Key.NumpadEnter) || K(Key.Space) || (Pad != null && Pad.buttonSouth.wasPressedThisFrame);
        public static bool Back => K(Key.Escape) || (Pad != null && Pad.buttonEast.wasPressedThisFrame);
        public static bool Menu => Pad != null && Pad.startButton.wasPressedThisFrame;

        /// <summary>메뉴를 닫은 키를 아직 누르고 있나 — 뗄 때까지 게임 입력을 막아, 닫자마자 공격(Space)·타겟 취소(Esc)가 나가지 않게.</summary>
        public static bool AnyHeld =>
            H(Key.Enter) || H(Key.NumpadEnter) || H(Key.Space) || H(Key.Escape)
            || (Pad != null && (Pad.buttonSouth.isPressed || Pad.buttonEast.isPressed || Pad.startButton.isPressed));
    }

    /// <summary>메뉴 한 줄: 단추(고르면 실행)이거나 값 줄(◀ 값 ▶).</summary>
    public sealed class MenuItem
    {
        public string Id;
        public Func<string> Label;
        /// <summary>값 줄일 때: 지금 값 글자.</summary>
        public Func<string> Value;
        /// <summary>값 줄일 때: 0~1 막대 (음량). 없으면 null.</summary>
        public Func<float> Bar;
        public Action Submit;
        /// <summary>값 줄일 때: 한 칸 내리기(-1)·올리기(+1).</summary>
        public Action<int> Adjust;

        internal Image Bg;
        internal Text LabelText, ValueText;
        internal RectTransform BarFill;
        public Button Button { get; internal set; }
        public Button Prev { get; internal set; }
        public Button Next { get; internal set; }
        public RectTransform Rect => (RectTransform)Bg.transform;
    }

    /// <summary>마우스를 올리면 그 줄을 고른다.</summary>
    sealed class MenuHover : MonoBehaviour, IPointerEnterHandler
    {
        public Action OnEnter;
        public void OnPointerEnter(PointerEventData e) => OnEnter?.Invoke();
    }

    /// <summary>
    /// 메뉴 화면 한 장 (타이틀·일시정지·설정·조작 안내·확인): 제목 아래로 줄을 쌓고, 한 줄을 골라(키보드·패드·마우스 올리기) 실행한다.
    /// 터치 모드면 줄·화살표를 손가락 크기(80 = 약 0.8cm)로 만들고, 화면(안전 영역)에 안 들어가면 통째로 줄인다.
    /// </summary>
    public sealed class MenuScreen
    {
        static readonly Color RowColor = new Color(0.27f, 0.21f, 0.15f, 0.96f), SelectedColor = new Color(0.6f, 0.43f, 0.19f, 1f),
            ArrowColor = new Color(0.42f, 0.32f, 0.21f, 1f), BarBack = new Color(0.1f, 0.08f, 0.06f, 0.9f), BarFront = new Color(0.86f, 0.66f, 0.3f, 0.95f);

        public readonly GameObject Go;
        public readonly RectTransform Card;
        public readonly List<MenuItem> Items = new List<MenuItem>();
        public readonly bool Touch;
        public readonly float Width;
        /// <summary>줄 높이·줄 사이·글자 크기·가장자리 여백·화살표 너비 (터치면 손가락 크기).</summary>
        public readonly float Row, Gap, Pad, Arrow;
        public readonly int Font;
        /// <summary>뒤로 (Esc·패드 동쪽). null 이면 갈 곳 없음.</summary>
        public Action Back;
        /// <summary>화면(안전 영역) 안에서 창 가운데가 놓일 자리 (0~1). 기본은 한가운데.</summary>
        public Vector2 Anchor = new Vector2(0.5f, 0.5f);
        public int Index { get; private set; }
        public MenuItem Selected => Index >= 0 && Index < Items.Count ? Items[Index] : null;

        float y;          // 위에서부터 쌓아 온 높이
        float headTop;    // 제목 줄의 위치 (터치에서 [돌아가기]를 제목 줄 왼쪽에 놓을 때)

        public MenuScreen(string name, RectTransform parent, float width, bool touch, bool panel)
        {
            Touch = touch;
            Width = width;
            Row = touch ? 80 : 48;
            Gap = touch ? 8 : 6;
            Pad = touch ? 24 : 26;
            Arrow = touch ? 80 : 46;
            Font = touch ? 25 : 20;
            if (panel)
            {
                var bg = UiKit.Panel(name, parent, new Color(0.13f, 0.1f, 0.08f, 0.97f));
                bg.raycastTarget = true;
                Card = bg.rectTransform;
            }
            else Card = UiKit.Rect(name, parent);
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(0.5f, 0.5f);
            Go = Card.gameObject;
            y = Pad;
        }

        RectTransform PlaceRow(RectTransform rt, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(Pad, -y);
            rt.sizeDelta = new Vector2(Width - Pad * 2, height);
            y += height;
            return rt;
        }

        /// <summary>글 한 덩이 (제목·설명).</summary>
        public Text AddText(string text, int size, float height, Color? color = null, bool bold = false, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UiKit.Label("Text", Card, text, size, align, bold);
            if (color.HasValue) t.color = color.Value;
            t.supportRichText = true;
            PlaceRow(t.rectTransform, height);
            return t;
        }

        /// <summary>화면 제목. 터치에서는 줄 높이만큼 잡아 왼쪽에 [돌아가기]를 놓을 수 있게 한다.</summary>
        public Text AddHeading(string text)
        {
            headTop = y;
            var t = AddText(text, Touch ? 32 : 28, Touch ? Row : 44, UiKit.Gold, true);
            y += Touch ? 10 : 12;
            return t;
        }

        public void AddSpace(float h) => y += h;

        MenuItem NewItem(string id, Func<string> label, float height)
        {
            var item = new MenuItem { Id = id, Label = label };
            int index = Items.Count;
            var b = UiKit.Button("Item_" + id, Card, "", () => { Select(index); Submit(); }, Font);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            item.Button = b;
            item.Bg = b.GetComponent<Image>();
            item.Bg.color = RowColor;
            item.LabelText = b.GetComponentInChildren<Text>();
            b.gameObject.AddComponent<MenuHover>().OnEnter = () => Select(index);
            PlaceRow(item.Rect, height);
            y += Gap;
            Items.Add(item);
            return item;
        }

        /// <summary>단추 한 줄.</summary>
        public MenuItem AddButton(string id, string label, Action submit) => AddButton(id, () => label, submit);

        public MenuItem AddButton(string id, Func<string> label, Action submit)
        {
            var item = NewItem(id, label, Row);
            item.Submit = submit;
            return item;
        }

        /// <summary>
        /// [돌아가기] 단추. PC는 맨 아래 한 줄, 터치는 제목 줄 왼쪽(세로 자리를 아껴 줄을 줄이지 않으려고) — 고르는 순서는 어느 쪽이든 맨 끝.
        /// </summary>
        public MenuItem AddBack(Action back, string label = "돌아가기")
        {
            Back = back;
            if (!Touch) return AddButton("back", label, back);
            float keep = y;
            var item = AddButton("back", "← " + label, back);
            item.Rect.anchoredPosition = new Vector2(Pad, -headTop);
            item.Rect.sizeDelta = new Vector2(196, Row);
            y = keep;
            return item;
        }

        /// <summary>값 줄: 이름 | ◀ 값 ▶. 줄을 고르고 Enter(또는 줄을 누름) = 다음 값, 좌·우 = 이전·다음.</summary>
        public MenuItem AddOption(string id, string label, Func<string> value, Action<int> adjust, Func<float> bar = null)
        {
            var item = NewItem(id, () => label, Row);
            item.Value = value;
            item.Adjust = adjust;
            item.Bar = bar;
            item.Submit = () => adjust(+1);
            float w = Width - Pad * 2, inset = Touch ? 0 : 5;
            float right = Mathf.Round(w * 0.58f);   // 오른쪽 덩이(◀ 값 ▶) 너비
            item.LabelText.alignment = TextAnchor.MiddleLeft;
            item.LabelText.rectTransform.anchorMin = Vector2.zero;
            item.LabelText.rectTransform.anchorMax = Vector2.one;
            item.LabelText.rectTransform.offsetMin = new Vector2(Touch ? 18 : 16, 0);
            item.LabelText.rectTransform.offsetMax = new Vector2(-right, 0);
            item.LabelText.horizontalOverflow = HorizontalWrapMode.Overflow;

            int index = Items.Count - 1;
            Button ArrowButton(string name, string glyph, int dir, float x)
            {
                var b = UiKit.Button(name, item.Rect, glyph, () => { Select(index); Adjust(dir); }, Touch ? 26 : 18);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.GetComponent<Image>().color = ArrowColor;
                ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(Arrow, Row - inset * 2));
                return b;
            }
            item.Prev = ArrowButton("Prev", "◀", -1, -(right - Arrow));
            item.Next = ArrowButton("Next", "▶", +1, -inset);
            float mid = right - Arrow * 2 - inset - 12;   // 두 화살표 사이
            var holder = UiKit.Rect("Value", item.Rect).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-(Arrow + inset + 6), 0), new Vector2(mid, Row - (Touch ? 28 : 16)));
            if (bar != null)
            {
                var back = UiKit.Panel("Bar", holder, BarBack, null);
                back.rectTransform.Fill();
                var fill = UiKit.Panel("Fill", back.transform, BarFront, null);
                item.BarFill = fill.rectTransform;
                item.BarFill.anchorMin = Vector2.zero;
                item.BarFill.anchorMax = new Vector2(0, 1);
                item.BarFill.offsetMin = new Vector2(2, 2);
                item.BarFill.offsetMax = new Vector2(-2, -2);
            }
            item.ValueText = UiKit.Label("Text", holder, "", Font, TextAnchor.MiddleCenter, true);
            item.ValueText.rectTransform.Fill();
            item.ValueText.horizontalOverflow = HorizontalWrapMode.Overflow;
            return item;
        }

        /// <summary>줄을 다 넣은 뒤: 창 크기를 정한다.</summary>
        public MenuScreen Finish()
        {
            Card.sizeDelta = new Vector2(Width, y - Gap + Pad);
            Refresh();
            return this;
        }

        /// <summary>쓸 수 있는 자리(안전 영역, 캔버스 단위)에 안 들어가면 통째로 줄인다.</summary>
        public void Fit(Vector2 avail)
        {
            var size = Card.sizeDelta;
            if (Card.anchorMin != Anchor) Card.anchorMin = Card.anchorMax = Anchor;
            float k = Mathf.Min(1f, Mathf.Min(avail.x * 0.96f / Mathf.Max(1, size.x), avail.y * 0.96f / Mathf.Max(1, size.y)));
            if (!Mathf.Approximately(Card.localScale.x, k)) Card.localScale = Vector3.one * k;
        }

        /// <summary>지금 화면에서 줄 하나의 높이 (캔버스 단위 — 손가락 크기 점검용).</summary>
        public float RowUnits => Row * Card.localScale.x;

        public MenuItem Find(string id) => Items.Find(i => i.Id == id);

        public void Select(int index)
        {
            if (index < 0 || index >= Items.Count || index == Index) return;
            Index = index;
            Refresh();
        }

        public void Select(string id)
        {
            int i = Items.FindIndex(x => x.Id == id);
            if (i >= 0) Select(i);
        }

        /// <summary>위(-1)·아래(+1) 줄로 — 끝에서 처음으로 돈다.</summary>
        public void Move(int dir)
        {
            if (Items.Count == 0) return;
            Index = ((Index + Math.Sign(dir)) % Items.Count + Items.Count) % Items.Count;
            Refresh();
        }

        public void Submit()
        {
            var item = Selected;
            if (item?.Submit == null) return;
            Fx.Sfx.Play("click");
            item.Submit();
            Refresh();
        }

        public void Adjust(int dir)
        {
            var item = Selected;
            if (item?.Adjust == null) return;
            item.Adjust(dir);
            Fx.Sfx.Play("click");
            Refresh();
        }

        /// <summary>글자·막대·고른 줄 표시를 지금 값으로.</summary>
        public void Refresh()
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                if (it.Bg == null) continue;
                bool on = i == Index;
                it.Bg.color = on ? SelectedColor : RowColor;
                it.LabelText.text = it.Label != null ? it.Label() : "";
                it.LabelText.color = on ? Color.white : UiKit.TextColor;
                if (it.ValueText != null && it.Value != null) it.ValueText.text = it.Value();
                if (it.BarFill != null && it.Bar != null)
                {
                    float v = Mathf.Clamp01(it.Bar());
                    it.BarFill.anchorMax = new Vector2(v, 1);
                    it.BarFill.gameObject.SetActive(v > 0.02f);
                }
            }
        }
    }
}
