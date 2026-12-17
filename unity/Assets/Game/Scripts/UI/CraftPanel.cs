using System.Collections.Generic;
using System.Linq;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 제작 창: 맨 위 '강화'(낀 무기·방어구·생산도구를 +1~+3, M6), 그 아래 레시피 목록(시설 순)·재료 보유량·만들기 버튼.
    /// 열려 있는 동안 0.3초마다 새로 그림(시설 거리).
    /// </summary>
    public sealed class CraftPanel
    {
        readonly Hud hud;
        readonly GameObject panel;
        readonly RectTransform list;
        readonly List<(RecipeDef r, Text inputs, Button button, Text tag)> rows = new List<(RecipeDef, Text, Button, Text)>();
        /// <summary>강화 줄: 칸 이름(무기·머리·몸·도끼·곡괭이)마다 하나.</summary>
        readonly List<(int index, SlotView icon, Text name, Text inputs, Button button, Text tag)> upRows = new List<(int, SlotView, Text, Text, Button, Text)>();
        Text baseLine;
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

            const float rowH = 66, headH = 34;
            float y = 0;
            Text Header(string text)
            {
                var h = UiKit.Label("Head", list, text, 16, TextAnchor.MiddleLeft, true);
                h.rectTransform.anchorMin = new Vector2(0, 1); h.rectTransform.anchorMax = new Vector2(1, 1); h.rectTransform.pivot = new Vector2(0.5f, 1);
                h.rectTransform.anchoredPosition = new Vector2(8, -y); h.rectTransform.sizeDelta = new Vector2(-16, headH);
                h.color = UiKit.Gold;
                y += headH;
                return h;
            }

            // ── 강화 (M6)
            baseLine = Header("강화");
            var targets = state.Upgrade.Targets();
            for (int t = 0; t < targets.Count; t++)
            {
                var row = UiKit.Panel("UpRow", list, new Color(1, 0.85f, 0.4f, t % 2 == 0 ? 0.06f : 0.03f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -y); row.sizeDelta = new Vector2(0, rowH - 4);
                var icon = SlotView.Create(row, 54);
                ((RectTransform)icon.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(54, 54));
                hud.AttachTip(icon);
                var name = UiKit.Label("Name", row, "", 17, TextAnchor.UpperLeft, true);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -8), new Vector2(300, 24));
                var tag = UiKit.Label("Tag", row, "", 13, TextAnchor.UpperRight);
                tag.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-104, -10), new Vector2(150, 20));
                var inputs = UiKit.Label("Inputs", row, "", 14, TextAnchor.UpperLeft);
                inputs.supportRichText = true;
                inputs.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -34), new Vector2(330, 24));
                int idx = t;
                var btn = UiKit.Button("Up", row, "강화", () =>
                {
                    var id = State.Upgrade.Targets()[idx].itemId;
                    if (id != null) { hud.Report(State.Upgrade.Upgrade(id), "upgrade"); hud.RefreshAll(); }
                }, 15);
                ((RectTransform)btn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(88, 52));
                upRows.Add((t, icon, name, inputs, btn, tag));
                y += rowH;
            }

            // ── 만들기
            Header("만들기");
            int i = 0;
            foreach (var r in state.Data.Recipes.OrderBy(StationOrder))
            {
                var row = UiKit.Panel("Row", list, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.02f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -y); row.sizeDelta = new Vector2(0, rowH - 4);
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
                var btn = UiKit.Button("Make", row, "만들기", () => hud.Report(State.Crafting.Craft(recipe), "craft"), 15);
                ((RectTransform)btn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(88, 52));
                rows.Add((r, inputs, btn, tag));
                i++;
                y += rowH;
            }
            list.sizeDelta = new Vector2(0, y);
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
            RefreshUpgrades();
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

        string Costs(IReadOnlyDictionary<string, int> needs)
        {
            var parts = new List<string>();
            foreach (var kv in needs)
            {
                int have = State.Inventory.Count(kv.Key);
                string col = have >= kv.Value ? "#A8E890" : "#FF9A8A";
                parts.Add($"{State.Data.NameOf(kv.Key)} <color={col}>{have}/{kv.Value}</color>");
            }
            return string.Join("  ", parts);
        }

        void RefreshUpgrades()
        {
            var state = State;
            baseLine.text = $"강화  <size=13><color=#C8BBA0>기지 {state.Base.Level}단계 · +1 작업대 · +2 돌 화로 · +3 뼈 모루 옆에서</color></size>";
            baseLine.supportRichText = true;
            var targets = state.Upgrade.Targets();
            foreach (var (index, icon, name, inputs, button, tag) in upRows)
            {
                var (label, id) = targets[index];
                icon.Set(id, id != null ? 1 : 0, state.Data);
                if (id == null)
                {
                    name.text = $"{label}: (비어 있음)";
                    inputs.text = "<color=#C8BBA0>끼운 장비를 강화해요</color>";
                    tag.text = "";
                    button.interactable = false;
                    continue;
                }
                var d = state.Data.Item(id);
                var step = state.Upgrade.NextStep(id);
                bool armor = d.Kind == ItemKind.Armor;
                int now = armor ? state.Upgrade.ArmorOf(d) : state.Upgrade.DamageOf(d);
                if (step == null)
                {
                    name.text = $"{label}: {state.Upgrade.DisplayName(id)}";
                    inputs.text = $"<color=#C8BBA0>최고 단계 · {(armor ? "방어" : "공격")} {now}</color>";
                    tag.text = "";
                    button.interactable = false;
                    continue;
                }
                int next = state.Upgrade.Boost(armor ? d.Armor : d.Damage, step.Level);
                int scoreUp = state.Gear.ScoreAt(d, step.Level) - state.Gear.ScoreOf(d);
                name.text = $"{label}: {state.Upgrade.DisplayName(id)} → +{step.Level}  <size=13><color=#A8E890>{(armor ? "방어" : "공격")} {now}→{next}{(scoreUp > 0 ? $" · 점수 +{scoreUp}" : "")}</color></size>";
                name.supportRichText = true;
                inputs.text = Costs(step.In);
                tag.text = step.Station != null ? state.Crafting.StationName(step.Station) : "어디서나";
                bool stationOk = step.Station == null || state.Crafting.NearestStation(step.Station, state.PlayerPos, state.Data.Player.StationRange) != null;
                tag.color = stationOk ? UiKit.Good : UiKit.Dim;
                button.interactable = state.Upgrade.CanUpgrade(id, out _);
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
