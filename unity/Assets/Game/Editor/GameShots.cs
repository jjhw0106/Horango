using System.Linq;
using System.IO;
using System.Text;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 에디터에서 섬을 세워 사진을 찍는다 (플레이 없이 화면 확인용).
    ///   tools/unity.sh shots → unity/Build/shots/*.png
    /// </summary>
    public static class GameShots
    {
        const string Dir = "Build/shots";

        [MenuItem("Horango/Capture Shots")]
        public static void Capture()
        {
            GameSetup.Run();
            ShaderUtil.allowAsyncCompilation = false; // 셰이더 준비 전에 찍히면 전부 한 색으로 나온다
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory(Dir);

            var root = new GameObject("Root").transform;
            var state = GameState.NewGame(GameApp.LoadData(), IslandGenerator.Generate());
            var ctx = WorldContext.Build(state, root);
            WriteMap(ctx.Island, $"{Dir}/map.png");

            var spawn = ctx.Island.PlayerSpawn;
            var me = CharacterView.Create(root, new Vector3(spawn.X, ctx.Terrain.HeightAt(spawn.X, spawn.Z), spawn.Z), 165f);
            me.Freeze("Idle", 0.3f);
            foreach (var c in ctx.Creatures) c.Freeze("idle", Random.Range(0f, 1f));
            foreach (var f in Object.FindObjectsByType<Campfire>(FindObjectsInactive.Exclude)) f.Prewarm();

            var rig = CameraRig.Create(me.transform);
            var cam = rig.Camera;
            Shoot(cam, rig, $"{Dir}/_warmup.png", 64, 64, 21f, 50f); // 첫 렌더는 재질이 덜 들어간 채 나와서 버린다
            Shoot(cam, rig, $"{Dir}/camp.png", 1600, 900, 21f, 50f);
            Shoot(cam, rig, $"{Dir}/camp_near.png", 1600, 900, 11f, 40f);
            Shoot(cam, rig, $"{Dir}/camp_far.png", 1600, 900, 42f, 55f);

            me.Freeze("Running_A", 0.25f);
            Shoot(cam, rig, $"{Dir}/run_near.png", 1280, 720, 9f, 38f);
            me.Freeze("Idle", 0.3f);

            var f0 = ctx.Island.Field;
            ShootAt(cam, rig, $"{Dir}/campfire.png", ctx, f0.Camp, 6f, 38f, 1280, 720);
            ShootAt(cam, rig, $"{Dir}/forest.png", ctx, f0.Forest, 24f, 50f);
            ShootAt(cam, rig, $"{Dir}/rocks.png", ctx, f0.Rocks, 24f, 50f);
            ShootAt(cam, rig, $"{Dir}/badlands.png", ctx, f0.Badlands, 26f, 50f);
            ShootAt(cam, rig, $"{Dir}/pond.png", ctx, f0.Pond + new Vec2(4, 3), 24f, 50f);
            ShootAt(cam, rig, $"{Dir}/island.png", ctx, f0.Center + new Vec2(0, -6), 150f, 62f);
            var shotSpecies = new System.Collections.Generic.HashSet<string>();
            foreach (var c in ctx.Creatures)
            {
                if (!shotSpecies.Add(c.SpeciesName)) continue;
                string file = $"{Dir}/dino_{c.SpeciesName}.png";
                ShootAt(cam, rig, file, ctx, c.State.Pos, Mathf.Max(10f, c.Length * 2.2f), 40f, 800, 600);
            }
            // 패턴 바닥 경고 (C2): 폭군 티라노 땅 찍기 원, 화산 트리케 돌진 길
            foreach (var (sp, type) in new[] { ("TyrantKing", SkillType.Slam), ("VolcanicTrike", SkillType.Charge) })
            {
                var cv = ctx.Creatures.FirstOrDefault(x => x.SpeciesName == sp);
                if (cv == null || !cv.ShowSkillWarning(type, cv.State.Pos + new Vec2(6f, 0))) continue;
                ShootAt(cam, rig, $"{Dir}/warn_{sp}_{type}.png", ctx, cv.State.Pos, Mathf.Max(14f, cv.Length * 3f), 55f, 800, 600);
            }
            WriteModelSizes($"{Dir}/model_sizes.txt");
            Debug.Log("[horango] 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void ShootAt(Camera cam, CameraRig rig, string path, WorldContext ctx, Vec2 at, float distance, float pitch, int w = 1600, int h = 900)
        {
            var target = new GameObject("ShotTarget").transform;
            target.position = new Vector3(at.X, ctx.Terrain.HeightAt(at.X, at.Z), at.Z);
            var prev = rig.Target;
            rig.Target = target;
            Shoot(cam, rig, path, w, h, distance, pitch);
            rig.Target = prev;
            Object.DestroyImmediate(target.gameObject);
        }

        internal static void Shoot(Camera cam, CameraRig rig, string path, int w, int h, float distance, float pitch)
        {
            rig.Distance = distance;
            rig.Pitch = pitch;
            float far = cam.farClipPlane;
            if (distance > 80) { cam.farClipPlane = 600f; RenderSettings.fog = false; }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            rig.Snap();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            cam.farClipPlane = far;
            RenderSettings.fog = true;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        /// <summary>판정용 칸 지도를 색 그림으로 (바닥 종류 + 나무·바위·짐승 위치).</summary>
        static void WriteMap(Island island, string path)
        {
            var map = island.Map;
            const int k = 5;
            var tex = new Texture2D(map.Width * k, map.Height * k, TextureFormat.RGB24, false);
            for (int z = 0; z < map.Height; z++)
            for (int x = 0; x < map.Width; x++)
            {
                Color c = map.GroundAt(x, z) switch
                {
                    Ground.Water => new Color(0.2f, 0.45f, 0.7f),
                    Ground.Sand => new Color(0.9f, 0.82f, 0.6f),
                    Ground.Grass => new Color(0.5f, 0.7f, 0.3f),
                    Ground.Forest => new Color(0.25f, 0.5f, 0.2f),
                    Ground.Rock => new Color(0.55f, 0.55f, 0.5f),
                    Ground.Ash => new Color(0.45f, 0.4f, 0.37f),
                    Ground.Dirt => new Color(0.7f, 0.55f, 0.35f),
                    _ => Color.magenta,
                };
                for (int dz = 0; dz < k; dz++)
                for (int dx = 0; dx < k; dx++)
                    tex.SetPixel(x * k + dx, z * k + dz, c);
            }
            foreach (var n in island.Nodes)
            {
                Color c = n.Kind.StartsWith("tree") ? new Color(0.1f, 0.25f, 0.08f) : n.Kind == "rock" ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.8f, 0.2f, 0.4f);
                for (int dz = 1; dz < k - 1; dz++)
                for (int dx = 1; dx < k - 1; dx++)
                    tex.SetPixel(n.CellX * k + dx, n.CellZ * k + dz, c);
            }
            foreach (var cr in island.Creatures)
            {
                int cx = (int)(cr.X * k), cz = (int)(cr.Z * k);
                for (int dz = -3; dz <= 3; dz++)
                for (int dx = -3; dx <= 3; dx++)
                    tex.SetPixel(cx + dx, cz + dz, Color.red);
            }
            int px = (int)(island.PlayerSpawn.X * k), pz = (int)(island.PlayerSpawn.Z * k);
            for (int dz = -3; dz <= 3; dz++)
            for (int dx = -3; dx <= 3; dx++)
                tex.SetPixel(px + dx, pz + dz, Color.white);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>모델 원래 크기 기록 (크기 맞출 때 참고).</summary>
        static void WriteModelSizes(string path)
        {
            var sb = new StringBuilder();
            foreach (var go in Resources.LoadAll<GameObject>("Models"))
            {
                var inst = Object.Instantiate(go);
                var b = new Bounds();
                bool any = false;
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                sb.AppendLine($"{go.name}\t{b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2}");
                Object.DestroyImmediate(inst);
            }
            File.WriteAllText(path, sb.ToString());
        }
    }
}
