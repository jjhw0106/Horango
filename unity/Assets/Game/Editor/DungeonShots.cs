using System.IO;
using System.Linq;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 에디터에서 던전(드라우그 무덤)만 세워 방마다 사진을 찍는다 — 자동 시연(10분)을 돌리지 않고 벽·빛을 빨리 확인하는 용도.
    ///   tools/unity.sh dungeon-shots → unity/Build/dungeon/*.png  (시드를 바꾸려면 -dungeonSeed 숫자)
    /// </summary>
    public static class DungeonShots
    {
        const string Dir = "Build/dungeon";

        [MenuItem("Horango/Capture Dungeon Shots")]
        public static void Capture()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory(Dir);
            int seed = 7301;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-dungeonSeed") int.TryParse(args[i + 1], out seed);

            var root = new GameObject("Root").transform;
            var data = GameApp.LoadData();
            var state = GameState.NewGame(data, IslandGenerator.Generate(data, "barrow", seed));
            var ctx = WorldContext.Build(state, root);
            var L = ctx.Island.Dungeon;

            var spawn = ctx.Island.PlayerSpawn;
            var me = CharacterView.Create(root, new Vector3(spawn.X, ctx.Terrain.HeightAt(spawn.X, spawn.Z), spawn.Z), 165f);
            me.Freeze("Idle", 0.3f);
            foreach (var c in ctx.Creatures) c.Freeze("idle", Random.Range(0f, 1f));
            foreach (var f in Object.FindObjectsByType<Campfire>(FindObjectsInactive.Exclude)) f.Prewarm();
            var rig = CameraRig.Create(me.transform);
            var cam = rig.Camera;

            void At(string name, Vec2 p, float distance, float pitch, int w = 1600, int h = 900)
            {
                state.PlayerPos = p;
                me.transform.position = new Vector3(p.X, ctx.Terrain.HeightAt(p.X, p.Z), p.Z);
                if (ctx.Dungeon != null) ctx.Dungeon.Tick(0.3f, cam);
                GameShots.Shoot(cam, rig, $"{Dir}/{name}.png", w, h, distance, pitch);
            }

            At("_warmup", spawn, 21f, 50f, 64, 64);
            At("00_overview", new Vec2(L.Size * 0.5f, L.Size * 0.5f - 6f), 150f, 62f);
            At("01_entrance", spawn, 26f, 55f);
            At("01_entrance_b", spawn, 17f, 40f);
            var battle = L.Rooms.First(r => r.Kind == RoomKind.Battle);
            At("02_battle", battle.Center, 21f, 50f);
            At("02_battle_b", battle.Center, 17f, 40f);
            At("02_battle_south", battle.Center + new Vec2(0, -battle.HalfH + 0.6f), 17f, 40f);
            At("02_battle_north", battle.Center + new Vec2(1.5f, battle.HalfH - 0.8f), 17f, 40f);
            At("02_battle_phone", battle.Center, 17f, 40f, 900, 2000);
            At("03_door", new Vec2(battle.DoorX - 3.5f, battle.DoorZ + 0.5f), 24f, 45f);
            At("03_door_b", new Vec2(battle.DoorX - 1.5f, battle.DoorZ + 0.5f), 17f, 40f);
            var (ha, hb) = L.Halls[4];   // 두 번째 통로의 세로 토막
            At("04_hall", new Vec2((ha.X + hb.X) * 0.5f, (ha.Z + hb.Z) * 0.5f), 17f, 40f);
            At("04_hall_exit", new Vec2(battle.DoorX + 2.5f, battle.DoorZ + 0.5f), 17f, 40f);
            foreach (var r in L.Rooms.Where(r => r.Kind == RoomKind.Treasure || r.Kind == RoomKind.Rest))
                At($"05_{r.Kind.ToString().ToLowerInvariant()}", r.Center + new Vec2(-1.5f, -1f), 17f, 40f);
            var boss = L.Rooms.Last();
            At("06_boss", boss.Center + new Vec2(-7f, 0), 20f, 50f);
            At("06_boss_b", boss.Center + new Vec2(-3f, 2f), 17f, 40f);
            At("06_boss_wide", boss.Center, 30f, 55f);
            // 위에서 본 평면 (벽 이음매·모서리 확인)
            At("07_top_door", new Vec2(battle.DoorX + 2f, battle.DoorZ + 0.5f), 34f, 86f);
            At("07_top_battle", battle.Center, 40f, 86f);
            Debug.Log("[horango] 던전 사진 저장: " + Path.GetFullPath(Dir));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
