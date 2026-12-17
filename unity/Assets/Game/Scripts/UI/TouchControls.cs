using System.Collections.Generic;
using Horango.Input;
using UnityEngine;

namespace Horango.UI
{
    /// <summary>
    /// 터치 모드 화면 조작: 왼쪽 아래 떠다니는 조이스틱(두 번 톡 = 달리기), 오른쪽 아래 공격(큰 버튼)·캐기/열기·구르기 + 가방·제작·건축,
    /// 창이 열려 있으면 오른쪽 위 닫기. 건축 모드에서는 같은 버튼이 짓기·돌리기·◀▶·끝·철거로 바뀐다.
    /// 휴대폰 노치·둥근 모서리를 피하려고 안전 영역(Screen.safeArea) 안에 놓는다.
    /// 크기는 손가락 기준(터치 모드 캔버스 1360×765에서 약 100 = 휴대폰 1cm) — 작은 버튼도 104.
    /// </summary>
    public sealed class TouchControls
    {
        readonly GameObject root;
        readonly RectTransform safe;
        readonly TouchInput input;
        readonly TouchButton attack, interact, slotA, slotB, slotC, slotD, target, mercs, close, block;
        readonly List<TouchButton> buttons = new List<TouchButton>();
        Rect lastSafe;
        Vector2Int lastScreen;

        public readonly TouchStick Stick;

        /// <summary>건축 모드인가 (GameApp이 정해 줌).</summary>
        public System.Func<bool> Building = () => false;
        /// <summary>방패를 들었으면 [타겟] 자리를 [막기]로 (M9).</summary>
        public System.Func<bool> CanBlock;

        public bool Visible => root.activeSelf;

        public TouchControls(RectTransform hudRoot, TouchInput touch)
        {
            input = touch;
            safe = UiKit.Rect("Touch", hudRoot);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            root = safe.gameObject;

            // 왼쪽 아래: 조이스틱 구역 (여기 아무 데나 엄지를 대면 됨)
            var zone = UiKit.Rect("StickZone", safe).Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(560, 440));
            Stick = zone.gameObject.AddComponent<TouchStick>();
            Stick.Setup(touch, new Vector2(200, 175));

            // 오른쪽 아래: 공격을 가운데로 둥글게
            var br = new Vector2(1, 0);
            attack = Add(br, new Vector2(-150, 150), 180, 28);
            interact = Add(br, new Vector2(-350, 150), 130, 19);
            slotA = Add(br, new Vector2(-291, 291), 104, 18);
            slotB = Add(br, new Vector2(-185, 347), 104, 18);
            slotC = Add(br, new Vector2(-65, 331), 104, 18);
            slotD = Add(br, new Vector2(-520, 110), 104, 18);
            // 공격 위: 타겟 (누를 때마다 다음 적, 마지막 다음은 끔)
            target = Add(br, new Vector2(-70, 458), 96, 17);
            mercs = Add(br, new Vector2(-180, 458), 96, 17);
            // 방패를 들었을 때만: 막기 (누르는 동안)
            block = Add(br, new Vector2(-425, 290), 110, 19);
            // 오른쪽 위: 닫기 (창이 열렸을 때)
            close = Add(new Vector2(1, 1), new Vector2(-70, -70), 96, 18);
            close.Set(GameAction.Cancel, "닫기");
            root.SetActive(false);
        }

        TouchButton Add(Vector2 anchor, Vector2 pos, float size, int font)
        {
            var b = TouchButton.Create(safe, input, size, font);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            buttons.Add(b);
            return b;
        }

        public void SetVisible(bool on)
        {
            root.SetActive(on);
            if (!on) input.ReleaseAll();
        }

        /// <summary>지금 이 행동을 하는 보이는 버튼 (자동 시연용).</summary>
        public TouchButton ButtonFor(GameAction a) => buttons.Find(b => b.isActiveAndEnabled && b.Action == a);

        /// <summary>매 프레임: 안전 영역 맞추기, 상황에 맞게 버튼 바꾸기.</summary>
        public void Tick(bool panelOpen)
        {
            if (!root.activeSelf) return;
            FitSafeArea();
            bool building = Building();
            if (building)
            {
                attack.Set(GameAction.Attack, "짓기");
                interact.Set(GameAction.BuildRotate, "돌리기");
                slotA.Set(GameAction.BuildPrev, "<size=30>◀</size>");
                slotB.Set(GameAction.BuildNext, "<size=30>▶</size>");
                slotC.Set(GameAction.Build, "끝");
                slotD.Set(GameAction.Demolish, "철거");
                Show(target, false);
                Show(mercs, false);
            }
            else
            {
                attack.Set(GameAction.Attack, "공격");
                interact.Set(GameAction.Interact, "캐기\n열기");
                slotA.Set(GameAction.Inventory, "가방");
                slotB.Set(GameAction.Craft, "제작");
                slotC.Set(GameAction.Build, "건축");
                slotD.Set(GameAction.Roll, "구르기");
                target.Set(GameAction.Target, "타겟");
                block.Set(GameAction.Block, "막기");
                mercs.Set(GameAction.Mercs, "용병");
                Show(target, true);
                Show(mercs, true);
            }
            Show(close, panelOpen && !building);
            // 창이 열려 있으면 창 뒤에 비치는 오른쪽 버튼은 숨김 (조이스틱·닫기만)
            bool actions = !panelOpen || building;
            foreach (var b in new[] { attack, interact, slotA, slotB, slotC, slotD }) Show(b, actions);
            Show(block, actions && !building && CanBlock != null && CanBlock());
            if (!actions) { Show(target, false); Show(mercs, false); }
        }

        static void Show(TouchButton b, bool on) { if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on); }

        void FitSafeArea()
        {
            var sa = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (sa == lastSafe && size == lastScreen) return;
            lastSafe = sa;
            lastScreen = size;
            if (size.x <= 0 || size.y <= 0) return;
            safe.anchorMin = new Vector2(sa.xMin / size.x, sa.yMin / size.y);
            safe.anchorMax = new Vector2(sa.xMax / size.x, sa.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }
    }
}
