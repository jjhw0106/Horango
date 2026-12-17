using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 용병 창 (C3, M 키·터치 [용병]): 용병마다 한 줄 — 상태·점수·스킬, [고용] 또는 [같이 다니기/숙소로], [무기 ↑]·[갑옷 ↑] 과 비용.
    /// 고용·등급 올리기는 용병 숙소 가까이에서. 열려 있는 동안 0.3초마다 새로 그림.
    /// </summary>
    public sealed class MercPanel
    {
        readonly Hud hud;
        readonly GameObject panel;
        readonly Text head;
        readonly List<Row> rows = new List<Row>();
        float refreshIn;

        sealed class Row
        {
            public MercState M;
            public Text Title, Info, Skills, WeaponCost, ArmorCost;
            public Button Main, Weapon, Armor;
            public Text MainLabel;
        }

        GameState State => hud.State;
        public bool IsOpen => panel.activeSelf;

        public MercPanel(Hud owner)
        {
            hud = owner;
            var p = UiKit.Panel("Mercs", hud.Root);
            p.raycastTarget = true;
            panel = p.gameObject;
            var title = UiKit.Label("Title", p.transform, "용병", 24, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(120, 32));
            head = UiKit.Label("Head", p.transform, "", 13, TextAnchor.UpperRight);
            head.supportRichText = true;
            head.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(440, 40));

            const float rowH = 150;
            float y = 62;
            int i = 0;
            foreach (var m in State.Mercs)
            {
                var row = UiKit.Panel("Row", p.transform, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.025f), null).rectTransform;
                row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -y); row.sizeDelta = new Vector2(-32, rowH - 6);
                var r = new Row { M = m };
                r.Title = L(row, 18, new Vector2(12, -8), new Vector2(420, 26), true);
                r.Info = L(row, 13, new Vector2(12, -36), new Vector2(430, 20));
                r.Skills = L(row, 13, new Vector2(12, -58), new Vector2(430, 20));
                r.WeaponCost = L(row, 13, new Vector2(12, -84), new Vector2(430, 22));
                r.ArmorCost = L(row, 13, new Vector2(12, -110), new Vector2(430, 22));
                var id = m.Def.Id;
                r.Main = UiKit.Button("Main", row, "고용", () => MainAction(id), 15);
                ((RectTransform)r.Main.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(112, 44));
                r.MainLabel = r.Main.GetComponentInChildren<Text>();
                r.Weapon = UiKit.Button("Weapon", row, "무기 ↑", () => { hud.Report(State.Merc.Upgrade(id, true), "upgrade"); Refresh(); }, 15);
                ((RectTransform)r.Weapon.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -76), new Vector2(112, 30));
                r.Armor = UiKit.Button("Armor", row, "갑옷 ↑", () => { hud.Report(State.Merc.Upgrade(id, false), "upgrade"); Refresh(); }, 15);
                ((RectTransform)r.Armor.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -108), new Vector2(112, 30));
                rows.Add(r);
                y += rowH;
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

        void MainAction(string id)
        {
            var m = State.Merc.Get(id);
            var r = !m.Hired ? State.Merc.Hire(id) : State.Merc.SetFollowing(id, !m.Following);
            hud.Report(r, m.Hired ? "click" : "craft");
            Refresh();
        }

        public void Show(bool on) { panel.SetActive(on); refreshIn = 0; }
        public void SetOpen(bool on) => panel.SetActive(on);

        public void Layout(bool touch)
        {
            var rt = (RectTransform)panel.transform;
            float h = 62 + rows.Count * 150 + 12;
            if (touch)
            {
                float k = hud.TouchPanelScale(new Vector2(600, h), 44);
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, Hud.TouchCenterY), new Vector2(600, h));
                rt.localScale = Vector3.one * k;
            }
            else
            {
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 20), new Vector2(600, h));
                rt.localScale = Vector3.one;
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

        static string Role(MercRole r) => r == MercRole.Melee ? "근접" : r == MercRole.Ranged ? "원거리" : "치유";

        public void Refresh()
        {
            var s = State;
            var sys = s.Merc;
            string lodge = !sys.HasLodge ? $"<color=#FF9A8A>{s.Data.NameOf("merc_lodge")}가 없어요 — 작업대에서 만들어 B로 지어요</color>"
                : sys.LodgeNear ? $"<color=#A8E890>{s.Data.NameOf("merc_lodge")} 옆 — 고용·등급 올리기 가능</color>"
                : $"<color=#C8BBA0>고용·등급 올리기는 {s.Data.NameOf("merc_lodge")} 옆에서</color>";
            head.text = $"같이 다님 {sys.FollowingCount}/{sys.Slots}명 (기지 {s.Base.Level}단계)\n{lodge}";
            foreach (var r in rows)
            {
                var m = r.M;
                var d = m.Def;
                string state = !m.Hired ? "<color=#C8BBA0>고용 전</color>"
                    : m.Down ? $"<color=#FF9A8A>쓰러짐 — {Mathf.CeilToInt(m.DownLeft)}초 뒤 복귀</color>"
                    : m.Following ? "<color=#A8E890>같이 다님</color>" : "<color=#C8BBA0>숙소에서 쉼</color>";
                r.Title.text = $"{d.Name} <size=13><color=#C8BBA0>{Role(d.Role)}</color></size>  <size=14><color=#FFD27A>점수 {sys.Score(m)}</color></size>  <size=13>{state}</size>";
                string heal = d.Heal > 0 ? $" · 치유 {sys.HealAmount(m, d.Heal)}" : "";
                r.Info.text = m.Hired
                    ? $"체력 {Mathf.CeilToInt(m.Hp)}/{sys.MaxHp(m)} · 공격 {sys.Damage(m)}{heal} · 방어 {sys.Armor(m)} · 무기 {m.WeaponTier}등급 · 갑옷 {m.ArmorTier}등급"
                    : $"<color=#C8BBA0>{d.Desc}</color>";
                var sk = new List<string>();
                foreach (var x in d.Skills)
                    sk.Add(sys.Unlocked(m, x) ? $"<color=#FFD27A>{x.Name}</color>" : $"<color=#8A8070>{x.Name}(무기 {x.Tier}등급)</color>");
                r.Skills.text = "스킬: " + string.Join(" · ", sk);

                if (!m.Hired)
                {
                    r.MainLabel.text = "고용";
                    r.Main.interactable = sys.CanHire(d.Id, out _);
                    r.WeaponCost.text = "고용: " + Costs(d.Hire);
                    r.ArmorCost.text = "";
                    r.Weapon.gameObject.SetActive(false);
                    r.Armor.gameObject.SetActive(false);
                    continue;
                }
                r.MainLabel.text = m.Following ? "숙소로" : "같이 다니기";
                r.Main.interactable = m.Following || sys.FollowingCount < sys.Slots;
                r.Weapon.gameObject.SetActive(true);
                r.Armor.gameObject.SetActive(true);
                var nw = sys.NextWeapon(m);
                var na = sys.NextArmor(m);
                r.WeaponCost.text = nw == null ? "무기: <color=#C8BBA0>최고 등급</color>" : $"무기 {nw.Tier}등급(기지 {nw.BaseLevel}): " + Costs(nw.In);
                r.ArmorCost.text = na == null ? "갑옷: <color=#C8BBA0>최고 등급</color>" : $"갑옷 {na.Tier}등급(기지 {na.BaseLevel}): " + Costs(na.In);
                r.Weapon.interactable = sys.CanUpgrade(d.Id, true, out _);
                r.Armor.interactable = sys.CanUpgrade(d.Id, false, out _);
            }
        }

        public void Tick()
        {
            if (!panel.activeSelf) return;
            refreshIn -= Time.deltaTime;
            if (refreshIn <= 0) { refreshIn = 0.3f; Refresh(); }
        }
    }
}
