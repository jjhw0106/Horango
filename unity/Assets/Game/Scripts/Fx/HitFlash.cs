using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 맞은 순간 하얗게 번쩍: 재질마다 원래 색을 흰색 쪽으로 당겼다가(재질별 덮어쓰기) 잠깐 뒤 원래대로.
    /// 공룡 재질은 재질마다 색이 달라서 재질 칸마다 따로 칠한다.
    /// </summary>
    public sealed class HitFlash : MonoBehaviour
    {
        static readonly string[] ColorProps = { "baseColorFactor", "_BaseColor", "_Color" };

        Renderer[] renderers;
        string[][] props;
        Color[][] colors;
        MaterialPropertyBlock mpb;
        float until;
        bool on;

        public static void Flash(GameObject go, float seconds = 0.08f, float strength = 0.7f)
        {
            if (go == null || !Application.isPlaying) return;
            var f = go.GetComponent<HitFlash>() ?? go.AddComponent<HitFlash>();
            f.Show(seconds, strength);
        }

        void Collect()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            props = new string[renderers.Length][];
            colors = new Color[renderers.Length][];
            for (int r = 0; r < renderers.Length; r++)
            {
                var mats = renderers[r].sharedMaterials;
                props[r] = new string[mats.Length];
                colors[r] = new Color[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    foreach (var p in ColorProps)
                        if (m.HasProperty(p)) { props[r][i] = p; colors[r][i] = m.GetColor(p); break; }
                }
            }
        }

        void Show(float seconds, float strength)
        {
            if (renderers == null) Collect();
            mpb ??= new MaterialPropertyBlock();
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null) continue;
                for (int i = 0; i < props[r].Length; i++)
                {
                    if (props[r][i] == null) continue;
                    var c = colors[r][i];
                    var w = Color.Lerp(c, Color.white, strength) * 1.35f;
                    w.a = c.a;
                    mpb.Clear();
                    mpb.SetColor(props[r][i], w);
                    renderers[r].SetPropertyBlock(mpb, i);
                }
            }
            on = true;
            until = Time.unscaledTime + seconds;
        }

        void Update()
        {
            if (!on || Time.unscaledTime < until) return;
            on = false;
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null) continue;
                for (int i = 0; i < props[r].Length; i++)
                    if (props[r][i] != null) renderers[r].SetPropertyBlock(null, i);
            }
        }
    }
}
