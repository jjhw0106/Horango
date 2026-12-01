using System.Collections.Generic;
using Primal.Core;
using Primal.Input;
using Primal.World;
using UnityEngine;

namespace Primal
{
    /// <summary>
    /// 시작점. 씬에는 이 컴포넌트 하나만 두고 섬·캐릭터·카메라·조명을 전부 코드로 만든다
    /// (에디터 손작업 없이 명령줄로 빌드·테스트·캡처하기 위해).
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public int Seed = IslandGenerator.DefaultSeed;

        public WorldContext World { get; private set; }
        public PlayerController Player { get; private set; }
        public CameraRig Rig { get; private set; }

        void Start()
        {
            Application.targetFrameRate = 60;
            World = WorldContext.Build(Seed, transform);
            var input = new InputReader();
            var spawn = World.Island.PlayerSpawn;
            var view = CharacterView.Create(transform, new Vector3(spawn.X, 0, spawn.Z), 180f);
            view.name = "Player";
            Player = view.gameObject.AddComponent<PlayerController>();
            Player.Init(World.Island.Map, World.Terrain, input, spawn);
            Rig = CameraRig.Create(Player.transform);
        }
    }

    /// <summary>섬 하나를 이루는 것들. 게임(GameApp)과 에디터 사진 도구가 같이 쓴다.</summary>
    public sealed class WorldContext
    {
        public Island Island;
        public TerrainView Terrain;
        public WorldView View;
        public Light Sun;
        public readonly List<CreatureView> Creatures = new List<CreatureView>();

        public static WorldContext Build(int seed, Transform parent)
        {
            var ctx = new WorldContext();
            var t0 = Time.realtimeSinceStartup;
            ctx.Island = IslandGenerator.Generate(seed);
            ctx.Sun = Look.Setup(parent);
            ctx.Terrain = TerrainView.Build(ctx.Island, parent);
            ctx.View = WorldView.Build(ctx.Island, ctx.Terrain, parent);
            var creatures = new GameObject("Creatures").transform;
            creatures.SetParent(parent, false);
            int i = 0;
            foreach (var spawn in ctx.Island.Creatures)
            {
                var c = CreatureView.Create(spawn, ctx.Island.Map, ctx.Terrain, creatures, i++);
                if (c != null) ctx.Creatures.Add(c);
            }
            Debug.Log($"[primal] 섬 생성 {Time.realtimeSinceStartup - t0:F1}초 — 캘 것 {ctx.Island.Nodes.Count}개, 짐승 {ctx.Creatures.Count}마리");
            return ctx;
        }
    }
}
