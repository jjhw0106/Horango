using Primal.Core;
using Primal.Input;
using UnityEngine;

namespace Primal.World
{
    /// <summary>
    /// 내 캐릭터. 입력 → 칸 지도 이동(Primal.Core.Movement) → 지형 높이에 발을 붙여 그린다.
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public sealed class PlayerController : MonoBehaviour
    {
        public Vec2 Pos;
        public bool Moving { get; private set; }
        public float Yaw => yaw;

        WorldMap map;
        TerrainView terrain;
        InputReader input;
        CharacterView view;
        float yaw = 180f;

        public void Init(WorldMap worldMap, TerrainView terrainView, InputReader reader, Vec2 spawn)
        {
            map = worldMap;
            terrain = terrainView;
            input = reader;
            view = GetComponent<CharacterView>();
            Pos = spawn;
            Apply();
        }

        void Update()
        {
            if (map == null) return;
            var raw = input.ReadMove();
            var d = Movement.NormalizeInput(raw.x, raw.y);
            Moving = d.X != 0 || d.Z != 0;
            if (Moving && !view.Busy)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                Pos = Movement.Move(map, Pos, d.X * Movement.PlayerSpeed * dt, d.Z * Movement.PlayerSpeed * dt);
                float want = Mathf.Atan2(d.X, d.Z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, want, 900f * dt);
            }
            view.Loop(Moving && !view.Busy ? "Running_A" : "Idle");
            Apply();
        }

        void Apply()
        {
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, yaw, 0));
        }
    }
}
