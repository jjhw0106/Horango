using Horango.Core;
using Horango.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 장비 스킬 칸 (M11a): 낀 무기의 스킬 1·2(Q·R)와 방패 스킬(G). 칸을 누르면 쓴다(터치도 같은 칸).
    /// 쿨타임은 어두운 막이 시계 방향으로 걷히고 남은 초가 뜬다. 스킬 칸이 없는 장비면 그 칸은 숨김, 비어 있으면 흐린 빈 칸.
    /// PC = 퀵슬롯 오른쪽, 터치 모드 = 오른쪽 버튼 무리 위쪽.
    /// </summary>
    public sealed class SkillBar
    {
        const float Size = 58, Gap = 8;
        static readonly string[] Keys = { "Q", "R", "G" };
        // 터치 모드 자리 (오른쪽 아래 기준) — 공격·가방·제작·건축·막기 버튼 바깥 줄
        static readonly Vector2[] TouchPos = { new Vector2(-300, 452), new Vector2(-412, 412), new Vector2(-545, 300) };
        const float TouchSize = 100;

        sealed class Slot
        {
            public RectTransform Rt;
            public Image Bg, Cool;
            public Text Name, Key, Left;
            public string Shown = "?";
        }

        readonly Hud hud;
        readonly RectTransform box;
        readonly Slot[] slots = new Slot[GearSkillSystem.Slots];
        bool touch;
        GameState State => hud.State;

        public SkillBar(Hud owner)
        {
            hud = owner;
            box = UiKit.Rect("SkillBar", hud.Root);
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;
            for (int i = 0; i < slots.Length; i++)
            {
                int k = i;
                var s = new Slot();
                s.Rt = UiKit.Rect("Skill" + (i + 1), box);
                s.Bg = s.Rt.gameObject.AddComponent<Image>();
                s.Bg.sprite = UiKit.Circle;
                s.Bg.raycastTarget = true;
                var btn = s.Rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => hud.SkillUse?.Invoke(k));
                s.Name = UiKit.Label("Name", s.Rt, "", 13, TextAnchor.MiddleCenter, true);
                s.Name.rectTransform.Fill(4);
                var cool = UiKit.Rect("Cool", s.Rt).Fill();
                s.Cool = cool.gameObject.AddComponent<Image>();
                s.Cool.sprite = UiKit.Circle;
                s.Cool.color = new Color(0, 0, 0, 0.72f);
                s.Cool.type = Image.Type.Filled;
                s.Cool.fillMethod = Image.FillMethod.Radial360;
                s.Cool.fillOrigin = (int)Image.Origin360.Top;
                s.Cool.fillClockwise = false;
                s.Cool.raycastTarget = false;
                s.Left = UiKit.Label("Left", s.Rt, "", 20, TextAnchor.MiddleCenter, true);
                s.Left.rectTransform.Fill();
                s.Key = UiKit.Label("Key", s.Rt, Keys[i], 13, TextAnchor.UpperLeft, true);
                s.Key.rectTransform.Fill(-2);
                s.Key.color = UiKit.Gold;
                slots[i] = s;
            }
            Layout(false);
        }

        public void Layout(bool touchMode)
        {
            touch = touchMode;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (touchMode) s.Rt.Place(new Vector2(1, 0), new Vector2(0.5f, 0.5f), TouchPos[i], new Vector2(TouchSize, TouchSize));
                else
                {
                    // 퀵슬롯(8칸 × 54 + 틈 6) 오른쪽 옆
                    float quickHalf = (QuickbarSystem.Size * 54 + (QuickbarSystem.Size - 1) * 6) * 0.5f;
                    s.Rt.Place(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(quickHalf + 22 + i * (Size + Gap), 12), new Vector2(Size, Size));
                }
                s.Name.fontSize = touchMode ? 17 : 13;
                s.Left.fontSize = touchMode ? 30 : 20;
                s.Key.gameObject.SetActive(!touchMode);
            }
        }

        /// <summary>i 번 스킬 칸 (자동 시연이 누를 때).</summary>
        public RectTransform SlotRect(int i) => slots[i].Rt;
        public bool SlotVisible(int i) => box.gameObject.activeSelf && slots[i].Rt.gameObject.activeSelf;

        public void Tick()
        {
            bool show = !(hud.QuickHidden?.Invoke() ?? false) && !hud.AnyPanelOpen && !State.Dead;
            if (box.gameObject.activeSelf != show) box.gameObject.SetActive(show);
            if (!show) return;
            var weapon = State.Gear.EquippedDef(EquipSlot.Weapon);
            var shield = State.Gear.EquippedDef(EquipSlot.Offhand);
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                bool has = i == 2 ? GearSkillSystem.SlotsOf(shield) > 0 : GearSkillSystem.SlotsOf(weapon) > i;
                var k = has ? State.Skill.At(i) : null;
                // 터치 모드에선 빈 칸을 숨김(버튼 자리 아낌)
                bool on = has && (k != null || !touch);
                if (s.Rt.gameObject.activeSelf != on) s.Rt.gameObject.SetActive(on);
                if (!on) continue;
                string id = k?.Id ?? "";
                if (s.Shown != id)
                {
                    s.Shown = id;
                    s.Name.text = k != null ? Wrap(k.Name) : "<color=#8A8072>빈 칸</color>";
                    var c = k != null ? SkillFx.ColorOf(k) : new Color(0.3f, 0.27f, 0.22f);
                    s.Bg.color = k != null ? new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 0.95f) : new Color(0.16f, 0.14f, 0.11f, 0.7f);
                }
                float left = State.Skill.CooldownLeft(k);
                s.Cool.fillAmount = k != null && k.Cooldown > 0 ? Mathf.Clamp01(left / k.Cooldown) : 0;
                s.Left.text = left > 0 ? (left >= 10 ? $"{left:0}" : $"{left:0.0}") : "";
                bool lacks = k != null && left <= 0 && State.Stamina.Value < k.Stamina;
                s.Name.color = lacks ? UiKit.Bad : left > 0 ? UiKit.Dim : UiKit.TextColor;
            }
        }

        // 네 글자가 넘는 이름은 띄어쓰기에서 두 줄로
        static string Wrap(string name) => name.Length > 3 && name.Contains(" ") ? name.Replace(' ', '\n') : name;
    }
}
