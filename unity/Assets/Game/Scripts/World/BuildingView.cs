using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horango.World
{
    /// <summary>
    /// 지은 건물을 세운다 (모닥불·작업대·보관 상자·울타리·돌 화로·뼈 모루). 상태 변화(짓기·철거)를 받아 따라간다.
    /// </summary>
    public sealed class BuildingView
    {
        readonly GameState state;
        readonly TerrainView terrain;
        readonly Transform root;
        readonly Dictionary<int, GameObject> objects = new Dictionary<int, GameObject>();

        public BuildingView(GameState state, TerrainView terrain, Transform parent)
        {
            this.state = state;
            this.terrain = terrain;
            root = new GameObject("Buildings").transform;
            root.SetParent(parent, false);
            foreach (var b in state.Buildings.Values) Add(b);
            state.BuildingAdded += Add;
            state.BuildingRemoved += Remove;
        }

        public GameObject Get(int id) => objects.TryGetValue(id, out var go) ? go : null;

        void Add(Building b)
        {
            var c = b.Center;
            var go = CreateVisual(b.Type, root, new Vector3(c.X, terrain.HeightAt(c.X, c.Z), c.Z), b.Rot);
            if (go == null) return;
            go.name = $"{b.Type}#{b.Id}";
            objects[b.Id] = go;
            if (Application.isPlaying) go.AddComponent<PopIn>();
        }

        void Remove(Building b)
        {
            if (!objects.TryGetValue(b.Id, out var go)) return;
            objects.Remove(b.Id);
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }

        public static GameObject CreateVisual(string type, Transform parent, Vector3 pos, int rot)
        {
            float yaw = rot * 90f;
            switch (type)
            {
                case "campfire": return Campfire.Create(parent, pos).gameObject;
                case "stone_forge": return Campfire.Create(parent, pos, forge: true).gameObject;
                // 모델·크기는 model_catalog.json (건물 id → 모델 목록 id)
                case "workbench": return Wooden(Models.Place("buildings.workbench", parent, pos, yaw));
                case "storage_chest": return Wooden(Models.Place("buildings.chest", parent, pos, yaw));
                case "wood_wall": return Wooden(Models.Place("buildings.fence_fortified", parent, pos, yaw));
                case "bone_anvil":
                {
                    var go = Models.Place("buildings.workbench_anvil", parent, pos, yaw);
                    if (go != null) Tint(go, new Color(0.95f, 0.9f, 0.8f));
                    return go;
                }
                case "merc_lodge": return Lodge(parent, pos, yaw);
                case "expedition_gate": return Gate(parent, pos, yaw);
                case "grave_door": return GraveDoor(parent, pos);
                case "rune_altar": return RuneAltar(parent, pos);
                default:
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.SetParent(parent, false);
                    go.transform.position = pos + Vector3.up * 0.4f;
                    go.transform.localScale = Vector3.one * 0.8f;
                    return go;
                }
            }
        }

        /// <summary>
        /// 용병 숙소 (임시 모습 — 모델이 생기면 model_catalog 로): 천막(A자 지붕 두 장 + 뒷판) + 깃대와 붉은 깃발.
        /// </summary>
        static GameObject Lodge(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("merc_lodge");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var baseMat = Resources.Load<Material>("Materials/Ground");
            Material M(Color c)
            {
                var m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                return m;
            }
            var cloth = M(new Color(0.74f, 0.62f, 0.45f));
            var dark = M(new Color(0.42f, 0.32f, 0.24f));
            var wood = M(new Color(0.45f, 0.3f, 0.2f));
            var flag = M(new Color(0.75f, 0.2f, 0.16f));
            void Part(PrimitiveType t, Vector3 p, Vector3 euler, Vector3 scale, Material m)
            {
                var go = GameObject.CreatePrimitive(t);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = p;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = m;
            }
            // 지붕 두 장 (기울여서 A자)
            Part(PrimitiveType.Cube, new Vector3(-0.42f, 0.62f, 0), new Vector3(0, 0, -38f), new Vector3(0.05f, 1.45f, 1.7f), cloth);
            Part(PrimitiveType.Cube, new Vector3(0.42f, 0.62f, 0), new Vector3(0, 0, 38f), new Vector3(0.05f, 1.45f, 1.7f), cloth);
            // 뒷판·입구 그늘
            Part(PrimitiveType.Cube, new Vector3(0, 0.45f, 0.8f), Vector3.zero, new Vector3(1.0f, 0.9f, 0.04f), dark);
            Part(PrimitiveType.Cube, new Vector3(0, 0.3f, -0.78f), Vector3.zero, new Vector3(0.45f, 0.6f, 0.02f), dark);
            // 용마루 나무
            Part(PrimitiveType.Cylinder, new Vector3(0, 1.18f, 0), new Vector3(90, 0, 0), new Vector3(0.07f, 0.92f, 0.07f), wood);
            // 깃대·깃발
            Part(PrimitiveType.Cylinder, new Vector3(0.95f, 1.0f, -0.6f), Vector3.zero, new Vector3(0.05f, 1.0f, 0.05f), wood);
            Part(PrimitiveType.Cube, new Vector3(1.2f, 1.75f, -0.6f), Vector3.zero, new Vector3(0.45f, 0.3f, 0.02f), flag);
            return root;
        }

        /// <summary>
        /// 출정 문 (임시 모습 — 원화·모델이 생기면 model_catalog 로): 굵은 기둥 둘 + 위 가로대 두 줄 + 가운데 푸른 룬 판 + 양옆 횃불 받침.
        /// </summary>
        static GameObject Gate(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("expedition_gate");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var baseMat = Resources.Load<Material>("Materials/Ground");
            Material M(Color c, bool glow = false)
            {
                var m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (glow && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f); }
                return m;
            }
            var wood = M(new Color(0.42f, 0.29f, 0.19f));
            var dark = M(new Color(0.3f, 0.21f, 0.15f));
            var stone = M(new Color(0.48f, 0.49f, 0.5f));
            var rune = M(new Color(0.35f, 0.75f, 0.85f), true);
            var fire = M(new Color(1f, 0.55f, 0.18f), true);
            void Part(PrimitiveType t, Vector3 p, Vector3 euler, Vector3 scale, Material m)
            {
                var go = GameObject.CreatePrimitive(t);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = p;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = m;
            }
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                Part(PrimitiveType.Cube, new Vector3(x, 0.12f, 0), new Vector3(0, 8 * x, 0), new Vector3(0.55f, 0.24f, 0.55f), stone);
                Part(PrimitiveType.Cylinder, new Vector3(x, 1.25f, 0), Vector3.zero, new Vector3(0.24f, 1.15f, 0.24f), wood);
                Part(PrimitiveType.Cube, new Vector3(x * 1.45f, 0.55f, -0.2f), Vector3.zero, new Vector3(0.12f, 1.1f, 0.12f), dark);
                Part(PrimitiveType.Sphere, new Vector3(x * 1.45f, 1.18f, -0.2f), Vector3.zero, new Vector3(0.2f, 0.26f, 0.2f), fire);
            }
            Part(PrimitiveType.Cube, new Vector3(0, 2.42f, 0), new Vector3(0, 0, 0), new Vector3(2.7f, 0.22f, 0.3f), wood);
            Part(PrimitiveType.Cube, new Vector3(0, 2.12f, 0), Vector3.zero, new Vector3(2.1f, 0.12f, 0.2f), dark);
            Part(PrimitiveType.Cube, new Vector3(0, 1.78f, -0.02f), new Vector3(0, 0, 45f), new Vector3(0.42f, 0.42f, 0.06f), dark);
            Part(PrimitiveType.Cube, new Vector3(0, 1.78f, -0.06f), new Vector3(0, 0, 45f), new Vector3(0.26f, 0.26f, 0.04f), rune);
            return root;
        }

        /// <summary>룬 제단 (임시 모습): 둥근 돌 받침 + 빛나는 룬 판.</summary>
        static GameObject RuneAltar(Transform parent, Vector3 pos)
        {
            var root = new GameObject("rune_altar");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var baseMat = Resources.Load<Material>("Materials/Ground");
            var stone = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.SetColor("_BaseColor", new Color(0.46f, 0.47f, 0.5f));
            var glow = new Material(stone);
            glow.SetColor("_BaseColor", new Color(0.2f, 0.55f, 0.95f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(0.3f, 0.75f, 1f) * 1.6f);
            void Part(PrimitiveType t, Vector3 p, Vector3 sc, Material m)
            {
                var go = GameObject.CreatePrimitive(t);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = p;
                go.transform.localScale = sc;
                go.GetComponent<Renderer>().sharedMaterial = m;
            }
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0), new Vector3(1.5f, 0.2f, 1.5f), stone);
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 0.25f, 0.9f), stone);
            Part(PrimitiveType.Cube, new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.08f, 0.7f), glow);
            return root;
        }

        /// <summary>무덤 문 (임시 모습): 칸마다 굵은 돌판 + 녹색 룬 줄.</summary>
        static GameObject GraveDoor(Transform parent, Vector3 pos)
        {
            var root = new GameObject("grave_door");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var baseMat = Resources.Load<Material>("Materials/Ground");
            var stone = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.37f));
            var glow = new Material(stone);
            glow.SetColor("_BaseColor", new Color(0.4f, 0.85f, 0.6f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(0.3f, 0.9f, 0.55f) * 1.5f);
            void Part(Vector3 p, Vector3 sc, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = p;
                go.transform.localScale = sc;
                go.GetComponent<Renderer>().sharedMaterial = m;
            }
            Part(new Vector3(0, 1.1f, 0), new Vector3(0.5f, 2.2f, 1.02f), stone);
            Part(new Vector3(-0.26f, 1.3f, 0), new Vector3(0.03f, 1.2f, 0.12f), glow);
            return root;
        }

        /// <summary>Kenney 모델의 쨍한 주황 나무색을 섬 화풍(차분한 갈색)에 맞춘다.</summary>
        static GameObject Wooden(GameObject go)
        {
            if (go != null) Tint(go, new Color(0.78f, 0.62f, 0.5f));
            return go;
        }

        static void Tint(GameObject go, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("baseColorFactor", c);
                mpb.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpb);
            }
        }

        /// <summary>건축 미리보기: 반투명 단색으로 바꾸고 불빛·입자·움직임을 끈다.</summary>
        public static GameObject CreateGhost(string type, Transform parent)
        {
            var go = CreateVisual(type, parent, Vector3.zero, 0);
            if (go == null) return null;
            go.name = "Ghost_" + type;
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>()) c.enabled = false;
            foreach (var l in go.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var p in go.GetComponentsInChildren<ParticleSystem>()) p.gameObject.SetActive(false);
            var ghost = Resources.Load<Material>("Materials/Ghost");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghost;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        public static void SetGhostColor(GameObject ghost, bool ok)
        {
            var mpb = new MaterialPropertyBlock();
            var c = ok ? new Color(0.45f, 1f, 0.5f, 0.45f) : new Color(1f, 0.35f, 0.3f, 0.45f);
            foreach (var r in ghost.GetComponentsInChildren<Renderer>())
            {
                mpb.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
