using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 날아가는 화살·불덩이 (v0.4 원거리). 고른 적을 따라 날아가 닿는 순간 onArrive 를 부른다.
    /// 그 사이 적이 쓰러지거나 사라지면 마지막 자리까지 날아가 맞지 않고 사라진다.
    /// 모양은 코드로 만든 도형(손에 든 무기와 같은 방식) — 모바일에서도 가볍게, 불덩이만 꼬리(Trail) 하나.
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        System.Func<Vector3?> aim;
        System.Action onArrive;
        float speed, until;
        Vector3 last;

        static Material arrowShaft, arrowTip;

        /// <summary>from 에서 쏜다. aim 은 매 프레임 맞힐 자리(null = 대상이 사라짐).</summary>
        public static Projectile Launch(Vector3 from, System.Func<Vector3?> aim, bool magic, System.Action onArrive)
        {
            var go = new GameObject(magic ? "Fireball" : "Arrow");
            go.transform.position = from;
            var p = go.AddComponent<Projectile>();
            p.aim = aim;
            p.onArrive = onArrive;
            p.speed = magic ? 18f : 30f;
            p.until = Time.time + 2.5f;
            p.last = aim() ?? from + Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(p.last - from);
            if (magic) BuildFireball(go); else BuildArrow(go);
            return p;
        }

        void Update()
        {
            var target = aim?.Invoke();
            bool lost = target == null;
            if (!lost) last = target.Value;
            var to = last - transform.position;
            float step = speed * Time.deltaTime;
            if (to.magnitude <= Mathf.Max(0.35f, step) || Time.time > until)
            {
                transform.position = last;
                if (!lost) onArrive?.Invoke();
                onArrive = null;
                Destroy(gameObject);
                return;
            }
            transform.rotation = Quaternion.LookRotation(to);
            transform.position += to.normalized * step;
        }

        static void BuildArrow(GameObject root)
        {
            var baseMat = Resources.Load<Material>("Materials/Ground");
            if (arrowShaft == null)
            {
                arrowShaft = new Material(baseMat);
                arrowShaft.SetColor("_BaseColor", new Color(0.55f, 0.38f, 0.24f));
                arrowTip = new Material(baseMat);
                arrowTip.SetColor("_BaseColor", new Color(0.32f, 0.3f, 0.34f));
            }
            // 화살대 (앞뒤 0.8m) + 촉 + 깃 두 장
            Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.2f), Quaternion.Euler(90, 0, 0), new Vector3(0.035f, 0.4f, 0.035f), arrowShaft);
            Part(root, PrimitiveType.Cube, new Vector3(0, 0, 0.22f), Quaternion.Euler(0, 45, 0), new Vector3(0.07f, 0.03f, 0.07f), arrowTip);
            Part(root, PrimitiveType.Cube, new Vector3(0, 0, -0.55f), Quaternion.identity, new Vector3(0.12f, 0.01f, 0.12f), arrowTip);
            Part(root, PrimitiveType.Cube, new Vector3(0, 0, -0.55f), Quaternion.identity, new Vector3(0.01f, 0.12f, 0.12f), arrowTip);
        }

        static void BuildFireball(GameObject root)
        {
            var flame = Resources.Load<Material>("Materials/Flame");
            Part(root, PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.38f, flame);
            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.startWidth = 0.32f;
            trail.endWidth = 0f;
            trail.sharedMaterial = flame;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Part(GameObject root, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (m != null) r.sharedMaterial = m;
        }
    }
}
