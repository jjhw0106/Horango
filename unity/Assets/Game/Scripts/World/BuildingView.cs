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
