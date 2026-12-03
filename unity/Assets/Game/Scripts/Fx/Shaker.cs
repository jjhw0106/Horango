using UnityEngine;

namespace Horango.Fx
{
    /// <summary>맞은 물체가 잠깐 흔들린다 (나무·바위·공룡).</summary>
    public sealed class Shaker : MonoBehaviour
    {
        float until, strength;
        Quaternion baseRot;
        bool active;

        public static void Shake(GameObject go, float strength = 6f, float time = 0.25f)
        {
            if (go == null) return;
            var s = go.GetComponent<Shaker>() ?? go.AddComponent<Shaker>();
            if (!s.active) s.baseRot = go.transform.localRotation;
            s.active = true;
            s.until = Time.time + time;
            s.strength = strength;
        }

        void Update()
        {
            if (!active) return;
            if (Time.time >= until) { transform.localRotation = baseRot; active = false; return; }
            float k = (until - Time.time) * 4f;
            transform.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(Time.time * 60f) * strength * k, 0, Mathf.Cos(Time.time * 50f) * strength * k);
        }
    }
}
