using System.IO;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 화면 실험 비교 사진: 같은 장면을 카메라 3안(A 50°·21m / B 40°·17m / C 35°·15m) × 툰 3단계(끔 / 캐릭터 / 전부)로,
    /// PC(16:9)와 휴대폰 세로(9:19.5) 두 화면으로 찍는다.
    ///   tools/unity.sh look → unity/Build/look/*.png (+ tools/look_sheet.py 로 비교 시트)
    /// </summary>
    public static class LookCompare
    {
        const string Dir = "Build/look";

        [MenuItem("Horango/Look Compare")]
        public static void Run()
        {
            GameSetup.Run();
            ShaderUtil.allowAsyncCompilation = false; // 셰이더 준비 전에 찍히면 한 색으로 나온다
            Directory.CreateDirectory(Dir);

            // 배경까지 툰(All)은 세울 때 바뀌므로 세상을 두 번 세운다: 끔 → (같은 세상에서) 캐릭터 툰 → 다시 세워 전부 툰
            Toon.Reset(ToonMode.Off);
            Shoot(ToonMode.Off, "off", switchToActors: true);
            Toon.Reset(ToonMode.All);
            Shoot(ToonMode.All, "all", switchToActors: false);
            Toon.Reset();

            Debug.Log("[horango] 비교 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shoot(ToonMode mode, string tag, bool switchToActors)
        {
            Random.InitState(7);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Models.Reload();
            var root = new GameObject("Root").transform;
            var state = GameState.NewGame(GameApp.LoadData(), IslandGenerator.Generate());
            var ctx = WorldContext.Build(state, root);

            var spawn = ctx.Island.PlayerSpawn;
            var p = new Vector3(spawn.X, ctx.Terrain.HeightAt(spawn.X, spawn.Z), spawn.Z);
            var me = CharacterView.Create(root, p, 200f);
            state.Equipped[EquipSlot.Weapon] = "stone_spear";
            state.Equipped[EquipSlot.Body] = "hide_armor";
            me.ApplyEquipment(state);
            me.Freeze("Idle", 0.3f);

            // 서로 다른 공룡 두 마리를 캐릭터 옆에 세운다 (원래 자리는 멀어서 한 화면에 안 들어옴)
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
            foreach (var f in Object.FindObjectsByType<Campfire>(FindObjectsInactive.Exclude)) f.Prewarm();

            var rig = CameraRig.Create(me.transform);
            var cam = rig.Camera;
            Render(cam, rig, $"{Dir}/_warmup.png", 64, 64, 21f, 50f); // 첫 렌더는 재질이 덜 들어간 채 나와서 버린다
            Diagnose(me.gameObject, tag);
            ShotSet(cam, rig, tag);
            if (switchToActors)
            {
                Toon.SetMode(ToonMode.Actors, false);
                Render(cam, rig, $"{Dir}/_warmup.png", 64, 64, 21f, 50f);
                Diagnose(me.gameObject, "actors");
                ShotSet(cam, rig, "actors");
            }
            File.Delete($"{Dir}/_warmup.png");
        }

        /// <summary>툰 셰이더 오류·빈 재질을 로그에 남긴다 (사진이 분홍·검정으로 나올 때 원인 찾기).</summary>
        static void Diagnose(GameObject me, string tag)
        {
            var sh = Shader.Find(Toon.ShaderName);
            Debug.Log($"[horango] look {tag}: shader={(sh != null)} supported={(sh != null && sh.isSupported)} error={(sh != null && ShaderUtil.ShaderHasError(sh))} passes={(sh != null ? sh.passCount : 0)}");
            if (sh != null)
                foreach (var m in ShaderUtil.GetShaderMessages(sh))
                    Debug.Log($"[horango] look msg: {m.severity} {m.platform} line {m.line}: {m.message}");
            foreach (var r in me.GetComponentsInChildren<Renderer>())
                foreach (var mat in r.sharedMaterials)
                    if (mat == null) Debug.LogWarning($"[horango] look {tag}: {r.name} 에 빈 재질 (분홍으로 나옴)");
        }

        static void ShotSet(Camera cam, CameraRig rig, string tag)
        {
            foreach (var v in CameraRig.Views)
            {
                Render(cam, rig, $"{Dir}/pc_{v.Name}_{tag}.png", 1600, 900, v.Distance, v.Pitch);
                Render(cam, rig, $"{Dir}/phone_{v.Name}_{tag}.png", 720, 1560, v.Distance, v.Pitch);
            }
            Render(cam, rig, $"{Dir}/close_{tag}.png", 900, 900, 6.5f, 28f);
        }

        static void Render(Camera cam, CameraRig rig, string path, int w, int h, float distance, float pitch)
        {
            rig.Distance = distance;
            rig.Pitch = pitch;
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
