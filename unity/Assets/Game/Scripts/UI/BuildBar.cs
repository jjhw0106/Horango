using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>건축 막대: 건축 모드일 때 아래에 지금 고른 건물·놓을 수 있나·키 안내.</summary>
    public sealed class BuildBar
    {
        readonly GameObject bar;
        readonly Text text;

        public BuildBar(RectTransform root)
        {
            var bb = UiKit.Panel("BuildBar", root, new Color(0, 0, 0, 0.55f), null);
            bb.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(980, 70));
            bar = bb.gameObject;
            text = UiKit.Label("Text", bb.transform, "", 17, TextAnchor.MiddleCenter);
            text.rectTransform.Fill(8);
            bar.SetActive(false);
        }

        /// <summary>null 이면 숨김.</summary>
        public void Show(string value)
        {
            bar.SetActive(value != null);
            if (value != null) text.text = value;
        }
    }
}
