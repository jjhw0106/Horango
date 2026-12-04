using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>건축 막대: 건축 모드일 때 아래(터치 모드는 위)에 지금 고른 건물·놓을 수 있나·키 안내.</summary>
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

        /// <summary>터치 모드에선 화면 위쪽으로 (아래는 조이스틱·버튼 자리).</summary>
        public void SetTop(bool top)
        {
            var rt = (RectTransform)bar.transform;
            if (top) rt.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(880, 52));
            else rt.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(980, 70));
        }

        /// <summary>null 이면 숨김.</summary>
        public void Show(string value)
        {
            bar.SetActive(value != null);
            if (value != null) text.text = value;
        }
    }
}
