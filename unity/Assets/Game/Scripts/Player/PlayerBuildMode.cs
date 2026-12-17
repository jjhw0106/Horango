using System.Collections.Generic;
using System.Linq;
using Horango.Fx;
using Horango.Input;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>건축 모드: 가방에 있는 건물 고르기·돌리기, 바라보는 칸에 미리보기, 짓기·철거.</summary>
    public sealed class PlayerBuildMode
    {
        readonly PlayerController p;
        public bool Active { get; private set; }
        int index, rot;
        GameObject ghost;
        string ghostType;

        public PlayerBuildMode(PlayerController controller) => p = controller;

        List<string> BuildableTypes() => p.State.Data.Buildings.Select(b => b.Id).Where(id => p.State.Inventory.Count(id) > 0).ToList();

        public void Toggle()
        {
            if (Active) { Exit(); return; }
            var types = BuildableTypes();
            if (types.Count == 0) { p.Hud.Toast("지을 건물이 없어요 (C 제작에서 먼저 만드세요)", UiKit.Bad); return; }
            p.Hud.CloseAll();
            Active = true;
            index = 0;
            p.Hud.SetPrompt(null);
        }

        public void Select(string type)
        {
            int i = BuildableTypes().IndexOf(type);
            if (i >= 0) index = i;
        }

        public void Exit()
        {
            Active = false;
            if (ghost != null) Object.Destroy(ghost);
            ghost = null;
            ghostType = null;
            p.Hud.ShowBuild(null);
        }

        (int x, int z) TargetCell()
        {
            var f = p.Facing;
            var at = p.Pos + f * 1.5f;
            return ((int)Mathf.Floor(at.X), (int)Mathf.Floor(at.Z));
        }

        public void Tick()
        {
            var s = p.State;
            var input = p.Input;
            var types = BuildableTypes();
            if (types.Count == 0) { Exit(); return; }
            int step = (input.Pressed(GameAction.BuildNext) ? 1 : 0) - (input.Pressed(GameAction.BuildPrev) ? 1 : 0);
            index = ((index + step) % types.Count + types.Count) % types.Count;
            if (input.Pressed(GameAction.BuildRotate)) rot = (rot + 1) & 3;
            string type = types[index];
            if (ghostType != type)
            {
                if (ghost != null) Object.Destroy(ghost);
                ghost = BuildingView.CreateGhost(type, p.transform.parent);
                ghostType = type;
            }
            var (x, z) = TargetCell();
            bool ok = s.Construction.CanPlace(type, x, z, out var why);
            var existing = s.Construction.BuildingAt(x, z);
            if (ghost != null)
            {
                ghost.SetActive(existing == null);
                ghost.transform.SetPositionAndRotation(new Vector3(x + 0.5f, p.Terrain.HeightAt(x + 0.5f, z + 0.5f), z + 0.5f), Quaternion.Euler(0, rot * 90f, 0));
                BuildingView.SetGhostColor(ghost, ok);
            }
            string name = s.Data.NameOf(type);
            string status = existing != null ? $"<color=#FFB070>X 키로 {s.Data.NameOf(existing.Type)} 철거</color>" : ok ? "<color=#A8E890>지을 수 있어요</color>" : $"<color=#FF9A8A>{why}</color>";
            p.Hud.ShowBuild($"건축: <b>{name}</b> ×{s.Inventory.Count(type)}   {status}\n<size=14>Q/E 바꾸기 · R 돌리기 · Space 짓기 · X 철거 · B 끝내기</size>");

            if (input.Held(GameAction.Attack) && ok && !p.View.Busy)
            {
                var r = s.Construction.Place(type, x, z, rot);
                Sfx.Play(r.Ok ? "build" : "error");
                p.Hud.Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
                if (r.Ok) p.View.OneShot("Interact", 1.6f);
            }
            if (input.Pressed(GameAction.Demolish) && existing != null)
            {
                var r = s.Construction.Demolish(existing.Id);
                p.Hud.Toast(r.Message, r.Ok ? UiKit.Good : UiKit.Bad);
            }
        }
    }
}
