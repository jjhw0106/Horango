using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 지역 창 (M8): 마을 출정 문·사냥터 화톳불 앞에서 E. 지역마다 한 줄 — 이름·권장 점수(내 점수와 비교)·사는 짐승·나는 재료·열림 조건, [떠나기]/[돌아가기].
    /// 권장 점수는 보여 주기만 하고 막지 않는다. 열리지 않은 지역(우두머리를 아직 못 잡음)만 막는다.
    /// </summary>
    public sealed class RegionPanel
    {
        const float RowH = 142;
        readonly Hud hud;
        readonly GameObject panel;
        readonly Text head;
        readonly List<Row> rows = new List<Row>();

        sealed class Row
        {
            public RegionDef R;
            public Text Title, Info, Beasts, Loot;
            public Button Go;
            public Text GoLabel;
        }

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;

        public RegionPanel(Hud owner)
        {
            hud = owner;
            var p = UiKit.Panel("Regions", hud.Root, new Color(0.13f, 0.1f, 0.08f, 0.97f));
            p.raycastTarget = true;
            panel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "출정", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(160, 32));
            head = UiKit.Label("Head", p.transform, "", 13, TextAnchor.UpperRight);
            head.supportRichText = true;
            head.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(440, 40));
            float y = 62;
            int i = 0;
            foreach (var r in State.Data.Regions)
            {
                var row = UiKit.Panel("Row", p.transform, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.025f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -y); row.sizeDelta = new Vector2(-32, RowH - 6);
                var x = new Row { R = r };
                x.Title = L(row, 18, new Vector2(12, -8), new Vector2(440, 26), true);
                x.Info = L(row, 13, new Vector2(12, -36), new Vector2(450, 38));
                x.Beasts = L(row, 13, new Vector2(12, -78), new Vector2(450, 34));
                x.Loot = L(row, 13, new Vector2(12, -114), new Vector2(450, 20));
                var id = r.Id;
                x.Go = UiKit.Button("Go", row, "떠나기", () => hud.Travel?.Invoke(id), 15);
                ((RectTransform)x.Go.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -30), new Vector2(112, 48));
                x.GoLabel = x.Go.GetComponentInChildren<Text>();
                rows.Add(x);
                y += RowH;
                i++;
            }
            Layout(false);
            panel.SetActive(false);
        }

        static Text L(RectTransform row, int size, Vector2 pos, Vector2 box, bool bold = false)
        {
            var t = UiKit.Label("T", row, "", size, TextAnchor.UpperLeft, bold);
            t.supportRichText = true;
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), pos, box);
            return t;
        }

        public void Show(bool on) { panel.SetActive(on); if (on) Refresh(); }
        public void SetOpen(bool on) => panel.SetActive(on);

        public void Layout(bool touch)
        {
            var rt = (RectTransform)panel.transform;
            float h = 62 + rows.Count * RowH + 12;
            if (touch)
            {
                float k = hud.TouchPanelScale(new Vector2(600, h), 44);
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, Hud.TouchCenterY), new Vector2(600, h));
                rt.localScale = Vector3.one * k;
            }
            else
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(600, h));
                rt.localScale = Vector3.one;
            }
        }

        string Names(IEnumerable<string> ids, bool creatures)
        {
            var parts = new List<string>();
            foreach (var id in ids) parts.Add(creatures ? State.Data.Creature(id)?.Name ?? id : State.Data.NameOf(id));
            return string.Join(" · ", parts);
        }

        public void Refresh()
        {
            var s = State;
            int mine = s.Gear.Score;
            head.text = $"내 장비 점수 <color=#FFD27A>{mine}</color>\n<color=#C8BBA0>권장 점수는 참고용 — 우두머리를 잡으면 다음 지역이 열려요</color>";
            foreach (var x in rows)
            {
                var r = x.R;
                bool here = r.Id == s.Region.Id;
                bool open = s.Regions.Unlocked(r);
                string where = (r.Dungeon ? "  <size=13><color=#9FD8C8>던전</color></size>" : "") + (here ? "  <size=13><color=#A8E890>지금 여기</color></size>" : "");
                string score = r.IsVillage ? "" : $"  <size=14><color={(mine >= r.Score ? "#A8E890" : "#FF9A8A")}>권장 {r.Score}</color></size>";
                x.Title.text = $"{r.Name}{score}{where}";
                var species = s.Regions.Species(r);
                var bosses = species.FindAll(sp => s.Data.Creature(sp)?.Rank != CreatureRank.Normal);
                string bossText = bosses.Count == 0 ? "" : "  우두머리: " + string.Join(" · ", bosses.ConvertAll(b => (s.Bosses.Contains(b) ? "<color=#A8E890>✔ " : "<color=#FFD27A>") + (s.Data.Creature(b)?.Name ?? b) + "</color>"));
                string lockText = open ? "" : $"  <size=13><color=#FF9A8A>잠김 — {s.Data.Creature(r.Unlock)?.Name ?? r.Unlock} 처치 필요</color></size>";
                x.Title.text += lockText;
                x.Info.text = $"<color=#C8BBA0>{r.Desc}</color>";
                x.Beasts.text = $"짐승: {Names(species.FindAll(sp => !bosses.Contains(sp)), true)}{bossText}";
                x.Loot.text = "재료: " + Names(r.Loot, false);
                x.GoLabel.text = here ? "여기" : r.IsVillage ? "돌아가기" : "떠나기";
                x.Go.interactable = s.Regions.CanTravel(r.Id, out _);
            }
        }
    }
}
