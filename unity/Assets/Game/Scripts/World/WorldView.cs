using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horango.World
{
    /// <summary>
    /// 섬 위의 것들을 세운다: 캘 수 있는 나무·바위·덤불(칸을 차지), 풀·꽃·자갈 같은 장식(판정 없음), 야영지 모닥불.
    /// </summary>
    public sealed class WorldView
    {
        public readonly Dictionary<int, GameObject> NodeObjects = new Dictionary<int, GameObject>();

        sealed class TreeCut
        {
            public GameObject Go;
            public Renderer[] Renderers;
            public Material[][] Normal, Faded;
            public bool Cut;
        }

        readonly List<TreeCut> trees = new List<TreeCut>();
        static readonly Dictionary<Material, Material> fadedLeaves = new Dictionary<Material, Material>();

        static Material Faded(Material leaf)
        {
            if (leaf == null) return leaf; // 원화 3D 나무는 재질이 하나라 통째로 반투명
            if (fadedLeaves.TryGetValue(leaf, out var f)) return f;
            f = new Material(Resources.Load<Material>("Materials/LeafFade")) { name = leaf.name + "_Faded" };
            Texture tex = null;
            foreach (var t in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (tex == null && leaf.HasProperty(t)) tex = leaf.GetTexture(t);
            Color c = Color.white;
            foreach (var p in new[] { "baseColorFactor", "_BaseColor" }) if (leaf.HasProperty(p)) { c = leaf.GetColor(p); break; }
            if (tex != null) f.SetTexture("_BaseMap", tex);
            c.a = 0.12f;
            f.SetColor("_BaseColor", c);
            fadedLeaves[leaf] = f;
            return f;
        }

        void RegisterTree(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var t = new TreeCut { Go = go, Renderers = rs, Normal = new Material[rs.Length][], Faded = new Material[rs.Length][] };
            for (int i = 0; i < rs.Length; i++)
            {
                t.Normal[i] = rs[i].sharedMaterials;
                t.Faded[i] = new Material[t.Normal[i].Length];
                for (int k = 0; k < t.Normal[i].Length; k++) t.Faded[i][k] = Faded(t.Normal[i][k]);
            }
            trees.Add(t);
        }

        /// <summary>
        /// 카메라(남쪽 위)와 캐릭터 사이, 또는 캐릭터 바로 위에 있는 나무의 잎을 반투명하게 — 숲에서도 캐릭터가 보이게.
        /// </summary>
        public void UpdateCutaway(Vector3 player)
        {
            foreach (var t in trees)
            {
                if (t.Go == null || !t.Go.activeInHierarchy) continue;
                var d = t.Go.transform.position - player;
                bool cut = Mathf.Abs(d.x) < 3.0f && d.z < 1.6f && d.z > -6.5f;
                if (cut == t.Cut) continue;
                t.Cut = cut;
                for (int i = 0; i < t.Renderers.Length; i++) t.Renderers[i].sharedMaterials = cut ? t.Faded[i] : t.Normal[i];
            }
        }
        public Transform Root { get; private set; }

        public static WorldView Build(Island island, TerrainView terrain, Transform parent)
        {
            var view = new WorldView();
            view.Root = new GameObject("World").transform;
            view.Root.SetParent(parent, false);
            view.BuildNodes(island, terrain);
            if (island.Dungeon == null) view.BuildDecor(island, terrain);   // 던전 꾸밈은 DungeonView (풀·용암 틈은 무덤에 안 어울림)
            return view;
        }

        /// <summary>캔 것은 숨기고, 다시 자란 것은 톡 튀어나오게.</summary>
        public void Bind(GameState state)
        {
            foreach (var n in state.Nodes.Values) Apply(n, false);
            state.NodeChanged += n => Apply(n, true);
        }

        void Apply(NodeState n, bool animate)
        {
            if (!NodeObjects.TryGetValue(n.Id, out var go)) return;
            bool show = !n.Depleted;
            if (go.activeSelf != show)
            {
                go.SetActive(show);
                if (show && animate && Application.isPlaying) go.AddComponent<PopIn>();
            }
            else if (show && animate) Shaker.Shake(go, n.Def.Kind.StartsWith("tree") ? 3f : 5f);
        }

        // 종류 → (모델 목록 id들 — 개체마다 돌려 씀, 크기 배수). 크기(m)는 model_catalog.json 의 size_m.
        // 12-17: 원화 → 3D(모델링PC) 모델로 바꿈. 예전 무료 팩 모델은 목록에 "안 씀"으로 남김(되돌리기용).
        static readonly Dictionary<string, (string[] models, float mul)> NodeLooks = new Dictionary<string, (string[], float)>
        {
            ["tree_common"] = (new[] { "environment.tree_meadow" }, 1f), // 모래밭에선 야자수 (BuildNodes)
            ["tree_pine"] = (new[] { "environment.node_amber_tree" }, 1f), // 호박이 나오는 나무
            ["tree_twisted"] = (new[] { "environment.tree_forest_tall" }, 1f),
            ["tree_dead"] = (new[] { "environment.tree_dead_charred" }, 1f),
            ["rock"] = (new[] { "environment.boulder_grey", "environment.rock_beach" }, 1f),
            ["rock_dark"] = (new[] { "environment.ore_obsidian", "environment.rock_basalt" }, 1f),
            ["bush"] = (new[] { "environment.bush_common_flowers" }, 1f),
        };

        void BuildNodes(Island island, TerrainView terrain)
        {
            var parent = new GameObject("Nodes").transform;
            parent.SetParent(Root, false);
            var regionLook = RegionLook.For(island.Region);
            foreach (var node in island.Nodes)
            {
                if (!NodeLooks.TryGetValue(node.Kind, out var look)) continue;
                string model = look.models[node.Variant % look.models.Length];
                if (node.Kind == "tree_common" && island.Map.GroundAt((int)node.X, (int)node.Z) == Ground.Sand) model = "environment.tree_palm";
                var pos = new Vector3(node.X, terrain.HeightAt(node.X, node.Z) - 0.05f, node.Z);
                var go = Models.Place(model, parent, pos, node.Yaw, mul: look.mul * node.Scale);
                if (go == null) continue;
                go.name = $"{node.Kind}#{node.Id}";
                if (regionLook != null) RegionLook.Tint(go, regionLook.TintOf(node.Kind) * Look.EnvTint);   // 지역 색 (나무 가림 재질을 기억하기 전에)
                if (node.Kind.StartsWith("tree")) RegisterTree(go);
                NodeObjects[node.Id] = go;
            }
        }

        // 장식: (모델 목록 id, 바닥별 칸당 확률, 크기 흔들림 ±비율, 그림자)
        struct Decor
        {
            public string Model;
            public float Grass, Forest, Rock, Ash, Sand, Dirt;
            public float Spread;
            public bool Shadow;
        }

        // 크기(m)는 model_catalog.json 의 size_m (에셋 원래 크기가 실제보다 2~4배 커서 미터로 맞춤, 캐릭터 키 1.9m 기준).
        // 여기서는 포기마다 크기를 ±Spread 만큼 흔든다 (0.25 → 0.75~1.25배).
        static readonly Decor[] Decors =
        {
            new Decor { Model = "environment.grass_common_short", Grass = 1.7f, Forest = 0.7f, Rock = 0.3f, Dirt = 0.06f, Sand = 0.05f, Spread = 0.25f },
            new Decor { Model = "environment.grass_wispy_short", Grass = 0.6f, Forest = 0.2f, Rock = 0.35f, Ash = 0.2f, Sand = 0.08f, Spread = 0.24f },
            new Decor { Model = "environment.grass_common_tall", Grass = 0.06f, Forest = 0.16f, Spread = 0.19f },
            new Decor { Model = "environment.grass_wispy_tall", Grass = 0.04f, Sand = 0.04f, Ash = 0.05f, Rock = 0.03f, Spread = 0.18f },
            new Decor { Model = "environment.clover_1", Grass = 0.15f, Forest = 0.12f, Spread = 0.2f },
            new Decor { Model = "environment.clover_2", Grass = 0.06f, Forest = 0.06f, Spread = 0.2f },
            new Decor { Model = "environment.flower_3_group", Grass = 0.03f, Spread = 0.18f },
            new Decor { Model = "environment.flower_4_group", Grass = 0.025f, Forest = 0.008f, Spread = 0.18f },
            new Decor { Model = "environment.flower_3_single", Grass = 0.03f, Spread = 0.2f },
            new Decor { Model = "environment.fern_1", Forest = 0.1f, Grass = 0.005f, Spread = 0.18f, Shadow = true },
            new Decor { Model = "environment.plant_1", Forest = 0.05f, Grass = 0.01f, Spread = 0.2f },
            new Decor { Model = "environment.plant_7", Forest = 0.03f, Grass = 0.008f, Spread = 0.23f },
            new Decor { Model = "environment.mushroom_common", Forest = 0.03f, Grass = 0.004f, Spread = 0.25f },
            new Decor { Model = "environment.mushroom_laetiporus", Forest = 0.012f, Spread = 0.22f },
            new Decor { Model = "environment.pebble_round_1", Rock = 0.07f, Ash = 0.06f, Sand = 0.02f, Dirt = 0.03f, Grass = 0.006f, Spread = 0.31f },
            new Decor { Model = "environment.pebble_round_3", Rock = 0.06f, Ash = 0.05f, Sand = 0.015f, Dirt = 0.02f, Spread = 0.31f },
            new Decor { Model = "environment.pebble_square_2", Rock = 0.06f, Ash = 0.05f, Dirt = 0.015f, Spread = 0.31f },
            new Decor { Model = "environment.pebble_square_5", Rock = 0.05f, Ash = 0.04f, Spread = 0.31f },
            new Decor { Model = "environment.grass_tuft", Grass = 0.05f, Forest = 0.04f, Sand = 0.02f, Dirt = 0.02f, Spread = 0.25f },
            new Decor { Model = "environment.fern_prehistoric", Forest = 0.03f, Grass = 0.003f, Spread = 0.22f, Shadow = true },
            new Decor { Model = "environment.vent_lava_crack", Ash = 0.004f, Spread = 0.2f },
            new Decor { Model = "environment.bush_common", Forest = 0.03f, Grass = 0.01f, Rock = 0.012f, Spread = 0.18f, Shadow = true },
        };

        void BuildDecor(Island island, TerrainView terrain)
        {
            var parent = new GameObject("Decor").transform;
            parent.SetParent(Root, false);
            var map = island.Map;
            var field = island.Field;
            int seed = field.Seed + 300;
            int count = 0;
            // 지역마다 풀·꽃·자갈의 양과 색이 다르다 (던전·표에 없는 지역은 그대로)
            var regionLook = RegionLook.For(island.Region);
            var density = new float[Decors.Length];
            var tints = new Color[Decors.Length];
            for (int i = 0; i < Decors.Length; i++)
            {
                density[i] = regionLook?.Density(Decors[i].Model) ?? 1f;
                tints[i] = (regionLook?.TintOf(Decors[i].Model) ?? Color.white) * Look.EnvTint;
            }
            for (int z = 0; z < map.Height; z++)
            for (int x = 0; x < map.Width; x++)
            {
                var g = map.GroundAt(x, z);
                if (g == Ground.Water) continue;
                bool occupied = map.OccupantAt(x, z) != 0;
                float campD = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), new Vector2(field.Camp.X, field.Camp.Z));
                for (int i = 0; i < Decors.Length; i++)
                {
                    var d = Decors[i];
                    float p = g switch
                    {
                        Ground.Grass => d.Grass, Ground.Forest => d.Forest, Ground.Rock => d.Rock,
                        Ground.Ash => d.Ash, Ground.Sand => d.Sand, Ground.Dirt => d.Dirt, _ => 0,
                    };
                    // 무리 지어 나게: 큰 잡음으로 확률을 출렁이게
                    p *= 0.4f + 1.2f * Mathf.Clamp01(0.5f + Noise.Perlin(x * 0.13f, z * 0.13f, seed + i * 7) * 0.9f);
                    if (occupied) p *= 0.3f;
                    if (campD < 3.2f) p = 0;
                    p *= density[i];
                    if (p <= 0) continue;
                    // 확률이 1을 넘으면 한 칸에 여러 포기 (풀밭을 촘촘하게)
                    int copies = (int)p + (Noise.Hash01(x, z, seed + i * 31) < p - (int)p ? 1 : 0);
                    for (int k = 0; k < copies; k++)
                    {
                        int salt = seed + i * 31 + k * 977;
                        float fx = x + 0.05f + Noise.Hash01(x, z, salt + 1) * 0.9f;
                        float fz = z + 0.05f + Noise.Hash01(x, z, salt + 2) * 0.9f;
                        if (terrain.HeightAt(fx, fz) < 0.08f) continue;
                        float mul = Mathf.Lerp(1f - d.Spread, 1f + d.Spread, Noise.Hash01(x, z, salt + 3));
                        var go = Models.Place(d.Model, parent, new Vector3(fx, terrain.HeightAt(fx, fz) - 0.03f, fz),
                            Noise.Hash01(x, z, salt + 4) * 360f, mul: mul);
                        if (go == null) continue;
                        RegionLook.Tint(go, tints[i]);
                        if (!d.Shadow)
                            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                        count++;
                    }
                }
            }
            Debug.Log($"[horango] 장식 {count}개");
        }

        /// <summary>검은 바위(흑요석): 짙은 보랏빛 돌.</summary>
    }
}
