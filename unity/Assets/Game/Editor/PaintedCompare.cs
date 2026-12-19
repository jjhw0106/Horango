using System.IO;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 화면 방식 비교 사진: 같은 자리(마을·숲·바위 언덕)를 지금 화면(Classic)과 "그림 세상"(Painted)으로 찍는다.
    ///   tools/unity.sh look-painted → unity/Build/look_painted/*.png (+ tools/look_painted_sheet.py 로 나란히 놓은 시트)
    /// </summary>
    public static class PaintedCompare
    {
        const string Dir = "Build/look_painted";

        [MenuItem("Horango/Look Compare (Painted)")]
        public static void Run()
        {
            GameSetup.Run();
            ShaderUtil.allowAsyncCompilation = false; // 셰이더 준비 전에 찍히면 한 색으로 나온다
            Directory.CreateDirectory(Dir);

            var before = Look.Style;
            Look.SetStyle(LookStyle.Classic, false);
            Toon.Reset(ToonMode.Actors);   // 예전 화면 = 캐릭터·몬스터만 툰
            Shoot("classic");
            Look.SetStyle(LookStyle.Painted, false);
            Toon.Reset(ToonMode.Off);      // 그림 세상 = 외곽선 없음
            Shoot("painted");
            Look.SetStyle(before, false);
            Toon.Reset();

            Debug.Log("[horango] 화면 방식 비교 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shoot(string tag)
        {
            Random.InitState(7);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Models.Reload();
            var root = new GameObject("Root").transform;
            var state = GameState.NewGame(GameApp.LoadData(), IslandGenerator.Generate());
            var ctx = WorldContext.Build(state, root);
            var field = ctx.Island.Field;

            var spawn = ctx.Island.PlayerSpawn;
            var me = CharacterView.Create(root, Ground(ctx, spawn.X, spawn.Z), 200f);
            state.Equipped[EquipSlot.Weapon] = "stone_sword";
            state.Equipped[EquipSlot.Offhand] = "wood_shield";
            state.Equipped[EquipSlot.Body] = "hide_armor";
            me.ApplyEquipment(state);
            me.Freeze("Idle", 0.3f);
            foreach (var f in Object.FindObjectsByType<Campfire>(FindObjectsInactive.Exclude)) f.Prewarm();

            var rig = CameraRig.Create(me.transform);
            var cam = rig.Camera;
            Render(cam, rig, $"{Dir}/_warmup.png", 64, 64); // 첫 렌더는 재질이 덜 들어간 채 나와서 버린다
            Debug.Log($"[horango] look-painted {tag}: 바닥 재질 = {GroundMaterialName(ctx)}");

            // 마을(시작 자리) · 숲 가장자리 · 바위 언덕 — 숲·바위는 중심에서 시작 자리 쪽으로 조금 물러난 곳
            var spots = new (string name, Vector3 pos)[]
            {
                ("camp", Ground(ctx, spawn.X, spawn.Z)),
                ("forest", Toward(ctx, field.Forest, spawn, 0.35f)),
                ("rocks", Toward(ctx, field.Rocks, spawn, 0.2f)),
            };
            foreach (var (name, pos) in spots)
            {
                me.transform.position = pos;
                PlaceCreatures(ctx, pos);
                Render(cam, rig, $"{Dir}/{name}_{tag}_pc.png", 1600, 900);
                Render(cam, rig, $"{Dir}/{name}_{tag}_phone.png", 720, 1560);
            }
            File.Delete($"{Dir}/_warmup.png");
        }

        static Vector3 Ground(WorldContext ctx, float x, float z) => new Vector3(x, ctx.Terrain.HeightAt(x, z), z);

        static Vector3 Toward(WorldContext ctx, Vec2 from, Vec2 to, float t) =>
            Ground(ctx, Mathf.Lerp(from.X, to.X, t), Mathf.Lerp(from.Z, to.Z, t));

        /// <summary>서로 다른 짐승 두 마리를 주인공 옆에 세운다 (원래 자리는 멀어서 한 화면에 안 들어옴).</summary>
        static void PlaceCreatures(WorldContext ctx, Vector3 p)
        {
            var offsets = new[] { new Vector3(-4.2f, 0, 2.6f), new Vector3(4.6f, 0, 3.4f) };
            var seen = new System.Collections.Generic.HashSet<string>();
            int placed = 0;
            foreach (var c in ctx.Creatures)
            {
                if (placed >= offsets.Length || c.Length > 6f || !seen.Add(c.SpeciesName)) continue;
                var q = p + offsets[placed++];
                q.y = ctx.Terrain.HeightAt(q.x, q.z);
                c.transform.position = q;
                c.transform.rotation = Quaternion.LookRotation(new Vector3(p.x - q.x, 0, p.z - q.z));
                c.Freeze("idle", 0.4f);
            }
        }

        static string GroundMaterialName(WorldContext ctx)
        {
            var mr = ctx.Terrain.Root.transform.Find("Ground")?.GetComponent<MeshRenderer>();
            return mr != null && mr.sharedMaterial != null ? $"{mr.sharedMaterial.name} ({mr.sharedMaterial.shader.name})" : "?";
        }

        static void Render(Camera cam, CameraRig rig, string path, int w, int h)
        {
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
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
