using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Horango.World;

namespace Horango.EditorTools
{
    /// <summary>
    /// 시험: 무료 캐릭터 몸(Quaternius Universal Base Characters, CC0)을 지금 주인공 옆에 세워 찍는다.
    /// 왼쪽부터 지금 주인공 · 새 몸 그대로 · 새 몸을 4.5등신쯤으로 줄인 것. 결과 unity/Build/trial/*.png
    /// </summary>
    public static class TrialCompare
    {
        const string Dir = "Assets/Game/Trial/UBC/";

        public static void Run()
        {
            var outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "trial");
            Directory.CreateDirectory(outDir);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 4;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.72f, 0.3f) };
            gm.SetFloat("_Smoothness", 0f);
            ground.GetComponent<Renderer>().sharedMaterial = gm;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.3f; sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

            // 모델 목록의 캐릭터를 같은 방식으로 세워 찍는다 — glb를 바꿔 가며 두 번 돌려 전·후를 견준다.
            // 찍을 id는 Build/trial_ids.txt(한 줄에 하나), 없으면 주인공을 세 자세로.
            var idsFile = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "trial_ids.txt");
            var ids = File.Exists(idsFile) ? File.ReadAllLines(idsFile).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray() : null;
            var gos = new List<GameObject>();
            if (ids != null && ids.Length > 0 && ids[0] == "#grid")
            {
                // 격자 모드: 아무 모델이나 같은 크기(가장 긴 쪽 1m)로 맞춰 6칸씩 늘어놓고 비스듬히 위에서 찍는다
                var list = ids.Skip(1).ToArray(); int cols = 6, rows = (list.Length + cols - 1) / cols;
                for (int k = 0; k < list.Length; k++)
                {
                    var go = Models.Place(list[k], null, Vector3.zero, 205f);
                    if (go == null) { Debug.LogWarning("[trial] 없음 " + list[k]); continue; }
                    Toon.Apply(go, list[k].StartsWith("characters") || list[k].StartsWith("creatures"));
                    var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float sc = 1.0f / Mathf.Max(b.size.x, b.size.y, b.size.z);
                    go.transform.localScale *= sc;
                    b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    var cell = new Vector3((k % cols - (cols - 1) / 2f) * 1.45f, 0, ((rows - 1) / 2f - k / cols) * 1.7f);
                    go.transform.position += cell - new Vector3(b.center.x, b.min.y, b.center.z);
                }
                Shot(outDir, "_warmup", new Vector3(0, 6f, -7f), Vector3.zero, 30f, 320, 180);
                Shot(outDir, "_warmup", new Vector3(0, 6f, -7f), Vector3.zero, 30f, 320, 180);
                float dist = 4.2f + rows * 1.5f;
                Shot(outDir, "grid_a", new Vector3(0, dist * 0.75f, -dist), new Vector3(0, 0.35f, 0), 34f, 2000, 1250);
                Shot(outDir, "grid_b", new Vector3(dist * 0.55f, dist * 0.55f, dist * 0.8f), new Vector3(0, 0.35f, 0), 34f, 2000, 1250);
                EditorApplication.Exit(0);
                return;
            }
            if (ids == null)
            {
                gos.Add(Models.Place("characters.barbarian", null, new Vector3(-0.9f, 0, 0), 180f, pose: "Idle"));
                gos.Add(Models.Place("characters.barbarian", null, new Vector3(0.9f, 0, 0), 150f, pose: "Running_A"));
                gos.Add(Models.Place("characters.barbarian", null, new Vector3(2.7f, 0, 0), 200f, pose: "1H_Melee_Attack_Chop"));
            }
            else
                for (int k = 0; k < ids.Length; k++)
                    gos.Add(Models.Place(ids[k], null, new Vector3(-0.9f + 1.8f * (k - (ids.Length - 3) / 2f), 0, 0), 180f, pose: k % 2 == 0 ? "Idle" : "Running_A"));
            float wide = ids == null ? 1f : Mathf.Max(1f, ids.Length / 3f);
            foreach (var go in gos)
            {
                Toon.Apply(go, true);
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == "1H_Axe" || t.name.StartsWith("Cube")) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            Shot(outDir, "_warmup", new Vector3(0, 1.0f, -5.2f), new Vector3(0, 0.9f, 0), 30f, 320, 180);
            Shot(outDir, "_warmup", new Vector3(0, 1.0f, -5.2f), new Vector3(0, 0.9f, 0), 30f, 320, 180);
            Shot(outDir, "shot_front", new Vector3(0.9f, 1.0f, -6.2f * wide), new Vector3(0.9f, 0.95f, 0), 30f, 1600, 800);
            Shot(outDir, "shot_back", new Vector3(0.9f, 1.3f, 6.2f * wide), new Vector3(0.9f, 0.95f, 0), 30f, 1600, 800);
            Shot(outDir, "shot_game", new Vector3(0.9f, 5.6f * wide, -4.7f * wide), new Vector3(0.9f, 0.8f, 0), 30f, 1600, 800);
            Shot(outDir, "shot_close", new Vector3(-0.9f, 1.25f, -2.4f), new Vector3(-0.9f, 1.15f, 0), 30f, 1600, 800);
            EditorApplication.Exit(0);
        }

        static GameObject Build(Vector3 pos, bool chibi)
        {
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Superhero_Male_FullBody.fbx"));
            body.name = chibi ? "UBC_SD" : "UBC_Raw";
            var bones = body.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
            var head = bones["Head"];
            foreach (var extra in new[] { "Hair_SimpleParted", "Hair_Beard", "Eyebrows_Regular" })
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + extra + ".fbx");
                if (src == null) { Debug.LogWarning("[trial] 없음 " + extra); continue; }
                var h = Object.Instantiate(src);
                // 머리 뼈 하나에 묶인 메시 — 굳혀서 머리 뼈의 자식으로 붙인다
                foreach (var smr in h.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                    var go = new GameObject(extra);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    go.transform.SetParent(head, true);
                }
                Object.DestroyImmediate(h);
            }
            // 재질: 팩의 텍스처를 붙인다
            var skin = Mat("T_Superhero_Male_Ligh.png"); var eye = Mat("T_Eye_Brown.png"); var hair = Mat("T_Hair_1_BaseColor.png"); hair.color = new Color(0.42f, 0.25f, 0.13f);
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                {
                    string n = (m != null ? m.name : "").ToLowerInvariant();
                    return n.Contains("eye") && !n.Contains("brow") ? eye : n.Contains("hair") || n.Contains("brow") || n.Contains("beard") ? hair : skin;
                }).ToArray();

            // 팔을 내린다(T자 → 차렷에 가깝게)
            Swing(bones["upperarm_l"], -68f); Swing(bones["upperarm_r"], 68f);

            if (chibi)
            {
                head.localScale = Vector3.one * 1.75f;
                Stretch(bones["thigh_l"], bones["calf_l"], 0.6f, 1.18f); Stretch(bones["thigh_r"], bones["calf_r"], 0.6f, 1.18f);
                Stretch(bones["spine_01"], bones["spine_02"], 0.82f, 1.08f);
                Stretch(bones["upperarm_l"], FirstChild(bones["upperarm_l"]), 0.7f, 1.15f); Stretch(bones["upperarm_r"], FirstChild(bones["upperarm_r"]), 0.7f, 1.15f);
            }
            // 키를 1.65m로 맞추고 발을 바닥에
            var b0 = Bounds(body);
            body.transform.localScale *= 1.85f / b0.size.y;
            var b1 = Bounds(body);
            body.transform.position = pos + new Vector3(0, -b1.min.y, 0) - new Vector3(b1.center.x - body.transform.position.x, 0, 0);
            var b2 = Bounds(body);
            body.transform.position += new Vector3(pos.x - b2.center.x, -b2.min.y, pos.z - b2.center.z);
            Toon.Apply(body, true);
            return body;
        }

        static Transform FirstChild(Transform t) => t.childCount > 0 ? t.GetChild(0) : null;

        static void Swing(Transform arm, float deg) => arm.Rotate(Vector3.forward, deg, Space.World);

        /// <summary>뼈를 길이 방향으로 along 배, 굵기 방향으로 thick 배.</summary>
        static void Stretch(Transform bone, Transform child, float along, float thick)
        {
            if (bone == null || child == null) return;
            var p = child.localPosition; var a = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
            var s = Vector3.one * thick;
            if (a.x >= a.y && a.x >= a.z) s.x = along; else if (a.y >= a.z) s.y = along; else s.z = along;
            bone.localScale = Vector3.Scale(bone.localScale, s);
        }

        static Material Mat(string tex)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = tex };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + tex));
            m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        static Bounds Bounds(GameObject go)
        {
            bool any = false; var b = new Bounds();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                foreach (var v in mesh.vertices)
                {
                    var w = smr.transform.TransformPoint(v);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
                Object.DestroyImmediate(mesh);
            }
            return b;
        }

        static float Height(GameObject go) => Bounds(go).size.y;

        static void Shot(string dir, string name, Vector3 from, Vector3 lookAt, float fov, int w, int h)
        {
            var cam = new GameObject("TrialCam").AddComponent<Camera>();
            cam.transform.position = from; cam.transform.LookAt(lookAt);
            cam.fieldOfView = fov; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.78f, 0.9f);
            cam.GetUniversalAdditionalCameraData().renderShadows = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(rt); Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[trial] " + name);
        }
    }
}
