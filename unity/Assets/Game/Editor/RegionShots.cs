using System.IO;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 야외 지역마다 같은 구도로 사진을 찍는다 — 지역 색·조명·안개(RegionLook 표)를 고칠 때 플레이 없이 빨리 비교하려고.
    ///   tools/unity.sh regions → unity/Build/region_look/&lt;지역&gt;_camp·wide·spot·phone.png
    /// camp = 게임 기본 카메라(B)로 야영지, wide = 시연 사진 구도(30m·55°), spot = 그 지역의 대표 자리(숲·늪·잿빛 땅), phone = 세로 휴대폰.
    /// </summary>
    public static class RegionShots
    {
        const string Dir = "Build/region_look";

        [MenuItem("Horango/Region Shots")]
        public static void Run()
        {
            GameSetup.Run();
            ShaderUtil.allowAsyncCompilation = false; // 셰이더 준비 전에 찍히면 한 색으로 나온다
            Directory.CreateDirectory(Dir);
            var data = GameApp.LoadData();
            foreach (var region in data.Regions)
            {
                if (region.Dungeon) continue;
                Shoot(data, region);
            }
            Debug.Log("[horango] 지역 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shoot(GameData data, RegionDef region)
        {
            Random.InitState(7);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Root").transform;
            var state = GameState.NewGame(data, IslandGenerator.Generate(data, region.Id));
            var ctx = WorldContext.Build(state, root);
            DynamicGI.UpdateEnvironment();   // 새 장면에선 주변광이 바로 안 들어와 어둡게 찍힌다 (게임에선 장면을 안 바꿔서 괜찮음)
            var field = ctx.Island.Field;

            var spawn = ctx.Island.PlayerSpawn;
            var me = CharacterView.Create(root, Ground(ctx, spawn.X, spawn.Z), 200f);
            state.Equipped[EquipSlot.Weapon] = "stone_spear";
            state.Equipped[EquipSlot.Body] = "hide_armor";
            me.ApplyEquipment(state);
            me.Freeze("Idle", 0.3f);
            foreach (var c in ctx.Creatures) c.Freeze("idle", Random.Range(0f, 1f));
            foreach (var f in Object.FindObjectsByType<Campfire>(FindObjectsInactive.Exclude)) f.Prewarm();

            var rig = CameraRig.Create(me.transform);
            var cam = rig.Camera;
            var view = CameraRig.Views[CameraRig.DefaultView];
            Gather(ctx, me.transform.position, new[] { new Vector3(-4.2f, 0, 2.6f), new Vector3(4.6f, 0, 3.4f), new Vector3(1.5f, 0, 8.5f) });
            Render(cam, rig, $"{Dir}/_warmup.png", 64, 64, 21f, 50f); // 첫 렌더는 재질이 덜 들어간 채 나와서 버린다
            Render(cam, rig, $"{Dir}/{region.Id}_camp.png", 1600, 900, view.Distance, view.Pitch);
            Render(cam, rig, $"{Dir}/{region.Id}_wide.png", 1600, 900, 30f, 55f);
            Render(cam, rig, $"{Dir}/{region.Id}_phone.png", 720, 1560, view.Distance, view.Pitch);

            // 대표 자리: 늪이 있으면 못가, 잿빛 땅이 있으면 그 안, 아니면 숲 가장자리
            Vec2 spot = region.Pond >= 2f ? field.Pond + new Vec2(9, -5) : region.Bad > 0 ? field.Badlands + new Vec2(-4, -10) : field.Forest + new Vec2(-3, -8);
            var (fx, fz) = ctx.Island.Map.NearestFree((int)spot.X, (int)spot.Z);
            me.transform.position = Ground(ctx, fx + 0.5f, fz + 0.5f);
            Gather(ctx, me.transform.position, new[] { new Vector3(-3.6f, 0, 3.2f), new Vector3(4.2f, 0, 1.8f), new Vector3(0.5f, 0, 8f) });
            Render(cam, rig, $"{Dir}/{region.Id}_spot.png", 1600, 900, view.Distance, view.Pitch);
            Render(cam, rig, $"{Dir}/{region.Id}_spot_wide.png", 1600, 900, 26f, 50f);
        }

        static Vector3 Ground(WorldContext ctx, float x, float z) => new Vector3(x, ctx.Terrain.HeightAt(x, z), z);

        /// <summary>서로 다른 짐승을 주인공 둘레에 세운다 (배경에 묻히지 않는지 보려고).</summary>
        static void Gather(WorldContext ctx, Vector3 p, Vector3[] offsets)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            int placed = 0;
            foreach (var c in ctx.Creatures)
            {
                if (placed >= offsets.Length) break;
                if (c.Length > 6f || !seen.Add(c.SpeciesName)) continue;
                var q = p + offsets[placed++];
                q.y = ctx.Terrain.HeightAt(q.x, q.z);
                c.transform.position = q;
                c.transform.rotation = Quaternion.LookRotation(new Vector3(p.x - q.x, 0, p.z - q.z));
            }
        }

        static void Render(Camera cam, CameraRig rig, string path, int w, int h, float distance, float pitch)
        {
            rig.Distance = distance;
            rig.Pitch = pitch;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            rig.Snap();
            foreach (var a in Object.FindObjectsByType<RegionAmbience>(FindObjectsInactive.Exclude)) a.Prewarm();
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
