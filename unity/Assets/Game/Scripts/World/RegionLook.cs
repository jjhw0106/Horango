using System.Collections.Generic;
using Horango.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horango.World
{
    /// <summary>땅 색 한 벌. 기본값 = 마을(밝고 따뜻한 저채도 초록 — 화면 전체가 쨍한 초록이 되지 않게).</summary>
    public sealed class GroundPalette
    {
        public static readonly GroundPalette Default = new GroundPalette();

        public Color Grass = H("7C9C4A"), GrassLight = H("94AD57"), GrassDark = H("688A43");
        public Color DryGrass = H("A5A35C");
        public Color ForestFloor = H("5D7F3B"), Moss = H("4E7034");
        public Color RockGround = H("8E8C78"), RockGrass = H("7F9055");
        public Color Ash = H("8A7B6A"), AshDark = H("6E6258");
        public Color Dirt = H("B39367"), DirtDark = H("957650");
        public Color Sand = H("E6D3A0"), WetSand = H("CDB884");
        /// <summary>물속 바닥 (얕은 곳 / 깊은 곳·먼바다).</summary>
        public Color Shallow = H("7CCDBD"), Deep = H("2F6E8C");

        static Color H(string hex) => TerrainView.Hex(hex);
    }

    /// <summary>공중에 떠다니는 가벼운 입자 한 종류 (반딧불·재·불티). 주인공 둘레 상자 안에서만 생긴다.</summary>
    public sealed class MoteDef
    {
        public string Name;
        /// <summary>Materials/Fire = 빛나는 점(더하기 섞기), Materials/Chip = 불투명 조각.</summary>
        public string Material = "Materials/Fire";
        /// <summary>재질 색 (1보다 크면 빛 번짐으로 빛남).</summary>
        public Color Glow = Color.white;
        public Color ColorA = Color.white, ColorB = Color.white;
        /// <summary>화면에 떠 있는 개수 (모바일을 생각해 수십 개).</summary>
        public int Count = 30;
        public float SizeMin = 0.06f, SizeMax = 0.12f;
        public float LifeMin = 4f, LifeMax = 7f;
        /// <summary>생기는 높이 (주인공 발 기준, m).</summary>
        public float YMin = 0.3f, YMax = 2.4f;
        /// <summary>한쪽으로 흐르는 속도 (m/s, y가 음수면 내려앉음)와 제멋대로 흔들리는 세기.</summary>
        public Vector3 Drift;
        public float Wander = 0.3f;
        /// <summary>살아 있는 동안 깜빡임 (반딧불).</summary>
        public bool Blink;
    }

    /// <summary>
    /// 야외 지역마다 다른 화면 값 한 벌: 해·주변광·안개·색 보정, 땅·물 색, 풀·나무·돌 색과 풀 양, 떠다니는 입자.
    /// 지역 색·분위기는 여기 표(<see cref="Table"/>) 한 곳에서만 만진다 — 지역 id(game_data.json 의 Regions)로 찾는다.
    /// 던전과 표에 없는 지역은 null → 예전 방식(RegionDef 의 Tint·Fog·Water·Light) 그대로.
    /// 낮밤이 생기면 그 시각의 해·주변광 색에 이 값을 곱해 쓴다(지금은 시간 변화가 없어 그대로 씀).
    /// </summary>
    public sealed class RegionLook
    {
        // 조명
        public Color Sun = H("FFE9CC");
        public float SunIntensity = 1.35f;
        public float ShadowStrength = 0.78f;
        public Color AmbientSky = H("A9C3D6") * 1.05f, AmbientEquator = H("9DAA8C"), AmbientGround = H("6B6450");

        // 안개: 주인공(카메라 초점)보다 FogNear m 뒤에서 시작해 FogFar m 뒤에서 꽉 찬다. 카메라 각도·거리를 바꿔도 같은 느낌.
        public Color Fog = Look.DefaultFog;
        public float FogNear = 17f, FogFar = 78f;

        // 색 보정 (후처리는 원래 켜져 있어 값만 바꾸는 건 비용이 없다)
        public Color Filter = Color.white;
        public float Saturation = 2f, Temperature = 6f, Exposure = 0.35f;

        // 땅·물
        public GroundPalette Ground = GroundPalette.Default;
        /// <summary>물 재질 색 (알파 = 탁한 정도).</summary>
        public Color Water = new Color(0.2f, 0.56f, 0.66f, 0.58f);

        // 풀·나무·돌 모델에 곱하는 색 (흰색 = 그대로). 적·주인공·건물은 건드리지 않는다.
        public Color Plants = Color.white, Trees = Color.white, Stones = Color.white;
        // 장식 양 배수: 짧은 풀·클로버 / 키 큰 풀·고사리·버섯·덤불 / 꽃 / 자갈 / 용암 틈
        public float Grass = 1f, Tall = 1f, Flowers = 1f, Pebbles = 1f, Vents = 1f;

        public MoteDef[] Motes = new MoteDef[0];

        // ───────────────────────── 지역 표
        static readonly Dictionary<string, RegionLook> Table = new Dictionary<string, RegionLook>
        {
            // 마을·서리풀 들판: 밝고 따뜻한 초록 (기준). 꽃이 많고 안개는 거의 없음.
            [GameData.VillageId] = new RegionLook(),

            // 뼈 골짜기 늪: 탁한 녹갈색 땅, 어두운 청록 물, 흐린 하늘의 차가운 빛, 옅은 안개, 반딧불.
            ["bonevale"] = new RegionLook
            {
                Sun = H("E6EBE2"), SunIntensity = 1.2f, ShadowStrength = 0.6f,
                AmbientSky = H("BFD0D2") * 1.3f, AmbientEquator = H("A8B4A6") * 1.15f, AmbientGround = H("6A705E"),
                Fog = H("A9BAB0"), FogNear = 3f, FogFar = 36f,
                Filter = H("F0FBF6"), Saturation = -10f, Temperature = -9f, Exposure = 0.32f,
                Ground = new GroundPalette
                {
                    Grass = H("776C42"), GrassLight = H("857A49"), GrassDark = H("645F3B"),
                    DryGrass = H("86744A"),
                    ForestFloor = H("556038"), Moss = H("485634"),
                    RockGround = H("85877A"), RockGrass = H("767D5C"),
                    Ash = H("7A7268"), AshDark = H("665F58"),
                    Dirt = H("7F5F45"), DirtDark = H("664D3A"),
                    Sand = H("8E8562"), WetSand = H("726D52"),
                    Shallow = H("4E7F74"), Deep = H("1F4A4E"),
                },
                Water = new Color(0.14f, 0.33f, 0.30f, 0.74f),
                Plants = H("D8D49C"), Trees = H("DDA8C4"), Stones = H("C9D2C6"),
                Grass = 0.8f, Tall = 2.2f, Flowers = 0.12f, Pebbles = 0.8f,
                Motes = new[]
                {
                    new MoteDef { Name = "Fireflies", Glow = new Color(1.5f, 2.3f, 0.7f), ColorA = H("E6FF9A"), ColorB = H("B8F06A"),
                        Count = 44, SizeMin = 0.12f, SizeMax = 0.2f, LifeMin = 4f, LifeMax = 7f, YMin = 0.4f, YMax = 2.2f,
                        Drift = new Vector3(0.08f, 0.03f, 0f), Wander = 0.35f, Blink = true },
                },
            },

            // 잿불 산: 잿빛·검붉은 땅, 메마른 풀, 붉은 기 도는 빛, 멀리 붉은 안개, 날리는 재와 불티.
            ["emberpeak"] = new RegionLook
            {
                Sun = H("FFE0C8"), SunIntensity = 1.35f, ShadowStrength = 0.8f,
                AmbientSky = H("D2BCB4") * 1.1f, AmbientEquator = H("B89888"), AmbientGround = H("7A5546"),
                Fog = H("B4664A"), FogNear = 5f, FogFar = 52f,
                Filter = H("FFFAF6"), Saturation = -6f, Temperature = 4f, Exposure = 0.32f,
                Ground = new GroundPalette
                {
                    Grass = H("7A7672"), GrassLight = H("888480"), GrassDark = H("686462"),
                    DryGrass = H("8A7E6C"),
                    ForestFloor = H("6A6458"), Moss = H("5E5A4E"),
                    RockGround = H("5E5A58"), RockGrass = H("6A6460"),
                    Ash = H("6A605E"), AshDark = H("50403C"),
                    Dirt = H("6F6660"), DirtDark = H("5C5450"),
                    Sand = H("9A8E80"), WetSand = H("7C7268"),
                    Shallow = H("5E7C82"), Deep = H("2A4658"),
                },
                Water = new Color(0.22f, 0.36f, 0.42f, 0.66f),
                Plants = H("F2C27A"), Trees = H("F0B4A8"), Stones = H("C4B8B4"),
                Grass = 0.4f, Tall = 0.35f, Flowers = 0f, Pebbles = 1.6f, Vents = 2.5f,
                Motes = new[]
                {
                    new MoteDef { Name = "Ash", Material = "Materials/Chip", Glow = Color.white, ColorA = H("B9B2AC"), ColorB = H("6E6763"),
                        Count = 56, SizeMin = 0.06f, SizeMax = 0.11f, LifeMin = 5f, LifeMax = 8f, YMin = 0.5f, YMax = 5f,
                        Drift = new Vector3(0.7f, -0.45f, 0.15f), Wander = 0.3f },
                    new MoteDef { Name = "Embers", Glow = new Color(2.6f, 1.0f, 0.3f), ColorA = H("FFC070"), ColorB = H("FF7A30"),
                        Count = 18, SizeMin = 0.07f, SizeMax = 0.12f, LifeMin = 2.5f, LifeMax = 4.5f, YMin = 0.2f, YMax = 2f,
                        Drift = new Vector3(0.5f, 0.55f, 0.1f), Wander = 0.5f },
                },
            },
        };

        /// <summary>이 지역의 화면 값. 던전·표에 없는 지역·null 은 null (예전 방식 그대로).</summary>
        public static RegionLook For(RegionDef region)
        {
            if (region == null || region.Dungeon || string.IsNullOrEmpty(region.Id)) return null;
            return Table.TryGetValue(region.Id, out var look) ? look : null;
        }

        static Color H(string hex) => TerrainView.Hex(hex);

        // ───────────────────────── 조명·안개·색 보정

        /// <summary>Look.Setup 이 기본값을 넣은 뒤 부른다: 이 지역 값으로 덮어쓴다.</summary>
        public void Apply(Light sun, VolumeProfile profile)
        {
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.fogColor = Fog;
            if (sun != null)
            {
                sun.color = Sun;
                sun.intensity = SunIntensity;
                sun.shadowStrength = ShadowStrength;
            }
            if (profile == null) return;
            if (profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
            {
                ca.postExposure.Override(Exposure);
                ca.saturation.Override(Saturation);
                ca.colorFilter.Override(Filter);
            }
            if (profile.TryGet<UnityEngine.Rendering.Universal.WhiteBalance>(out var wb)) wb.temperature.Override(Temperature);
        }

        // ───────────────────────── 풀·나무·돌 색과 양

        /// <summary>장식 모델(id)의 양 배수.</summary>
        public float Density(string model)
        {
            if (model.Contains("flower")) return Flowers;
            if (model.Contains("pebble")) return Pebbles;
            if (model.Contains("vent")) return Vents;
            if (model.Contains("_tall") || model.Contains("fern") || model.Contains("plant_") || model.Contains("mushroom") || model.Contains("bush")) return Tall;
            if (model.Contains("grass") || model.Contains("clover")) return Grass;
            return 1f;
        }

        /// <summary>장식·캘 것 모델(id)에 곱할 색. 용암 틈처럼 스스로 빛나는 것은 그대로.</summary>
        public Color TintOf(string model)
        {
            if (model.Contains("vent") || model.Contains("lava")) return Color.white;
            if (model.Contains("tree")) return Trees;
            if (model.Contains("pebble") || model.Contains("rock") || model.Contains("boulder") || model.Contains("ore")) return Stones;
            return Plants;
        }

        static readonly Dictionary<(Material, Color), Material> tinted = new Dictionary<(Material, Color), Material>();
        static readonly string[] ColorProps = { "baseColorFactor", "_BaseColor", "_Color" };

        /// <summary>
        /// 모델 색에 tint 를 곱한다. 같은 재질·같은 색은 복사본 하나를 같이 써서(수천 포기가 한 재질) 묶어 그리기가 깨지지 않는다.
        /// </summary>
        public static void Tint(GameObject go, Color tint)
        {
            if (go == null || tint == Color.white) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!tinted.TryGetValue((src, tint), out var m) || m == null)
                    {
                        m = new Material(src) { name = src.name };
                        foreach (var p in ColorProps)
                            if (m.HasProperty(p)) m.SetColor(p, m.GetColor(p) * tint);
                        tinted[(src, tint)] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }
    }

    /// <summary>
    /// 지역의 떠다니는 입자(반딧불·재·불티). 주인공(카메라 초점)을 따라다니는 상자 안에서 조금씩 생겨 흘러간다.
    /// </summary>
    public sealed class RegionAmbience : MonoBehaviour
    {
        // 생기는 상자: 화면에 보이는 땅(카메라 B 기준 가로 약 26m, 주인공 앞 15m·뒤 5m)을 넉넉히 덮는 크기
        static readonly Vector3 BoxSize = new Vector3(40f, 1f, 30f);
        static readonly Vector3 BoxOffset = new Vector3(0f, 0f, 5f);

        public static RegionAmbience Create(Transform parent, RegionLook look)
        {
            if (look == null || look.Motes == null || look.Motes.Length == 0) return null;
            var go = new GameObject("RegionAmbience");
            go.transform.SetParent(parent, false);
            var amb = go.AddComponent<RegionAmbience>();
            foreach (var def in look.Motes) Build(go.transform, def);
            return amb;
        }

        /// <summary>주인공 자리로 옮긴다 (CameraRig 가 매 프레임).</summary>
        public void Follow(Vector3 focus) => transform.position = focus;

        /// <summary>에디터 사진용: 입자를 미리 돌려 떠 있게.</summary>
        public void Prewarm()
        {
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Simulate(6f, true, true);
        }

        static void Build(Transform parent, MoteDef def)
        {
            var baseMat = Resources.Load<Material>(def.Material);
            if (baseMat == null) return;
            var go = new GameObject(def.Name ?? "Motes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = BoxOffset + Vector3.up * (def.YMin + def.YMax) * 0.5f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(def.LifeMin, def.LifeMax);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(def.SizeMin, def.SizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(def.ColorA, def.ColorB);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = def.Count + 8;
            var em = ps.emission;
            em.rateOverTime = def.Count / ((def.LifeMin + def.LifeMax) * 0.5f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(BoxSize.x, Mathf.Max(0.1f, def.YMax - def.YMin), BoxSize.z);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = def.Drift.x; vel.y = def.Drift.y; vel.z = def.Drift.z;
            if (def.Wander > 0)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = def.Wander;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.2f;
            }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            var white = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
            grad.SetKeys(white, def.Blink
                ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.25f, 0.4f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0.3f, 0.8f), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            if (!def.Blink)
            {
                // 불투명 조각은 투명해질 수 없어서, 생길 때·사라질 때 크기로 나타나고 사라지게
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.1f, 1), new Keyframe(0.85f, 1), new Keyframe(1, 0)));
            }
            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(baseMat) { name = "Mote_" + def.Name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", def.Glow);
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }
    }
}
