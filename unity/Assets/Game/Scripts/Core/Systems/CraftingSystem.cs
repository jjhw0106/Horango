using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>제작: 레시피, 작업 시설(모닥불·작업대·화로·모루) 가까이 조건.</summary>
    public sealed class CraftingSystem
    {
        readonly GameState s;
        internal CraftingSystem(GameState state) => s = state;

        GameData Data => s.Data;

        public Building NearestStation(string station, Vec2 p, float range)
        {
            Building best = null;
            float bestD = range;
            foreach (var b in s.Buildings.Values)
            {
                if (Data.Building(b.Type)?.Station != station) continue;
                float d = Vec2.Distance(p, b.Center);
                if (d <= bestD) { bestD = d; best = b; }
            }
            return best;
        }

        public bool CanCraft(RecipeDef r, out string reason)
        {
            reason = null;
            if (r.Station != null && NearestStation(r.Station, s.PlayerPos, Data.Player.StationRange) == null)
            {
                reason = StationName(r.Station) + " 가까이에서 만들 수 있어요";
                return false;
            }
            if (!s.Inventory.Has(r.In)) { reason = "재료가 모자라요"; return false; }
            return true;
        }

        public string StationName(string station) => station switch
        {
            "campfire" => Data.NameOf("campfire"),
            "workbench" => Data.NameOf("workbench"),
            "forge" => Data.NameOf("stone_forge"),
            "anvil" => Data.NameOf("bone_anvil"),
            "lodge" => Data.NameOf("merc_lodge"),
            "rune" => Data.NameOf(RuneSystem.Altar),
            _ => station,
        };

        public ActionResult Craft(RecipeDef r)
        {
            if (!CanCraft(r, out var why)) return ActionResult.Fail(why);
            s.Inventory.RemoveAll(r.In);
            int left = s.Inventory.Add(r.Out, r.Count);
            if (left > 0)
            {
                // 가방이 꽉 차면 되돌린다
                s.Inventory.Remove(r.Out, r.Count - left);
                foreach (var kv in r.In) s.Inventory.Add(kv.Key, kv.Value);
                return ActionResult.Fail("가방이 가득 찼어요");
            }
            string msg = $"{Data.NameOf(r.Out)} 만듦";
            // 도구를 만들었는데 그 생산도구 칸이 비어 있으면 바로 끼운다
            var d = Data.Item(r.Out);
            if (d != null && d.Kind == ItemKind.Tool && s.Gear.ToolIn(d.Tool) == null && s.Gear.EquipTool(r.Out).Ok)
                msg += $" — 생산도구 칸({Data.ToolName(d.Tool)})에 끼움";
            return new ActionResult { Ok = true, Message = msg, Gained = new List<ItemStack> { new ItemStack(r.Out, r.Count) } };
        }
    }
}
