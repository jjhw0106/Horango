using System.IO;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 자세 사진: 주인공에게 장비를 끼우고 동작마다(서기·걷기·달리기·막기·휘두르기) 네 방향(뒤·왼쪽·앞·오른쪽)에서 찍는다.
    /// 장비 붙는 자리(방패·무기·투구)를 고칠 때 게임을 켜지 않고 전후를 비교하려고 만듦 (보드 w17 방패 팔뚝 부착).
    ///   tools/unity.sh pose-shots [-poseTag 이름] → unity/Build/pose/&lt;이름&gt;_&lt;동작&gt;_&lt;방향&gt;.png (+ tools/pose_sheet.py 로 한 장에 모음)
    /// </summary>
    public static class PoseShots
    {
        const string Dir = "Build/pose";
        static readonly (string clip, float at)[] Poses =
        {
            ("Idle", 0.3f), ("Walking_A", 0.25f), ("Running_A", 0.2f), ("Running_B", 0.2f),
            ("Blocking", 0.5f), ("Block_Hit", 0.3f), ("Block_Attack", 0.45f), ("1H_Melee_Attack_Chop", 0.4f),
        };
        static readonly (string name, float yaw)[] Sides = { ("back", 0f), ("left", 90f), ("front", 180f), ("right", 270f) };

        [MenuItem("Horango/Pose Shots")]
        public static void Run()
        {
            GameSetup.Run();
            ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory(Dir);
            string tag = "pose";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-poseTag") tag = args[i + 1];

            Random.InitState(7);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Models.Reload();
            var root = new GameObject("Root").transform;
            var state = GameState.NewGame(GameApp.LoadData(), IslandGenerator.Generate());
            var ctx = WorldContext.Build(state, root);
            var spawn = ctx.Island.PlayerSpawn;
            var p = new Vector3(spawn.X, ctx.Terrain.HeightAt(spawn.X, spawn.Z), spawn.Z);
            state.Equipped[EquipSlot.Weapon] = "stone_axe";
            state.Equipped[EquipSlot.Offhand] = "wood_shield";
            // 자세마다 캐릭터를 새로 세운다 — 배치 모드에선 프레임이 안 넘어가서, 한 캐릭터의 자세를 바꿔 가며 찍으면
            // 몸 메시는 처음 찍힌 자세에 멈춰 있고 손에 든 것만 따라 움직인다 (12-19 방패 사진이 그래서 틀리게 나왔음)
            CameraRig rig = null;
            foreach (var (clip, at) in Poses)
            {
                var me = CharacterView.Create(root, p, 0f);
                me.ApplyEquipment(state);
                me.Freeze(clip, at);
                if (rig == null)
                {
                    Debug.Log("[horango] 방패 자리: " + me.ShieldFit);
                    rig = CameraRig.Create(me.transform);
                    Render(rig.Camera, rig, $"{Dir}/_warmup.png", 64, 0f);   // 첫 렌더는 재질이 덜 들어간 채 나와서 버린다
                    File.Delete($"{Dir}/_warmup.png");
                    Object.DestroyImmediate(me.gameObject);
                    me = CharacterView.Create(root, p, 0f);
                    me.ApplyEquipment(state);
                    me.Freeze(clip, at);
                }
                rig.Target = me.transform;
                foreach (var (name, yaw) in Sides) Render(rig.Camera, rig, $"{Dir}/{tag}_{clip}_{name}.png", 420, yaw);
                Object.DestroyImmediate(me.gameObject);
            }
            Debug.Log("[horango] 자세 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Render(Camera cam, CameraRig rig, string path, int size, float yaw)
        {
            rig.Distance = 7.5f;
            rig.Pitch = 18f;
            rig.Yaw = yaw;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            rig.Snap();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
