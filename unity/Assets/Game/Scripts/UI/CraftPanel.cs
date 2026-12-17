using System.Collections.Generic;
using System.Linq;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>제작 창: 레시피 목록(시설 순), 재료 보유량, 만들기 버튼. 열려 있는 동안 0.3초마다 새로 그림(시설 거리).</summary>
    public sealed class CraftPanel
    {
        readonly Hud hud;
        readonly GameObject panel;
        readonly RectTransform list;
        readonly List<(RecipeDef r, Text inputs, Button button, Text tag)> rows = new List<(RecipeDef, Text, Button, Text)>();
        float refreshIn;

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;

        public CraftPanel(Hud owner)
        {
            hud = owner;
            var state = State;
            var p = UiKit.Panel("Craft", hud.Root);
            p.raycastTarget = true;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 20), new Vector2(560, 640));
            panel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "제작", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(200, 32));
            var hint = UiKit.Label("Hint", p.transform, "작업대·화로·모루 가까이에 서면 더 많은 것을 만들 수 있어요", 13, TextAnchor.UpperRight);
            hint.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -28), new Vector2(330, 20));
            hint.color = UiKit.Dim;

            var view = UiKit.Rect("View", p.transform);
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(16, 16); view.offsetMax = new Vector2(-16, -60);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30;
            var bgImg = view.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0, 0, 0, 0.001f);
            list = UiKit.Rect("List", view);
            list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1);
            scroll.content = list;

            const float rowH = 66;
            int i = 0;
            foreach (var r in state.Data.Recipes.OrderBy(StationOrder))
            {
                var row = UiKit.Panel("Row", list, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.02f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -i * rowH); row.sizeDelta = new Vector2(0, rowH - 4);
                var icon = SlotView.Create(row, 54);
                ((RectTransform)icon.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(54, 54));
                icon.Set(r.Out, r.Count, state.Data);
                var recipe = r;
                icon.OnHover = id => { };
                hud.AttachTip(icon);
                var name = UiKit.Label("Name", row, state.Data.NameOf(r.Out) + (r.Count > 1 ? $" ×{r.Count}" : ""), 17, TextAnchor.UpperLeft, true);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -8), new Vector2(250, 24));
                var tag = UiKit.Label("Tag", row, r.Station != null ? state.Crafting.StationName(r.Station) : "어디서나", 13, TextAnchor.UpperRight);
                tag.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-104, -10), new Vector2(150, 20));
                var inputs = UiKit.Label("Inputs", row, "", 14, TextAnchor.UpperLeft);
                inputs.supportRichText = true;
                inputs.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -34), new Vector2(330, 24));
                var btn = UiKit.Button("Make", row, "만들기", () => hud.Report(State.Crafting.Craft(recipe)), 15);
                ((RectTransform)btn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(88, 52));
                rows.Add((r, inputs, btn, tag));
                i++;
            }
            list.sizeDelta = new Vector2(0, i * rowH);
            panel.SetActive(false);
        }

        static int StationOrder(RecipeDef r) => r.Station switch { null => 0, "campfire" => 1, "workbench" => 2, "forge" => 3, "anvil" => 4, _ => 5 };

        /// <summary>열기·닫기 (열 때 바로 새로 그림).</summary>
        public void Show(bool on) { panel.SetActive(on); refreshIn = 0; if (!on) hud.HideTip(); }

        /// <summary>그냥 켜고 끄기 (다른 창을 열 때 닫기용).</summary>
        public void SetOpen(bool on) { panel.SetActive(on); if (!on) hud.HideTip(); }

        /// <summary>PC = 화면 왼쪽 반. 터치 = 퀵슬롯 아래 가운데에 크게, 세로는 남은 높이를 다 씀(목록은 손가락으로 끌어 넘김).</summary>
        public void Layout(bool touch)
        {
            var rt = (RectTransform)panel.transform;
            if (touch)
            {
                float k = hud.TouchPanelScale(new Vector2(560, 300), 54);
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, Hud.TouchCenterY), new Vector2(560, hud.TouchPanelHeight(k)));
                rt.localScale = Vector3.one * k;
            }
            else
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 20), new Vector2(560, 640));
                rt.localScale = Vector3.one;
            }
        }

        public void Refresh()
        {
            var state = State;
            foreach (var (r, inputs, button, tag) in rows)
            {
                var parts = new List<string>();
                foreach (var kv in r.In)
                {
                    int have = state.Inventory.Count(kv.Key);
                    string col = have >= kv.Value ? "#A8E890" : "#FF9A8A";
                    parts.Add($"{state.Data.NameOf(kv.Key)} <color={col}>{have}/{kv.Value}</color>");
                }
                inputs.text = string.Join("  ", parts);
                bool can = state.Crafting.CanCraft(r, out _);
                button.interactable = can;
                bool stationOk = r.Station == null || state.Crafting.NearestStation(r.Station, state.PlayerPos, state.Data.Player.StationRange) != null;
                tag.color = stationOk ? UiKit.Good : UiKit.Dim;
            }
        }

        /// <summary>열려 있으면 0.3초마다 새로 그림 (시설에서 멀어지거나 가까워질 때).</summary>
        public void Tick()
        {
            if (!panel.activeSelf) return;
            refreshIn -= Time.deltaTime;
            if (refreshIn <= 0) { refreshIn = 0.3f; Refresh(); }
        }
    }
}
