using UnityEngine;
using UnityEngine.Rendering;

namespace Horango.World
{
    /// <summary>야영지 모닥불: 돌 테두리 + 장작 + 불꽃 입자 + 일렁이는 불빛.</summary>
    public sealed class Campfire : MonoBehaviour
    {
        Light glow;
        float seed;
        Transform[] flames;
        Vector3[] baseScales;
        static Mesh flameMesh;

        /// <summary>바닥이 좁고 위가 뾰족한 6각 물방울 모양 (면마다 꼭짓점을 따로 둬 각진 저폴리 느낌).</summary>
        internal static Mesh FlameMesh()
        {
            if (flameMesh != null) return flameMesh;
            const int sides = 6;
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.3f, Mathf.Sin(a) * 0.5f);
            }
            var bottom = Vector3.zero;
            var top = new Vector3(0, 1f, 0);
            var verts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % sides];
                verts.Add(top); verts.Add(b); verts.Add(a);
                verts.Add(bottom); verts.Add(a); verts.Add(b);
            }
            var tris = new int[verts.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;
            flameMesh = new Mesh { name = "Flame" };
            flameMesh.SetVertices(verts);
            flameMesh.triangles = tris;
            flameMesh.RecalculateNormals();
            flameMesh.RecalculateBounds();
            return flameMesh;
        }

        static Transform Flame(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject("Flame");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 60f), 0);
            go.AddComponent<MeshFilter>().sharedMesh = FlameMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>forge = true 면 돌 화로 (큰 돌을 둥글게 쌓고 장작 없이 불만).</summary>
        public static Campfire Create(Transform parent, Vector3 pos, bool forge = false)
        {
            var root = new GameObject(forge ? "StoneForge" : "Campfire");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var fire = root.AddComponent<Campfire>();

            if (forge)
            {
                // 화로: 큰 돌 두 층을 둥글게 쌓음 — 캐는 바위 모델을 0.28배·0.24배로 (목록 크기 1.5m → 0.42m·0.36m)
                string[] rocks = { "environment.rock_medium_1", "environment.rock_medium_2", "environment.rock_medium_3" };
                for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < 6; i++)
                {
                    float a = (i + layer * 0.5f) * Mathf.PI * 2 / 6;
                    var p = pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.36f - layer * 0.06f) + Vector3.up * layer * 0.22f;
                    Models.Place(rocks[(i + layer) % 3], root.transform, p, i * 61f, mul: 0.28f - layer * 0.04f);
                }
            }
            else
            {
            // 돌 테두리 — 둥근 자갈을 목록 크기(0.32m)의 1.125~1.44배로 (0.36~0.46m)
            string[] pebbles = { "environment.pebble_round_1", "environment.pebble_round_2", "environment.pebble_round_3", "environment.pebble_round_4", "environment.pebble_round_5" };
            const int stones = 9;
            for (int i = 0; i < stones; i++)
            {
                float a = i * Mathf.PI * 2 / stones;
                var p = pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.62f;
                Models.Place(pebbles[i % pebbles.Length], root.transform, p, i * 47f, mul: 1.125f + (i % 3) * 0.15625f);
            }

            // 장작: 통나무 여섯 개를 가운데로 기대 세운 천막 모양
            var wood = new Material(Resources.Load<Material>("Materials/Ground")) { name = "Firewood" };
            wood.SetColor("_BaseColor", TerrainView.Hex("7A5235"));
            var charred = new Material(wood) { name = "Charred" };
            charred.SetColor("_BaseColor", TerrainView.Hex("3A2C24"));
            const int logs = 6;
            for (int i = 0; i < logs; i++)
            {
                float a = i * Mathf.PI * 2 / logs + 0.3f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var bottom = pos + dir * 0.36f + Vector3.up * 0.02f;
                var top = pos + dir * 0.04f + Vector3.up * 0.42f;
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(log.GetComponent<Collider>());
                log.name = "Log" + i;
                log.transform.SetParent(root.transform, false);
                log.transform.position = (bottom + top) * 0.5f;
                log.transform.up = (top - bottom).normalized;
                log.transform.localScale = new Vector3(0.075f, (top - bottom).magnitude * 0.5f, 0.075f);
                log.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? charred : wood;
            }

            }

            // 불꽃: 빛나는 저폴리 불꽃 덩어리 세 겹 (HDR 색이라 빛 번짐으로 은은하게 빛남)
            var flameMat = Resources.Load<Material>("Materials/Flame");
            var outer = new Material(flameMat) { name = "FlameOuter" };
            outer.SetColor("_BaseColor", new Color(3.2f, 1.1f, 0.25f));
            var inner = new Material(flameMat) { name = "FlameInner" };
            inner.SetColor("_BaseColor", new Color(4.0f, 2.6f, 0.8f));
            fire.flames = new[]
            {
                Flame(root.transform, pos + new Vector3(0, 0.08f, 0), new Vector3(0.34f, 0.72f, 0.34f), outer),
                Flame(root.transform, pos + new Vector3(0.09f, 0.06f, 0.05f), new Vector3(0.2f, 0.46f, 0.2f), outer),
                Flame(root.transform, pos + new Vector3(-0.03f, 0.07f, -0.04f), new Vector3(0.18f, 0.42f, 0.18f), inner),
            };
            fire.baseScales = new Vector3[fire.flames.Length];
            for (int i = 0; i < fire.flames.Length; i++) fire.baseScales[i] = fire.flames[i].localScale;

            // 불꽃 입자
            var flameGo = new GameObject("Flames");
            flameGo.transform.SetParent(root.transform, false);
            flameGo.transform.position = pos + Vector3.up * 0.15f;
            flameGo.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var ps = flameGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.12f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var em = ps.emission;
            em.rateOverTime = 14;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8;
            shape.radius = 0.18f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.45f), new GradientColorKey(new Color(0.5f, 0.15f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.5f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0.2f));
            var psr = flameGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Resources.Load<Material>("Materials/Fire");
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            // 불빛
            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = pos + Vector3.up * 0.8f;
            fire.glow = lightGo.AddComponent<Light>();
            fire.glow.type = LightType.Point;
            fire.glow.color = new Color(1f, 0.62f, 0.3f);
            fire.glow.range = 7f;
            fire.glow.intensity = 2.2f;
            fire.glow.shadows = LightShadows.None;
            fire.seed = pos.x * 13.1f;
            return fire;
        }

        /// <summary>에디터 사진용: 입자를 미리 돌려 불꽃이 피어 있게.</summary>
        public void Prewarm()
        {
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Simulate(1.5f, true, true);
        }

        void Update()
        {
            if (glow == null) return;
            float t = Time.time * 7f + seed;
            glow.intensity = 2.0f + Mathf.PerlinNoise(t, 0.3f) * 0.8f;
            if (flames == null) return;
            for (int i = 0; i < flames.Length; i++)
            {
                float n = Mathf.PerlinNoise(t * 0.9f + i * 3.1f, 1.7f);
                var b = baseScales[i];
                flames[i].localScale = new Vector3(b.x * (0.92f + n * 0.12f), b.y * (0.8f + n * 0.4f), b.z * (0.92f + n * 0.12f));
                flames[i].Rotate(0, (40f + i * 25f) * Time.deltaTime, 0);
            }
        }
    }
}
