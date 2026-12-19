using Horango.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horango.World
{
    /// <summary>
    /// 섬 지형을 그린다: 높낮이가 있는 메시 + 지역별로 자연스럽게 섞인 색 텍스처 + 바다.
    /// 칸(1m)은 판정에만 쓰고, 화면은 0.5m 간격 높이와 4px/m 색으로 그려 칸 모양이 드러나지 않게 한다.
    /// </summary>
    public sealed class TerrainView
    {
        public const float Step = 0.5f;      // 메시 꼭짓점 간격 (m)
        public const int TexPerMeter = 4;    // 색 텍스처 해상도
        public const float Margin = 14f;     // 섬 지도 바깥으로 더 그리는 바다 바닥

        readonly float x0, z0;
        readonly int n;                      // 한 변 꼭짓점 수
        readonly float[] heights;

        public GameObject Root { get; private set; }

        readonly RegionLook look;            // 이 지역의 화면 값 (던전·표에 없는 지역은 null)

        TerrainView(Island island)
        {
            look = RegionLook.For(island.Region);
            if (look != null) P = look.Ground;
            x0 = -Margin;
            z0 = -Margin;
            float span = island.Field.Size + Margin * 2;
            n = Mathf.RoundToInt(span / Step) + 1;
            heights = new float[n * n];
        }

        /// <summary>메시와 똑같이 보간한 땅 높이 (캐릭터 발 높이용).</summary>
        public float HeightAt(float x, float z)
        {
            float gx = Mathf.Clamp((x - x0) / Step, 0, n - 1.001f);
            float gz = Mathf.Clamp((z - z0) / Step, 0, n - 1.001f);
            int ix = (int)gx, iz = (int)gz;
            float fx = gx - ix, fz = gz - iz;
            float h00 = heights[iz * n + ix], h10 = heights[iz * n + ix + 1];
            float h01 = heights[(iz + 1) * n + ix], h11 = heights[(iz + 1) * n + ix + 1];
            // 메시 삼각형 나눔(00-01-11 / 00-11-10)과 같게
            if (fx > fz) return h00 + (h10 - h00) * fx + (h11 - h10) * fz;
            return h00 + (h11 - h01) * fx + (h01 - h00) * fz;
        }

        public static TerrainView Build(Island island, Transform parent)
        {
            var view = new TerrainView(island);
            view.Root = new GameObject("Terrain");
            view.Root.transform.SetParent(parent, false);
            view.BuildGround(island);
            view.BuildSea(island);
            return view;
        }

        void BuildGround(Island island)
        {
            var field = island.Field;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            float span = (n - 1) * Step;
            var dungeon = DungeonPlan.For(island);   // 던전이면 칸에 딱 맞는 평평한 바닥 (색·벽은 DungeonView)
            for (int iz = 0; iz < n; iz++)
            for (int ix = 0; ix < n; ix++)
            {
                float x = x0 + ix * Step, z = z0 + iz * Step;
                float h = dungeon != null ? dungeon.HeightAt(x, z) : field.Height(x, z);
                // 땅 위에는 잔물결 같은 미세 굴곡을 더해 평평한 판 느낌을 줄인다
                if (h > 0.1f && dungeon == null) h += Noise.Perlin(x * 0.6f, z * 0.6f, field.Seed + 40) * 0.05f;
                heights[iz * n + ix] = h;
                verts[iz * n + ix] = new Vector3(x, h, z);
                uvs[iz * n + ix] = new Vector2((x - x0) / span, (z - z0) / span);
            }
            var tris = new int[(n - 1) * (n - 1) * 6];
            int t = 0;
            for (int iz = 0; iz < n - 1; iz++)
            for (int ix = 0; ix < n - 1; ix++)
            {
                int a = iz * n + ix, b = a + 1, c = a + n, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = d;
                tris[t++] = a; tris[t++] = d; tris[t++] = b;
            }
            var mesh = new Mesh { name = "IslandGround", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Ground");
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Resources.Load<Material>("Materials/Ground")) { name = "IslandGround" };
            if (dungeon == null)
            {
                var color = BuildColorMap(island, span, out var splat);
                var painted = Look.Painted ? PaintedGround(color, splat) : null;
                if (painted != null) mat = painted;
                else mat.SetTexture("_BaseMap", color);
            }
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        // 바닥 색은 GroundPalette(기본 = 마을의 밝고 따뜻한 저채도 톤), 지역마다 다른 색은 RegionLook 표에서.
        GroundPalette P = GroundPalette.Default;

        // "그림 세상" 바닥 질감: 섞기 지도 채널 순서(풀 = 바탕, R 숲 · G 바위 · B 흙/모래 · A 재)와 질감의 평균색(선형).
        // 출처는 docs/LICENSES.md (Poly Haven CC0).
        static readonly (string file, Vector4 mean)[] GroundLayers =
        {
            ("grass", new Vector4(0.2918f, 0.2482f, 0.1198f, 1f)),
            ("forest", new Vector4(0.0422f, 0.0219f, 0.0080f, 1f)),
            ("rock", new Vector4(0.1907f, 0.1627f, 0.1321f, 1f)),
            ("dirt", new Vector4(0.2841f, 0.2324f, 0.1368f, 1f)),
            ("ash", new Vector4(0.1567f, 0.1166f, 0.0834f, 1f)),
        };
        /// <summary>질감 한 장이 덮는 땅 길이 (m).</summary>
        public const float GroundTileMeters = 5f;
        /// <summary>바닥만 어둡게 — 화면 전체를 어둡게 하면 캐릭터까지 묻히므로 바닥 색에 곱한다.</summary>
        static readonly Color GroundTint = new Color(0.8f, 0.82f, 0.8f, 1f);

        /// <summary>질감 바닥 재질. 셰이더나 질감이 없으면 null (그러면 예전 색 바닥 그대로).</summary>
        static Material PaintedGround(Texture2D color, Texture2D splat)
        {
            var shader = Resources.Load<Shader>("Shaders/HorangoGround");
            if (shader == null || !shader.isSupported) return null;
            var mat = new Material(shader) { name = "IslandGroundPainted" };
            mat.SetTexture("_BaseMap", color);
            mat.SetTexture("_SplatMap", splat);
            for (int i = 0; i < GroundLayers.Length; i++)
            {
                var tex = Resources.Load<Texture2D>("Textures/ground/" + GroundLayers[i].file);
                if (tex == null) return null;
                mat.SetTexture("_Tex" + i, tex);
                mat.SetVector("_Mean" + i, GroundLayers[i].mean);
            }
            mat.SetFloat("_Tile", 1f / GroundTileMeters);
            mat.SetFloat("_Detail", 0.8f);
            mat.SetColor("_Tint", GroundTint);
            return mat;
        }

        Texture2D BuildColorMap(Island island, float span, out Texture2D splatMap)
        {
            var field = island.Field;
            var region = island.Region;
            // 표에 있는 지역은 색 한 벌(P)을 통째로 쓰고, 없는 지역(던전 등)만 예전처럼 Tint 를 섞는다
            float tintAmount = look == null && !string.IsNullOrEmpty(region?.Tint) ? region.TintAmount : 0;
            var tint = tintAmount > 0 ? Hex(region.Tint) : Color.white;
            int size = Mathf.RoundToInt(span * TexPerMeter);
            var px = new Color32[size * size];
            var sp = Look.Painted ? new Color32[size * size] : null;   // 섞기 지도 (질감 바닥일 때만)
            float k = span / size;
            int seed = field.Seed;
            for (int py = 0; py < size; py++)
            for (int pxi = 0; pxi < size; pxi++)
            {
                float x = x0 + (pxi + 0.5f) * k, z = z0 + (py + 0.5f) * k;
                var s = field.Sample(x, z);
                float fine = Noise.Perlin(x * 1.7f, z * 1.7f, seed + 50);
                float mid = Noise.Fbm(x * 0.22f, z * 0.22f, seed + 51, 3);

                Color c;
                if (s.Height < 0.04f)
                {
                    // 물속 바닥: 얕은 곳은 청록 모래, 깊은 곳은 짙은 파랑
                    float depth = Mathf.Clamp01(-s.Height / 2.2f);
                    c = Color.Lerp(P.Shallow, P.Deep, Mathf.SmoothStep(0, 1, depth));
                    c = Color.Lerp(c, P.WetSand, Mathf.Clamp01((s.Height + 0.15f) / 0.19f) * 0.7f);
                    if (sp != null) sp[py * size + pxi] = new Color32(0, 0, 255, 0);   // 물속 = 흙·모래 질감
                }
                else
                {
                    c = Color.Lerp(P.Grass, mid > 0 ? P.GrassLight : P.GrassDark, Mathf.Clamp01(Mathf.Abs(mid) * 1.8f));
                    float patch = Noise.Fbm(x * 0.06f, z * 0.06f, seed + 52, 3);
                    c = Color.Lerp(c, P.DryGrass, Smooth(0.15f, 0.55f, patch) * 0.45f);     // 군데군데 마른 풀빛
                    c = Color.Lerp(c, P.GrassDark * 0.9f, Smooth(0.2f, 0.55f, -patch) * 0.4f); // 군데군데 짙은 풀빛
                    c = Color.Lerp(c, Color.Lerp(P.ForestFloor, P.Moss, Mathf.Clamp01(mid + 0.5f)), Smooth(0.25f, 0.75f, s.Forest));
                    c = Color.Lerp(c, Color.Lerp(P.RockGround, P.RockGrass, Mathf.Clamp01(-mid * 1.5f)), Smooth(0.3f, 0.7f, s.Rock));
                    c = Color.Lerp(c, Color.Lerp(P.Ash, P.AshDark, Mathf.Clamp01(mid + 0.5f)), Smooth(0.3f, 0.7f, s.Bad));
                    float dirt = Mathf.Max(Smooth(0.3f, 0.75f, s.Path), Smooth(0.25f, 0.7f, s.Camp));
                    c = Color.Lerp(c, Color.Lerp(P.Dirt, P.DirtDark, Mathf.Clamp01(fine * 0.8f + 0.3f)), dirt);
                    float sand = 1f - Smooth(0.04f, 0.11f, s.Land + fine * 0.01f);
                    if (s.Pond > 0.02f) sand = Mathf.Max(sand * 0.3f, 0);
                    c = Color.Lerp(c, Color.Lerp(P.WetSand, P.Sand, Smooth(0.04f, 0.4f, s.Height)), sand);
                    // 물가 바로 위는 젖은 띠
                    c = Color.Lerp(c, P.WetSand * 0.92f, (1f - Smooth(0.04f, 0.12f, s.Height)) * 0.6f);
                    if (tintAmount > 0) c = Color.Lerp(c, tint, tintAmount * (1f - dirt * 0.5f));
                    if (sp != null)
                        sp[py * size + pxi] = new Color32(
                            (byte)(Smooth(0.25f, 0.75f, s.Forest) * 255f),
                            (byte)(Smooth(0.3f, 0.7f, s.Rock) * 255f),
                            (byte)(Mathf.Max(dirt, sand) * 255f),
                            (byte)(Smooth(0.3f, 0.7f, s.Bad) * 255f));
                }
                float shade = 1f + fine * 0.07f + Noise.Perlin(x * 4.3f, z * 4.3f, seed + 53) * 0.04f;
                c = new Color(c.r * shade, c.g * shade, c.b * shade, 1);
                px[py * size + pxi] = c;
            }
            DarkenUnderNodes(island, px, size, k);

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "IslandColor", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            splatMap = null;
            if (sp != null)
            {
                splatMap = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "IslandSplat", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                splatMap.SetPixels32(sp);
                splatMap.Apply(true, false);
            }
            return tex;
        }

        /// <summary>나무·바위 밑동 주변을 살짝 어둡게 (땅에 붙어 보이게).</summary>
        void DarkenUnderNodes(Island island, Color32[] px, int size, float k)
        {
            foreach (var node in island.Nodes)
            {
                float r = node.Kind.StartsWith("tree") ? 1.5f : 0.9f;
                int cx = Mathf.RoundToInt((node.X - x0) / k), cz = Mathf.RoundToInt((node.Z - z0) / k);
                int rp = Mathf.CeilToInt(r / k);
                for (int dz = -rp; dz <= rp; dz++)
                for (int dx = -rp; dx <= rp; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= size || iz >= size) continue;
                    float d = Mathf.Sqrt(dx * dx + dz * dz) * k / r;
                    if (d >= 1) continue;
                    float f = 1f - 0.28f * (1f - d * d);
                    var p = px[iz * size + ix];
                    px[iz * size + ix] = new Color32((byte)(p.r * f), (byte)(p.g * f), (byte)(p.b * f), 255);
                }
            }
        }

        void BuildSea(Island island)
        {
            // 섬 지도 밖 먼바다 바닥 (지형 메시 가장자리와 같은 깊이)
            var floor = new GameObject("SeaFloor");
            floor.transform.SetParent(Root.transform, false);
            floor.AddComponent<MeshFilter>().sharedMesh = Quad(800f);
            var fm = new Material(Resources.Load<Material>("Materials/Ground")) { name = "SeaFloor" };
            fm.SetColor("_BaseColor", P.Deep);
            floor.AddComponent<MeshRenderer>().sharedMaterial = fm;
            floor.transform.position = new Vector3(island.Field.Size / 2f, -3.02f, island.Field.Size / 2f);

            var water = new GameObject("Water");
            water.transform.SetParent(Root.transform, false);
            water.AddComponent<MeshFilter>().sharedMesh = Quad(800f);
            var wr = water.AddComponent<MeshRenderer>();
            wr.sharedMaterial = Resources.Load<Material>("Materials/Water");
            if (look != null && wr.sharedMaterial != null)
            {
                var wm = new Material(wr.sharedMaterial);   // 지역 물빛·탁한 정도 (원본 재질은 그대로)
                if (wm.HasProperty("_BaseColor")) wm.SetColor("_BaseColor", look.Water);
                wr.sharedMaterial = wm;
            }
            else if (!string.IsNullOrEmpty(island.Region?.Water) && wr.sharedMaterial != null)
            {
                var wm = new Material(wr.sharedMaterial);   // 지역 물빛 (원본 재질은 그대로)
                var wc = Hex(island.Region.Water);
                if (wm.HasProperty("_BaseColor")) wc.a = wm.GetColor("_BaseColor").a;
                if (wm.HasProperty("_BaseColor")) wm.SetColor("_BaseColor", wc);
                wr.sharedMaterial = wm;
            }
            wr.shadowCastingMode = ShadowCastingMode.Off;
            water.transform.position = new Vector3(island.Field.Size / 2f, 0f, island.Field.Size / 2f);
        }

        static Mesh Quad(float size)
        {
            float h = size / 2;
            var m = new Mesh { name = "Quad" + size };
            m.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
    }
}
