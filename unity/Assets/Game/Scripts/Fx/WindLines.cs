using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 달릴 때 몸 주변으로 지나가는 바람 선: 가늘고 긴 반투명 흰 막대가 뒤로 흘러가며 사라진다.
    /// (입자는 사진에 안 찍힌 적이 있어 작은 메시 16개를 돌려 씀 — 모바일에서도 가볍게)
    /// </summary>
    public sealed class WindLines : MonoBehaviour
    {
        const int Count = 16;
        const float Life = 0.24f, Every = 0.035f, Speed = 7f;

        /// <summary>켜져 있으면 새 선을 만든다 (꺼도 남은 선은 마저 사라짐).</summary>
        public bool On;
        /// <summary>달리는 방향 (월드, y=0).</summary>
        public Vector3 Dir = Vector3.forward;

        Transform[] lines;
        float[] age;
        Vector3[] vel;
        MaterialPropertyBlock mpb;
        Renderer[] rends;
        float spawnIn;
        int next;

        void Build()
        {
            var baseMat = Resources.Load<Material>("Materials/Ghost");
            var mat = baseMat != null ? new Material(baseMat) : null;
            lines = new Transform[Count];
            rends = new Renderer[Count];
            age = new float[Count];
            vel = new Vector3[Count];
            mpb = new MaterialPropertyBlock();
            var root = new GameObject("WindLines").transform;
            for (int i = 0; i < Count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root, false);
                var r = go.GetComponent<Renderer>();
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                lines[i] = go.transform;
                rends[i] = r;
                age[i] = Life;
            }
        }

        void Update()
        {
            if (lines == null) { if (!On) return; Build(); }
            float dt = Time.deltaTime;
            if (On)
            {
                spawnIn -= dt;
                while (spawnIn <= 0) { spawnIn += Every; Spawn(); }
            }
            for (int i = 0; i < Count; i++)
            {
                if (age[i] >= Life) continue;
                age[i] += dt;
                var t = lines[i];
                if (age[i] >= Life) { t.gameObject.SetActive(false); continue; }
                float k = age[i] / Life;
                t.position += vel[i] * dt;
                t.localScale = new Vector3(0.035f, 0.035f, Mathf.Lerp(0.5f, 1.2f, k));
                mpb.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.75f * (1 - k)));
                rends[i].SetPropertyBlock(mpb);
            }
        }

        void Spawn()
        {
            int i = next;
            next = (next + 1) % Count;
            var d = Dir.sqrMagnitude > 0.01f ? Dir.normalized : transform.forward;
            var side = Vector3.Cross(Vector3.up, d);
            var t = lines[i];
            t.position = transform.position + Vector3.up * Random.Range(0.35f, 1.6f) + side * Random.Range(-0.6f, 0.6f) + d * Random.Range(-0.1f, 0.7f);
            t.rotation = Quaternion.LookRotation(d);
            vel[i] = -d * Speed;
            age[i] = 0;
            t.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (lines != null && lines[0] != null) Destroy(lines[0].parent.gameObject);
        }
    }
}
