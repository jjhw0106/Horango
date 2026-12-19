using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 미니맵 (보드 w18). 나를 가운데 두고 둘레 <see cref="Near"/>m 를 보여 준다 — 위가 북쪽(+Z, 카메라가 보는 쪽)이라 화면과 방향이 같다.
    /// PC = 오른쪽 위(조작 안내 아래), 터치 모드 = 왼쪽 위(체력 창 아래 — 오른쪽 위는 ☰·[닫기] 자리). 누르면 넓게(<see cref="Far"/>m) ↔ 가깝게.
    /// 바탕은 칸 지도(땅 종류·캘 것·건물)를 한 장 그림으로 구워 두고 내 위치만큼 밀어 보여 준다 — 건물이 생기거나 없어지면 다시 굽는다.
    /// 점: 빨강 = 먼저 덤비는 짐승, 주황 = 건드리면 덤비는 짐승, 연두 = 달아나는 짐승 (정예·우두머리는 크게), 하늘색 = 용병,
    /// 금색 마름모 = 화톳불, 파란 마름모 = 출정 문 (이 둘은 멀리 있어도 가장자리에 붙어 방향을 알려 준다).
    /// </summary>
    public sealed class MiniMap
    {
        public const float PcSize = 176, TouchSize = 150;
        public const float Near = 56f, Far = 112f;

        static readonly Color Frame = new Color(0.09f, 0.07f, 0.05f, 0.9f);
        static readonly Color Hostile = new Color(0.96f, 0.3f, 0.24f), Wary = new Color(1f, 0.66f, 0.24f), Timid = new Color(0.8f, 0.92f, 0.55f),
            Friend = new Color(0.45f, 0.85f, 1f), Home = new Color(1f, 0.82f, 0.4f), GateColor = new Color(0.45f, 0.62f, 1f);

        readonly Hud hud;
        readonly RectTransform box, window;
        readonly RawImage ground;
        readonly RectTransform arrow;
        readonly List<Image> dots = new List<Image>();
        Texture2D tex;
        bool dirty = true, shown = true, touch;
        float view = Near, size = PcSize;
        int used;

        GameState State => hud.State;

        /// <summary>지금 보이나 (자동 시연 확인용).</summary>
        public bool Visible => box.gameObject.activeSelf;
        /// <summary>지금 찍힌 점 수 — 짐승·용병·화톳불·문 (자동 시연 확인용).</summary>
        public int Dots => used;
        /// <summary>한 변에 보이는 거리(m).</summary>
        public float View => view;

        public MiniMap(Hud owner)
        {
            hud = owner;
            var bg = UiKit.Panel("MiniMap", hud.Root, Frame, null);
            box = bg.rectTransform;
            bg.raycastTarget = true;
            // Button 을 쓰지 않는다 — 누른 뒤 "선택된 단추"로 남아 Space(공격)가 눌러 대는 일이 없게, 누르기만 받는다
            bg.gameObject.AddComponent<Tap>().OnTap = ToggleZoom;
            window = UiKit.Rect("Window", box);
            window.Fill(4);
            window.gameObject.AddComponent<RectMask2D>();
            ground = new GameObject("Ground", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            ground.rectTransform.SetParent(window, false);
            ground.rectTransform.Fill();
            ground.raycastTarget = false;
            var north = UiKit.Label("N", box, "N", 12, TextAnchor.UpperCenter, true);
            north.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -5), new Vector2(20, 16));
            north.color = new Color(1, 1, 1, 0.8f);
            north.raycastTarget = false;
            // 나: 가운데 화살표 (보는 쪽으로 돈다) — 어두운 테두리 위에 흰 화살표
            arrow = UiKit.Rect("Me", window);
            arrow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18));
            var edge = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            edge.rectTransform.SetParent(arrow, false);
            edge.rectTransform.Fill(-2);
            edge.sprite = Arrow; edge.color = new Color(0, 0, 0, 0.85f); edge.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.rectTransform.SetParent(arrow, false);
            fill.rectTransform.Fill();
            fill.sprite = Arrow; fill.color = Color.white; fill.raycastTarget = false;

            State.BuildingAdded += _ => dirty = true;
            State.BuildingRemoved += _ => dirty = true;
            State.NodeChanged += _ => dirty = true;
            Layout(false);
        }

        /// <summary>PC = 오른쪽 위(조작 안내 두 줄·저장 알림 아래), 터치 모드 = 왼쪽 위(체력 창 아래).</summary>
        public void Layout(bool touchMode)
        {
            touch = touchMode;
            size = touchMode ? TouchSize : PcSize;
            if (touchMode) box.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -160), new Vector2(size, size));
            else box.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -84), new Vector2(size, size));
        }

        /// <summary>영상 찍기 등에서 숨기기.</summary>
        public void SetShown(bool on) => shown = on;

        public void ToggleZoom() => view = view == Near ? Far : Near;

        public void Tick()
        {
            // 터치 모드에서 창이 열리면 창이 화면을 거의 다 쓰므로 숨긴다
            bool show = shown && !(touch && hud.AnyPanelOpen);
            if (box.gameObject.activeSelf != show) box.gameObject.SetActive(show);
            if (!show) return;
            if (dirty || tex == null) Bake();

            var map = State.Map;
            var me = State.PlayerPos;
            ground.uvRect = new Rect((me.X - view / 2f) / map.Width, (me.Z - view / 2f) / map.Height, view / map.Width, view / map.Height);
            var f = State.PlayerFacing;
            arrow.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(f.X, f.Z) * Mathf.Rad2Deg);

            used = 0;
            foreach (var b in State.Buildings.Values)
            {
                if (b.Type == "campfire") Dot(b.Center, Home, 11, true, true);
                else if (b.Type == RegionSystem.Gate) Dot(b.Center, GateColor, 11, true, true);
            }
            foreach (var c in State.Creatures)
            {
                if (c.Dead) continue;
                var col = c.Def.Behavior == Behavior.Aggressive ? Hostile : c.Def.Behavior == Behavior.Defensive ? Wary : Timid;
                float s = c.Def.Rank == CreatureRank.Boss ? 13 : c.Def.Rank == CreatureRank.Elite ? 10 : c.Def.Behavior == Behavior.Flee ? 6 : 7;
                Dot(c.Pos, col, s, false, false);
            }
            foreach (var m in State.Mercs)
                if (m.Active) Dot(m.Pos, Friend, 7, false, false);
            for (int i = used; i < dots.Count; i++)
                if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
            arrow.SetAsLastSibling();
        }

        /// <summary>지도 위 한 점. keep = 창 밖이어도 가장자리에 붙여 보여 줌(흐리게), diamond = 마름모.</summary>
        void Dot(Vec2 world, Color color, float px, bool keep, bool diamond)
        {
            float inner = size - 8, k = inner / view;
            var p = new Vector2((world.X - State.PlayerPos.X) * k, (world.Z - State.PlayerPos.Z) * k);
            float lim = inner / 2f - px / 2f;
            bool outside = Mathf.Abs(p.x) > lim || Mathf.Abs(p.y) > lim;
            if (outside && !keep) return;
            if (outside)
            {
                float m = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
                p *= lim / m;
                color.a = 0.7f;
            }
            if (used == dots.Count)
            {
                var img = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.rectTransform.SetParent(window, false);
                img.raycastTarget = false;
                dots.Add(img);
            }
            var d = dots[used++];
            if (!d.gameObject.activeSelf) d.gameObject.SetActive(true);
            d.sprite = diamond ? UiKit.White : UiKit.Circle;
            d.color = color;
            var rt = d.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = diamond ? new Vector2(px * 0.75f, px * 0.75f) : new Vector2(px, px);
            rt.anchoredPosition = p;
            rt.localRotation = diamond ? Quaternion.Euler(0, 0, 45) : Quaternion.identity;
        }

        // ───────────────────────── 바탕 그림

        static Color GroundColor(Ground g, bool dungeon) => g switch
        {
            Ground.Water => dungeon ? new Color(0.05f, 0.045f, 0.07f) : new Color(0.2f, 0.42f, 0.6f),
            Ground.Sand => new Color(0.82f, 0.74f, 0.52f),
            Ground.Grass => new Color(0.44f, 0.63f, 0.31f),
            Ground.Forest => new Color(0.3f, 0.5f, 0.26f),
            Ground.Rock => new Color(0.55f, 0.53f, 0.5f),
            Ground.Ash => new Color(0.36f, 0.32f, 0.32f),
            _ => new Color(0.6f, 0.47f, 0.32f),
        };

        /// <summary>칸 지도 → 그림 한 장 (한 칸 = 한 점). 캘 것이 선 칸은 조금 어둡게, 건물 칸은 밝은 나무색.</summary>
        void Bake()
        {
            dirty = false;
            var map = State.Map;
            if (tex == null || tex.width != map.Width || tex.height != map.Height)
            {
                tex = new Texture2D(map.Width, map.Height, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                ground.texture = tex;
            }
            bool dungeon = State.Region.Dungeon;
            var px = new Color32[map.Width * map.Height];
            for (int z = 0; z < map.Height; z++)
            for (int x = 0; x < map.Width; x++)
            {
                int i = map.Index(x, z);
                var c = GroundColor(map.Ground[i], dungeon);
                int occ = map.Occupant[i];
                if (occ >= GameState.BuildingIdBase) c = new Color(0.86f, 0.74f, 0.52f);
                else if (occ != 0) c *= 0.78f;
                px[i] = new Color(c.r, c.g, c.b, 1f);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        sealed class Tap : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
        {
            public System.Action OnTap;
            public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => OnTap?.Invoke();
        }

        static Sprite arrowSprite;

        /// <summary>위를 가리키는 화살촉 (코드로 그림).</summary>
        static Sprite Arrow
        {
            get
            {
                if (arrowSprite != null) return arrowSprite;
                const int n = 48;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n;          // u: −0.5~0.5, v: 0(아래)~1(위)
                    float half = 0.42f * (1f - v);                                 // 위로 갈수록 좁아짐
                    float notch = 0.28f - Mathf.Abs(u) * 0.9f;                     // 아래 가운데를 파서 화살촉 꼴
                    float a = Mathf.Min((half - Mathf.Abs(u)) * n, (v - notch) * n);
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
                }
                t.SetPixels(px);
                t.Apply();
                arrowSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
                return arrowSprite;
            }
        }
    }
}
