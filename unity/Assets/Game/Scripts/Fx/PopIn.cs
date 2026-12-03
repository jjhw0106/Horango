using UnityEngine;

namespace Horango.Fx
{
    /// <summary>새로 지은 건물·다시 나타난 공룡이 톡 튀어나오는 연출.</summary>
    public sealed class PopIn : MonoBehaviour
    {
        float t;
        Vector3 full;
        void Start() { full = transform.localScale; transform.localScale = full * 0.2f; }
        void Update()
        {
            t += Time.deltaTime * 5f;
            float k = t < 1 ? 1f + Mathf.Sin(t * Mathf.PI) * 0.15f : 1f;
            transform.localScale = full * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t)) * k;
            if (t >= 1.2f) { transform.localScale = full; Destroy(this); }
        }
    }
}
