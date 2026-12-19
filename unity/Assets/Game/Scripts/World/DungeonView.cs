using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horango.World
{
    /// <summary>
    /// 던전 평면 (화면용). 걸을 수 있는 칸은 규칙(<see cref="WorldMap"/>) 그대로 두고,
    /// 그 둘레 어디에 벽·벽감(관이나 통을 놓는 움푹한 칸)·횃불을 둘지만 정한다. 같은 섬이면 언제 불러도 같은 결과.
    /// </summary>
    public sealed class DungeonPlan
    {
        /// <summary>바닥 높이 — <c>IslandField.DungeonSample</c> 의 방 바닥과 같다.</summary>
        public const float FloorY = 0.32f;
        public const float VoidY = -2.6f;

        public struct Alcove { public int X, Z, Len; public RoomKind Kind; public int Salt; }
        /// <summary>벽에 거는 횃불: 벽면 위의 점(바닥 높이)과 방 안쪽을 보는 방향.</summary>
        public struct Torch { public Vector3 Pos, Normal; }

        public readonly int W, H, Seed;
        public readonly DungeonLayout Layout;
        public readonly List<Alcove> Alcoves = new List<Alcove>();
        public readonly List<Torch> Torches = new List<Torch>();
        readonly bool[] walk, floor;

        static Island cachedFor;
        static DungeonPlan cached;

        /// <summary>던전이 아니면 null.</summary>
        public static DungeonPlan For(Island island)
        {
            if (island?.Dungeon == null) return null;
            if (cachedFor != island) { cached = new DungeonPlan(island); cachedFor = island; }
            return cached;
        }

        DungeonPlan(Island island)
        {
            var map = island.Map;
            Layout = island.Dungeon;
            W = map.Width; H = map.Height; Seed = island.Field.Seed;
            walk = new bool[W * H];
            for (int z = 0; z < H; z++)
            for (int x = 0; x < W; x++) walk[z * W + x] = map.GroundAt(x, z) != Ground.Water;
            floor = (bool[])walk.Clone();
            foreach (var room in Layout.Rooms) PlanNorthWall(room);
        }

        /// <summary>걸을 수 있는 칸 (규칙 그대로).</summary>
        public bool Walk(int x, int z) => x >= 0 && z >= 0 && x < W && z < H && walk[z * W + x];
        /// <summary>바닥으로 그리는 칸 = 걸을 수 있는 칸 + 벽감.</summary>
        public bool Floor(int x, int z) => x >= 0 && z >= 0 && x < W && z < H && floor[z * W + x];
        /// <summary>통로 칸인지 (방이 아닌 바닥).</summary>
        public bool Hall(int x, int z) => Walk(x, z) && Layout.FloorAt(x + 0.5f, z + 0.5f, out _) == 2;

        /// <summary>
        /// 지형 메시용 높이: 바닥 칸과 그 테두리는 평평한 바닥, 나머지는 깊은 어둠.
        /// 칸 경계에 딱 맞춰 떨어지므로 벽이 벼랑을 덮는다.
        /// </summary>
        public float HeightAt(float x, float z)
        {
            const float e = 0.01f;
            int x0 = Mathf.FloorToInt(x - e), x1 = Mathf.FloorToInt(x + e), z0 = Mathf.FloorToInt(z - e), z1 = Mathf.FloorToInt(z + e);
            return Floor(x0, z0) || Floor(x1, z0) || Floor(x0, z1) || Floor(x1, z1) ? FloorY : VoidY;
        }

        /// <summary>방의 북쪽 벽: 2칸짜리 벽감을 6칸마다 두고, 그 사이와 양 끝에 횃불.</summary>
        void PlanNorthWall(DungeonRoom room)
        {
            int cx = Mathf.FloorToInt(room.Center.X), cz = Mathf.FloorToInt(room.Center.Z);
            if (!Walk(cx, cz)) return;
            int x0 = cx, x1 = cx, z1 = cz;
            while (InRoom(room, x0 - 1, cz)) x0--;
            while (InRoom(room, x1 + 1, cz)) x1++;
            while (InRoom(room, cx, z1 + 1)) z1++;
            int zn = z1 + 1, wide = x1 - x0 + 1;
            if (wide < 8) return;
            int n = Mathf.Max(1, (wide - 2) / 6), span = 6 * n - 4, left = (wide - span) / 2, start = x0 + left;
            float face = zn;
            var south = new Vector3(0, 0, -1);
            for (int i = 0; i < n; i++)
            {
                int ax = start + 6 * i;
                if (Clear(ax - 1, ax + 2, zn, zn + 2))
                {
                    floor[zn * W + ax] = floor[zn * W + ax + 1] = true;
                    Alcoves.Add(new Alcove { X = ax, Z = zn, Len = 2, Kind = room.Kind, Salt = room.Index * 16 + i });
                }
                if (i + 1 < n) Torches.Add(new Torch { Pos = new Vector3(ax + 4f, FloorY, face), Normal = south });
            }
            int right = wide - span - left;
            if (left >= 3) Torches.Add(new Torch { Pos = new Vector3(x0 + left * 0.5f, FloorY, face), Normal = south });
            if (right >= 3) Torches.Add(new Torch { Pos = new Vector3(x1 + 1 - right * 0.5f, FloorY, face), Normal = south });
        }

        bool InRoom(DungeonRoom room, int x, int z) => Walk(x, z) && room.Contains(new Vec2(x + 0.5f, z + 0.5f));

        bool Clear(int xa, int xb, int za, int zb)
        {
            for (int z = za; z <= zb; z++)
            for (int x = xa; x <= xb; x++)
                if (x < 0 || z < 0 || x >= W || z >= H || walk[z * W + x]) return false;
            return true;
        }
    }

    /// <summary>
    /// 던전(드라우그 무덤)을 지하 돌무덤처럼 꾸민다 — 돌바닥, 방·통로를 두르는 돌벽, 벽감의 관·통, 횃불, 어둡고 차가운 빛.
    /// <para>전부 화면용이다: 걸을 수 있는 칸을 막지 않게 바닥 밖(규칙으로는 물인 칸)에만 세운다.
    /// 카메라가 남쪽에서 내려다보므로 바닥의 북·동·서쪽 벽은 제 높이로, 남쪽과 '바로 북쪽에 바닥이 있는 벽'은 낮은 턱으로 세워 캐릭터를 가리지 않는다.</para>
    /// <para>조각은 KayKit Dungeon Remastered(CC0). 수백 개라 16m 구역마다 메시 하나로 합쳐 그린다.</para>
    /// </summary>
    public sealed class DungeonView : MonoBehaviour
    {
        // ───────────────────────── 조각 (모델 목록 id)
        const string WallFull = "environment.dungeon_wall", WallHalf = "environment.dungeon_wall_half";
        static readonly string[] WallVariants = { "environment.dungeon_wall", "environment.dungeon_wall", "environment.dungeon_wall_arched", "environment.dungeon_wall_pillar" };
        const string TileLarge = "environment.dungeon_floor_tile_large";
        // 깨진 판은 외곽선 효과와 겹쳐 검은 얼룩으로 보여서 쓰지 않는다 (2026-12-19 사진으로 확인)
        const string TileSmall = "environment.dungeon_floor_tile_small";
        const string TorchMount = "environment.dungeon_torch_mounted";
        const string Candles = "environment.dungeon_candle_triple";
        const string Banner = "environment.dungeon_banner_thin_blue", Shield = "environment.dungeon_sword_shield", ShieldBroken = "environment.dungeon_sword_shield_broken";
        const string Barrel = "environment.dungeon_barrel_large", Box = "environment.dungeon_box_large", Keg = "environment.dungeon_keg", Coins = "environment.dungeon_coin_stack_small";

        // ───────────────────────── 치수 (m)
        /// <summary>Thick = 동서로 뻗는 벽 두께, SideThick = 남북으로 뻗는 벽 두께(한 칸을 꽉 채워 2칸 틈의 두 벽이 한 덩어리가 됨).</summary>
        public const float WallHeight = 3.0f, LowHeight = 0.45f, Thick = 0.75f, SideThick = 1.0f;
        const float FloorY = DungeonPlan.FloorY;
        const int LayerFloor = 0, LayerKit = 1, LayerStone = 2, LayerRune = 3, LayerFlame = 4, Layers = 5;

        /// <summary>회청색 돌 — 무덤 문·룬 제단 원화 모델 색에 맞춤.</summary>
        static readonly Color KitTint = new Color(0.88f, 0.93f, 1.0f);
        static readonly Color StoneColor = new Color(0.40f, 0.45f, 0.52f);
        static readonly Color RuneGlow = new Color(0.25f, 1.9f, 1.6f);
        static readonly Color VoidColor = new Color(0.012f, 0.014f, 0.02f);
        /// <summary>돌판 사이 틈·깨진 돌판 밑으로 보이는 바닥.</summary>
        static readonly Color MortarColor = new Color(0.17f, 0.18f, 0.21f);

        // ───────────────────────── 조각 불러오기

        sealed class Piece
        {
            public Mesh[] Meshes;
            public Matrix4x4[] Local;
            public Bounds B;
        }

        static readonly Dictionary<string, Piece> pieces = new Dictionary<string, Piece>();
        static Mesh boxMesh;
        static Material kitMaterial;

        static Piece Get(string id)
        {
            if (pieces.TryGetValue(id, out var p) && p != null && p.Meshes.Length > 0 && p.Meshes[0] != null) return p;
            var prefab = Models.Load(id);
            if (prefab == null) return null;
            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var inv = prefab.transform.worldToLocalMatrix;
            var meshes = new List<Mesh>();
            var locals = new List<Matrix4x4>();
            var b = new Bounds();
            bool any = false;
            foreach (var f in filters)
            {
                if (f.sharedMesh == null) continue;
                var m = inv * f.transform.localToWorldMatrix;
                meshes.Add(f.sharedMesh);
                locals.Add(m);
                var mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
            }
            if (!any) return null;
            p = new Piece { Meshes = meshes.ToArray(), Local = locals.ToArray(), B = b };
            pieces[id] = p;
            return p;
        }

        /// <summary>가운데가 원점인 1m 상자 (관·문 위 돌).</summary>
        static Mesh UnitBox()
        {
            if (boxMesh != null) return boxMesh;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            void Face(Vector3 normal, Vector3 right, Vector3 up)
            {
                int i = v.Count;
                var c = normal * 0.5f;
                v.Add(c - right * 0.5f - up * 0.5f); v.Add(c - right * 0.5f + up * 0.5f); v.Add(c + right * 0.5f + up * 0.5f); v.Add(c + right * 0.5f - up * 0.5f);
                for (int k = 0; k < 4; k++) n.Add(normal);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            boxMesh = new Mesh { name = "DungeonBox" };
            boxMesh.SetVertices(v);
            boxMesh.SetNormals(n);
            boxMesh.SetUVs(0, new Vector2[v.Count]);
            boxMesh.SetTriangles(t, 0);
            boxMesh.RecalculateBounds();
            return boxMesh;
        }

        /// <summary>던전 조각 재질 하나 (조각이 모두 같은 그림 한 장을 쓴다) — 회청색으로 물들임.</summary>
        static Material KitMaterial()
        {
            if (kitMaterial != null) return kitMaterial;
            var tmp = Models.Spawn(WallFull, null);   // 재질 손질(금속 끔·무광)은 Models 가 한 그대로
            if (tmp == null) return null;
            var src = tmp.GetComponentInChildren<Renderer>()?.sharedMaterial;
            if (src != null)
            {
                kitMaterial = new Material(src) { name = "DungeonKit", enableInstancing = true };
                foreach (var c in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (kitMaterial.HasProperty(c)) kitMaterial.SetColor(c, KitTint);
            }
            if (Application.isPlaying) Destroy(tmp); else DestroyImmediate(tmp);
            return kitMaterial;
        }

        static Material Plain(string name, Color c, bool unlit = false)
        {
            var src = Resources.Load<Material>(unlit ? "Materials/Flame" : "Materials/Ground");
            var m = src != null ? new Material(src) : new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.name = name;
            m.SetColor("_BaseColor", c);
            m.enableInstancing = true;
            return m;
        }

        // ───────────────────────── 모아서 합치기

        /// <summary>조각을 16m 구역·재질별로 모았다가 메시 하나로 합친다 (합칠 수 없으면 조각마다 따로 세움).</summary>
        sealed class Builder
        {
            const float Chunk = 16f;
            readonly Dictionary<(int, int, int), List<CombineInstance>> buckets = new Dictionary<(int, int, int), List<CombineInstance>>();
            public int Count;

            public void Add(int layer, Piece p, Matrix4x4 m)
            {
                if (p == null) return;
                for (int i = 0; i < p.Meshes.Length; i++) Add(layer, p.Meshes[i], m * p.Local[i]);
            }

            public void Add(int layer, Mesh mesh, Matrix4x4 m)
            {
                var pos = m.GetColumn(3);
                var key = (Mathf.FloorToInt(pos.x / Chunk), Mathf.FloorToInt(pos.z / Chunk), layer);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<CombineInstance>();
                for (int s = 0; s < mesh.subMeshCount; s++) list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = m });
                Count++;
            }

            public void Flush(Transform parent, Material[] mats)
            {
                foreach (var kv in buckets)
                {
                    int layer = kv.Key.Item3;
                    var list = kv.Value;
                    bool readable = true;
                    long verts = 0;
                    foreach (var ci in list) { readable &= ci.mesh.isReadable; verts += ci.mesh.vertexCount; }
                    string name = $"Chunk_{kv.Key.Item1}_{kv.Key.Item2}_{layer}";
                    if (readable)
                    {
                        var mesh = new Mesh { name = name, indexFormat = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                        mesh.CombineMeshes(list.ToArray(), true, true);
                        mesh.RecalculateBounds();
                        mesh.UploadMeshData(true);
                        Make(parent, name, mesh, mats[layer], layer);
                    }
                    else
                    {
                        // 읽을 수 없는 메시(빌드 설정에 따라)는 합치지 못한다 → 조각마다 세우고 GPU 인스턴싱에 맡김
                        var group = new GameObject(name).transform;
                        group.SetParent(parent, false);
                        foreach (var ci in list)
                        {
                            var go = Make(group, ci.mesh.name, ci.mesh, mats[layer], layer);
                            go.transform.SetPositionAndRotation(ci.transform.GetColumn(3), ci.transform.rotation);
                            go.transform.localScale = ci.transform.lossyScale;
                        }
                    }
                }
                buckets.Clear();
            }

            static GameObject Make(Transform parent, string name, Mesh mesh, Material mat, int layer)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                bool solid = layer == LayerKit || layer == LayerStone;
                mr.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = layer != LayerRune && layer != LayerFlame;
                return go;
            }
        }

        // ───────────────────────── 짓기

        GameState state;
        DungeonPlan plan;
        Builder b;
        List<DungeonPlan.Torch> torches;
        Light sun;
        Volume volume;
        VolumeProfile profile;
        Material flameMat;
        Transform flameRoot;
        bool cameraSet;

        // 횃불 (가까운 몇 개만 실제 빛)
        readonly float[] nearest = new float[8];
        Light[] lights;
        Transform[] flames;
        Vector3[] flameScale;
        Vector3[] torchPos;
        float[] torchDist;

        public static DungeonView Build(GameState state, TerrainView terrain, Light sun, Transform parent)
        {
            var plan = DungeonPlan.For(state.Island);
            if (plan == null) return null;
            var go = new GameObject("Dungeon");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<DungeonView>();
            view.state = state;
            view.plan = plan;
            view.sun = sun;
            view.b = new Builder();
            view.torches = new List<DungeonPlan.Torch>(plan.Torches);   // 방 북쪽 벽 횃불 + (벽을 세우며) 통로 횃불
            view.flameMat = Plain("TorchFlame", new Color(3.4f, 1.3f, 0.3f), unlit: true);
            view.flameRoot = new GameObject("Flames").transform;
            view.flameRoot.SetParent(go.transform, false);

            DressTerrain(terrain, plan);
            view.BuildFloor();
            view.BuildWalls();
            view.BuildAlcoves();
            view.BuildRoomDecor();
            view.BuildTorches();
            var mats = new Material[Layers];
            mats[LayerFloor] = mats[LayerKit] = KitMaterial();
            mats[LayerStone] = Plain("DungeonStone", StoneColor);
            mats[LayerRune] = Plain("DungeonRune", RuneGlow, unlit: true);
            mats[LayerFlame] = view.flameMat;
            int count = view.b.Count;
            view.b.Flush(go.transform, mats);
            view.b = null;
            view.ApplyLook();
            Debug.Log($"[horango] 던전 꾸밈: 조각 {count}개 → 메시 {go.transform.childCount - 1}개, 벽감 {plan.Alcoves.Count}, 횃불 {view.lights.Length}");
            return view;
        }

        /// <summary>물을 숨기고, 지형은 돌판 밑(어두운 돌)과 바닥 밖(검은 허공) 두 색으로만 칠한다.</summary>
        static void DressTerrain(TerrainView terrain, DungeonPlan plan)
        {
            var root = terrain.Root.transform;
            var water = root.Find("Water");
            if (water != null) water.gameObject.SetActive(false);
            var sea = root.Find("SeaFloor")?.GetComponent<MeshRenderer>();
            if (sea != null && sea.sharedMaterial != null) sea.sharedMaterial.SetColor("_BaseColor", VoidColor);
            var ground = root.Find("Ground")?.GetComponent<MeshRenderer>();
            if (ground == null || ground.sharedMaterial == null) return;
            // 0.5m 한 점 (지형 메시 꼭짓점 간격과 같음, 칸 경계에 딱 맞게 점 그대로 확대)
            int size = Mathf.RoundToInt((plan.W + TerrainView.Margin * 2) * 2);
            var px = new Color32[size * size];
            Color32 mortar = MortarColor, dark = VoidColor;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = plan.Floor(Mathf.FloorToInt(-TerrainView.Margin + (x + 0.5f) * 0.5f), Mathf.FloorToInt(-TerrainView.Margin + (y + 0.5f) * 0.5f)) ? mortar : dark;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "DungeonGround", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ground.sharedMaterial.SetTexture("_BaseMap", tex);
            ground.sharedMaterial.SetColor("_BaseColor", Color.white);
        }

        static Matrix4x4 TRS(Vector3 pos, float yaw, Vector3 scale, Vector3 pivot) =>
            Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), scale) * Matrix4x4.Translate(-pivot);

        float Hash(int x, int z, int salt) => Noise.Hash01(x, z, plan.Seed + salt);

        /// <summary>돌바닥: 2×2칸이 비면 큰 판(2m), 아니면 작은 판(1m).</summary>
        void BuildFloor()
        {
            var large = Get(TileLarge);
            var used = new bool[plan.W * plan.H];
            for (int z = 0; z < plan.H; z++)
            for (int x = 0; x < plan.W; x++)
            {
                if (!plan.Floor(x, z) || used[z * plan.W + x]) continue;
                bool big = large != null && plan.Floor(x + 1, z) && plan.Floor(x, z + 1) && plan.Floor(x + 1, z + 1)
                    && !used[z * plan.W + x + 1] && Hash(x, z, 1) < 0.92f;
                float yaw = 90f * (int)(Hash(x, z, 2) * 4);
                var s = new Vector3(0.5f, 0.5f, 0.5f);
                if (big)
                {
                    used[z * plan.W + x] = used[z * plan.W + x + 1] = used[(z + 1) * plan.W + x] = used[(z + 1) * plan.W + x + 1] = true;
                    b.Add(LayerFloor, large, TRS(new Vector3(x + 1f, FloorY + 0.004f, z + 1f), yaw, s, new Vector3(large.B.center.x, large.B.max.y, large.B.center.z)));
                }
                else
                {
                    used[z * plan.W + x] = true;
                    var small = Get(TileSmall);
                    if (small == null) continue;
                    b.Add(LayerFloor, small, TRS(new Vector3(x + 0.5f, FloorY + 0.004f, z + 0.5f), yaw, s, new Vector3(small.B.center.x, small.B.max.y, small.B.center.z)));
                }
            }
        }

        /// <summary>
        /// 바닥 둘레를 따라 벽을 세운다. 동서로 뻗는 벽(북쪽 벽·남쪽 턱)이 모서리를 차지하고, 남북으로 뻗는 벽이 거기에 맞닿는다.
        /// </summary>
        void BuildWalls()
        {
            // 북쪽 벽 (바닥의 북쪽 칸) — 제 높이
            for (int z = 0; z < plan.H; z++)
            for (int x = 0; x < plan.W; x++)
            {
                if (!NorthCell(x, z)) continue;
                int xa = x;
                while (NorthCell(x + 1, z)) x++;
                // 볼록한 모서리는 이 벽이 한 칸 두께만큼 더 나가 메운다
                float a = xa - (Corner(xa - 1, z) ? SideThick : 0), c = x + 1 + (Corner(x + 1, z) ? SideThick : 0);
                float h = FloorNorthOf(xa, x, z + 1, 4) ? LowHeight : WallHeight;
                WallRun(new Vector3(a, FloorY, z + Thick * 0.5f), new Vector3(c, FloorY, z + Thick * 0.5f), h, 180f, x * 7 + z);
                if (x - xa + 1 >= 4 && plan.Hall((xa + x) / 2, z - 1) && h > 1f)
                    torches.Add(new DungeonPlan.Torch { Pos = new Vector3((xa + x + 1) * 0.5f, FloorY, z), Normal = Vector3.back });
            }
            // 남쪽 턱 (바닥의 남쪽 칸) — 낮게 (카메라 쪽이라 높으면 캐릭터를 가림)
            for (int z = 0; z < plan.H; z++)
            for (int x = 0; x < plan.W; x++)
            {
                if (!SouthCell(x, z)) continue;
                int xa = x;
                while (SouthCell(x + 1, z)) x++;
                float a = xa - (CornerS(xa - 1, z) ? SideThick : 0), c = x + 1 + (CornerS(x + 1, z) ? SideThick : 0);
                WallRun(new Vector3(a, FloorY, z + 1 - Thick * 0.5f), new Vector3(c, FloorY, z + 1 - Thick * 0.5f), LowHeight, 0f, x * 5 + z);
            }
            // 서쪽 벽(바닥이 동쪽)·동쪽 벽(바닥이 서쪽)
            for (int side = -1; side <= 1; side += 2)
            for (int x = 0; x < plan.W; x++)
            for (int z = 0; z < plan.H; z++)
            {
                if (!SideCell(x, z, side)) continue;
                int za = z;
                while (SideCell(x, z + 1, side)) z++;
                // 남쪽 끝: 그 칸에 북쪽 벽이 지나가면(바닥이 남쪽) 벽 두께만큼 비켜서 시작
                float a = plan.Floor(x, za - 1) ? za + Thick : za;
                float c = z + 1;
                if (c - a < 0.05f) continue;
                float cx = x + 0.5f;   // 칸을 꽉 채움 (side -1 = 서쪽 벽: 칸의 동쪽 면이 바닥)
                float yaw = side < 0 ? 90f : 270f;
                // 북쪽 끝 바로 너머가 바닥이면(통로 입구의 남쪽 벽) 끝 4m는 낮춰서 지나가는 캐릭터를 가리지 않게 (3m 벽은 40°에서 뒤 3.6m를 가림)
                bool floorNorth = plan.Floor(x, z + 1);
                float low = floorNorth ? Mathf.Min(4f, c - a) : 0;
                if (c - low - a > 0.05f)
                {
                    WallRun(new Vector3(cx, FloorY, a), new Vector3(cx, FloorY, c - low), WallHeight, yaw, x * 3 + za, SideThick);
                    if (c - low - a >= 5 && plan.Hall(x - side, (za + z) / 2))
                        torches.Add(new DungeonPlan.Torch { Pos = new Vector3(side < 0 ? x + 1 : x, FloorY, (a + c - low) * 0.5f), Normal = side < 0 ? Vector3.right : Vector3.left });
                }
                if (low > 0) WallRun(new Vector3(cx, FloorY, c - low), new Vector3(cx, FloorY, c), LowHeight, yaw, x * 3 + z, SideThick);
            }
        }

        bool NorthCell(int x, int z) => !plan.Floor(x, z) && plan.Floor(x, z - 1);
        bool SouthCell(int x, int z) => !plan.Floor(x, z) && plan.Floor(x, z + 1);
        bool SideCell(int x, int z, int side) => !plan.Floor(x, z) && plan.Floor(x - side, z);
        /// <summary>북쪽 벽 줄 끝의 볼록 모서리 칸: 바닥과 대각선으로만 닿는 빈칸.</summary>
        bool Corner(int x, int z) => !plan.Floor(x, z) && !plan.Floor(x, z - 1);
        bool CornerS(int x, int z) => !plan.Floor(x, z) && !plan.Floor(x, z + 1);

        bool FloorNorthOf(int xa, int xb, int z, int depth)
        {
            for (int dz = 0; dz < depth; dz++)
            for (int x = xa; x <= xb; x++)
                if (plan.Floor(x, z + dz)) return true;
            return false;
        }

        /// <summary>
        /// a→c 가운뎃줄을 따라 벽 조각을 늘어세운다. 1.5m 안팎 단위로 나눠 온 조각(2단위)·반 조각(1단위)을 쓰고,
        /// 길이를 살짝 늘이거나 줄여 칸에 딱 맞춘다.
        /// </summary>
        void WallRun(Vector3 a, Vector3 c, float height, float yaw, int salt, float thick = Thick)
        {
            float total = Vector3.Distance(a, c);
            if (total < 0.05f) return;
            var dir = (c - a) / total;
            int units = Mathf.Max(1, Mathf.RoundToInt(total / 1.5f));
            float unit = total / units, at = 0;
            for (int i = 0; units > 0; i++)
            {
                int take = units >= 2 ? 2 : 1;
                units -= take;
                float len = unit * take;
                // 낮은 턱·옆벽은 민무늬, 제 높이 북쪽 벽만 무늬(아치·붙은 기둥)를 섞는다
                string id = take == 1 ? WallHalf : height < 1f || thick != Thick ? WallFull : WallVariants[(int)(Hash(salt, i, 11) * WallVariants.Length) % WallVariants.Length];
                var p = Get(id) ?? Get(WallFull);
                if (p == null) return;
                var scale = new Vector3(len / p.B.size.x, height / p.B.size.y, thick);
                b.Add(LayerKit, p, TRS(a + dir * (at + len * 0.5f), yaw, scale, new Vector3(p.B.center.x, p.B.min.y, 0)));
                at += len;
            }
        }

        /// <summary>벽감: 전투방·보스방·입구는 돌관, 보물방·쉼터는 통·궤짝. 곁에 촛불.</summary>
        void BuildAlcoves()
        {
            foreach (var a in plan.Alcoves)
            {
                var mid = new Vector3(a.X + a.Len * 0.5f, FloorY, a.Z + 0.5f);
                bool storage = a.Kind == RoomKind.Treasure || a.Kind == RoomKind.Rest || (a.Kind == RoomKind.Battle && Hash(a.Salt, 0, 21) < 0.25f);
                if (storage)
                {
                    Prop(Barrel, mid + new Vector3(-0.5f, 0, 0.05f), Hash(a.Salt, 1, 21) * 360f, 0.42f);
                    Prop(Hash(a.Salt, 2, 21) < 0.5f ? Box : Keg, mid + new Vector3(0.42f, 0, 0.1f), 8f + Hash(a.Salt, 3, 21) * 20f, 0.45f);
                    if (a.Kind == RoomKind.Treasure) Prop(Coins, mid + new Vector3(-0.05f, 0, -0.3f), Hash(a.Salt, 4, 21) * 360f, 0.5f);
                }
                else Coffin(mid + new Vector3(0, 0, 0.05f), (Hash(a.Salt, 5, 21) - 0.5f) * 6f, Hash(a.Salt, 6, 21) < 0.3f);
                Candle(mid + new Vector3(a.Len * 0.5f - 0.18f, 0, -0.3f), a.Salt);
            }
        }

        void Prop(string id, Vector3 pos, float yaw, float scale)
        {
            var p = Get(id);
            if (p == null) return;
            b.Add(LayerKit, p, TRS(pos, yaw, Vector3.one * scale, new Vector3(p.B.center.x, p.B.min.y, p.B.center.z)));
        }

        /// <summary>돌관: 받침 + 몸통 + 뚜껑(가끔 비뚤게 밀려 있음), 뚜껑에 청록 룬 줄.</summary>
        void Coffin(Vector3 pos, float yaw, bool ajar)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            void Part(int layer, Vector3 local, Vector3 size, float extraYaw = 0)
            {
                b.Add(layer, UnitBox(), Matrix4x4.TRS(pos + rot * local, rot * Quaternion.Euler(0, extraYaw, 0), size));
            }
            Part(LayerStone, new Vector3(0, 0.05f, 0), new Vector3(1.86f, 0.10f, 0.80f));
            Part(LayerStone, new Vector3(0, 0.33f, 0), new Vector3(1.70f, 0.46f, 0.64f));
            var lid = ajar ? new Vector3(0.10f, 0.63f, -0.10f) : new Vector3(0, 0.63f, 0);
            float lidYaw = ajar ? 9f : 0;
            Part(LayerStone, lid, new Vector3(1.80f, 0.14f, 0.74f), lidYaw);
            var lrot = Quaternion.Euler(0, lidYaw, 0);
            Part(LayerRune, lid + lrot * new Vector3(0, 0.075f, 0), new Vector3(1.10f, 0.012f, 0.05f), lidYaw);
            for (int i = -1; i <= 1; i++)
                Part(LayerRune, lid + lrot * new Vector3(i * 0.36f, 0.075f, 0), new Vector3(0.05f, 0.012f, 0.26f - Mathf.Abs(i) * 0.08f), lidYaw);
        }

        void Candle(Vector3 pos, int salt)
        {
            var p = Get(Candles);
            if (p == null) return;
            const float s = 0.55f;
            float yaw = Hash(salt, 7, 21) * 360f;
            b.Add(LayerKit, p, TRS(pos, yaw, Vector3.one * s, new Vector3(p.B.center.x, p.B.min.y, p.B.center.z)));
            // 촛불 불꽃 (빛나는 작은 덩어리 — 실제 빛은 없음)
            b.Add(LayerFlame, Campfire.FlameMesh(), Matrix4x4.TRS(pos + Vector3.up * (p.B.size.y * s - 0.02f), Quaternion.identity, new Vector3(0.09f, 0.16f, 0.09f)));
        }

        /// <summary>방의 동·서쪽 벽: 위쪽 1/4 자리에 깃발·방패, 통로 입구가 없는 벽이면 아래쪽 1/4 자리에 횃불.</summary>
        void BuildRoomDecor()
        {
            foreach (var room in plan.Layout.Rooms)
            {
                int cx = Mathf.FloorToInt(room.Center.X), cz = Mathf.FloorToInt(room.Center.Z);
                int x0 = cx, x1 = cx, z0 = cz, z1 = cz;
                while (plan.Walk(x0 - 1, cz) && room.Contains(new Vec2(x0 - 0.5f, cz + 0.5f))) x0--;
                while (plan.Walk(x1 + 1, cz) && room.Contains(new Vec2(x1 + 1.5f, cz + 0.5f))) x1++;
                while (plan.Walk(cx, z0 - 1) && room.Contains(new Vec2(cx + 0.5f, z0 - 0.5f))) z0--;
                while (plan.Walk(cx, z1 + 1) && room.Contains(new Vec2(cx + 0.5f, z1 + 1.5f))) z1++;
                int tall = z1 - z0 + 1;
                for (int side = -1; side <= 1; side += 2)
                {
                    int wx = side < 0 ? x0 - 1 : x1 + 1;
                    float face = side < 0 ? x0 : x1 + 1;
                    int zq = z1 - Mathf.Max(1, tall / 4);
                    if (plan.Floor(wx, zq) || plan.Floor(wx, zq + 1) || plan.Floor(wx, zq - 1)) continue;
                    bool banner = (room.Index + (side < 0 ? 0 : 1)) % 2 == 0;
                    var normal = side < 0 ? Vector3.right : Vector3.left;
                    WallMount(banner ? Banner : Hash(room.Index, side, 31) < 0.4f ? ShieldBroken : Shield,
                        new Vector3(face, FloorY, zq + 0.5f), normal, banner ? 0f : 1.75f, banner ? 0.72f : 0.6f, banner ? 0.5f : 0f);
                    // 입구가 뚫린 벽은 입구 남쪽이 낮은 턱이라 횃불을 걸 데가 없다
                    bool opening = false;
                    for (int z = z0; z <= z1; z++) opening |= plan.Floor(wx, z);
                    if (!opening && tall >= 8) torches.Add(new DungeonPlan.Torch { Pos = new Vector3(face, FloorY, z0 + Mathf.Max(2, tall / 4) + 0.5f), Normal = normal });
                }
            }
        }

        /// <summary>벽면에 붙는 조각 (모델의 +Z가 방 안쪽). faceZ = 모델에서 벽면이 있는 z.</summary>
        void WallMount(string id, Vector3 wallPoint, Vector3 normal, float height, float scale, float faceZ)
        {
            var p = Get(id);
            if (p == null) return;
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            b.Add(LayerKit, p, TRS(wallPoint + Vector3.up * height, yaw, Vector3.one * scale, new Vector3(0, 0, faceZ)));
        }

        void BuildTorches()
        {
            int n = torches.Count;
            lights = new Light[n];
            flames = new Transform[n];
            flameScale = new Vector3[n];
            torchPos = new Vector3[n];
            torchDist = new float[n];
            var mount = Get(TorchMount);
            for (int i = 0; i < n; i++)
            {
                var t = torches[i];
                const float h = 1.55f, s = 0.85f;
                WallMount(TorchMount, t.Pos, t.Normal, h, s, 0f);
                float top = mount != null ? mount.B.max.y * s : 0.55f, reach = mount != null ? mount.B.max.z * s * 0.72f : 0.4f;
                var head = t.Pos + Vector3.up * (h + top - 0.06f) + t.Normal * reach;

                var fg = new GameObject("Flame" + i);
                fg.transform.SetParent(flameRoot, false);
                fg.transform.position = head;
                fg.transform.localScale = flameScale[i] = new Vector3(0.2f, 0.38f, 0.2f);
                fg.AddComponent<MeshFilter>().sharedMesh = Campfire.FlameMesh();
                var mr = fg.AddComponent<MeshRenderer>();
                mr.sharedMaterial = flameMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                flames[i] = fg.transform;

                var lg = new GameObject("Glow" + i);
                lg.transform.SetParent(flameRoot, false);
                lg.transform.position = torchPos[i] = head + t.Normal * 0.45f + Vector3.up * 0.25f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.58f, 0.25f);
                l.range = 9f;
                l.intensity = 0;
                l.shadows = LightShadows.None;
                l.enabled = false;
                lights[i] = l;
            }
            UpdateTorches(0f);
        }

        // ───────────────────────── 빛·분위기

        /// <summary>
        /// 던전 전용 분위기: 차갑고 어두운 바탕 + 횃불의 따뜻한 빛. Look.Setup 이 지역을 옮길 때마다 값을 새로 넣으므로
        /// 여기서 덮어쓴 것은 던전을 나가면 저절로 되돌아간다 (따로 더한 후처리만 OnDestroy 에서 지움).
        /// </summary>
        void ApplyLook()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = TerrainView.Hex("7C869A");
            RenderSettings.ambientEquatorColor = TerrainView.Hex("646C7C");
            RenderSettings.ambientGroundColor = TerrainView.Hex("3C3F48");
            RenderSettings.fogColor = VoidColor;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 75f;
            if (sun != null)
            {
                // 해가 아니라 위에서 비스듬히 떨어지는 찬 빛 — 캐릭터와 적이 묻히지 않을 만큼만
                sun.color = TerrainView.Hex("E2E6F0");
                sun.intensity = 0.6f;
                sun.transform.rotation = Quaternion.Euler(58f, -16f, 0f);
                sun.shadowStrength = 0.6f;
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "DungeonLook";
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.7f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.36f);
            vig.smoothness.Override(0.5f);
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20;
            volume.sharedProfile = profile;
        }

        void OnDestroy()
        {
            Kill(profile);
            Kill(flameMat);
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void Update() => Tick(Time.time, cameraSet ? null : Camera.main);

        /// <summary>매 프레임: 횃불 빛·불꽃. 카메라를 주면 바탕을 허공 색으로 (에디터 사진 도구도 부른다).</summary>
        public void Tick(float time, Camera cam = null)
        {
            if (cam != null) { cam.backgroundColor = VoidColor; cameraSet = true; }
            UpdateTorches(time);
        }

        /// <summary>
        /// 횃불은 많아도 실제 빛은 주인공에게 가까운 몇 개만 (모바일은 물체 하나에 빛 4개까지라 3개, PC는 6개).
        /// 순서가 바뀔 때 툭 켜지지 않게, 차례 밖 첫 횃불과의 거리 차로 밝기를 서서히 바꾼다.
        /// </summary>
        void UpdateTorches(float time)
        {
            if (lights == null || lights.Length == 0 || state == null) return;
            var pp = state.PlayerPos;
            int n = lights.Length, live = Application.isMobilePlatform ? 3 : 6;
            for (int k = 0; k <= live; k++) nearest[k] = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float dx = torchPos[i].x - pp.X, dz = torchPos[i].z - pp.Z;
                float d = torchDist[i] = Mathf.Sqrt(dx * dx + dz * dz);
                // 가까운 순으로 live+1 개까지 끼워 넣기
                for (int k = 0; k <= live; k++)
                {
                    if (d >= nearest[k]) continue;
                    for (int j = live; j > k; j--) nearest[j] = nearest[j - 1];
                    nearest[k] = d;
                    break;
                }
            }
            float cut = nearest[live];
            for (int i = 0; i < n; i++)
            {
                float d = torchDist[i];
                float w = Mathf.Clamp01((cut - d) / 2f) * Mathf.Clamp01((26f - d) / 5f);
                float flick = Mathf.PerlinNoise(time * 6f + i * 7.3f, 0.4f);
                var l = lights[i];
                bool on = w > 0.01f;
                if (l.enabled != on) l.enabled = on;
                if (on) l.intensity = (3.6f + flick * 1.2f) * w;
                if (d < 30f)
                {
                    var fs = flameScale[i];
                    flames[i].localScale = new Vector3(fs.x * (0.92f + flick * 0.14f), fs.y * (0.8f + flick * 0.4f), fs.z * (0.92f + flick * 0.14f));
                }
            }
        }

        /// <summary>무덤 문 옆 칸을 막는 돌벽 — 던전 벽과 같은 조각·색 (<see cref="BuildingView"/>가 부른다).</summary>
        public static GameObject DoorWall(Transform parent, Vector3 pos)
        {
            var go = new GameObject("grave_wall");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = Get(WallHalf);
            var mat = KitMaterial();
            if (p == null || mat == null) return go;
            // 문은 통로를 남북으로 가로지른다 → 벽 길이(모델 X)를 남북으로 1칸
            var m = TRS(Vector3.zero, 90f, new Vector3(1.02f / p.B.size.x, 2.6f / p.B.size.y, 0.6f), new Vector3(p.B.center.x, p.B.min.y, 0));
            for (int i = 0; i < p.Meshes.Length; i++)
            {
                var part = new GameObject(p.Meshes[i].name);
                part.transform.SetParent(go.transform, false);
                var pm = m * p.Local[i];
                part.transform.localPosition = pm.GetColumn(3);
                part.transform.localRotation = pm.rotation;
                part.transform.localScale = pm.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = p.Meshes[i];
                part.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return go;
        }
    }
}
