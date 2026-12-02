using System.Collections.Generic;
using Newtonsoft.Json;

namespace Horango.Core
{
    /// <summary>
    /// 게임 데이터 표 (아이템·캘 것·짐승·건물·레시피). 원본은 Resources/Data/game_data.json —
    /// 밸런스를 바꿀 때는 이 파일만 고친다.
    /// </summary>
    public sealed class GameData
    {
        public List<ItemDef> Items = new List<ItemDef>();
        public List<NodeDef> Nodes = new List<NodeDef>();
        public List<CreatureDef> Creatures = new List<CreatureDef>();
        public List<BuildingDef> Buildings = new List<BuildingDef>();
        public List<RecipeDef> Recipes = new List<RecipeDef>();
        public PlayerDef Player = new PlayerDef();

        [JsonIgnore] readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
        [JsonIgnore] readonly Dictionary<string, NodeDef> nodes = new Dictionary<string, NodeDef>();
        [JsonIgnore] readonly Dictionary<string, CreatureDef> creatures = new Dictionary<string, CreatureDef>();
        [JsonIgnore] readonly Dictionary<string, BuildingDef> buildings = new Dictionary<string, BuildingDef>();

        public static GameData Parse(string json)
        {
            var d = JsonConvert.DeserializeObject<GameData>(json);
            d.Index();
            return d;
        }

        void Index()
        {
            foreach (var i in Items) items[i.Id] = i;
            foreach (var n in Nodes) nodes[n.Kind] = n;
            foreach (var c in Creatures) creatures[c.Species] = c;
            foreach (var b in Buildings) buildings[b.Id] = b;
        }

        public ItemDef Item(string id) => id != null && items.TryGetValue(id, out var d) ? d : null;
        public NodeDef Node(string kind) => kind != null && nodes.TryGetValue(kind, out var d) ? d : null;
        public CreatureDef Creature(string species) => species != null && creatures.TryGetValue(species, out var d) ? d : null;
        public BuildingDef Building(string id) => id != null && buildings.TryGetValue(id, out var d) ? d : null;
        public string NameOf(string itemId) => Item(itemId)?.Name ?? itemId;

        /// <summary>표 안의 참조(드랍 아이템·레시피 재료 등)가 모두 실제 아이템을 가리키는지. 문제 목록을 돌려준다.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            void Check(string id, string where) { if (Item(id) == null) errors.Add($"{where}: 없는 아이템 '{id}'"); }
            foreach (var n in Nodes) foreach (var dr in n.Drops) Check(dr.Item, "캘 것 " + n.Kind);
            foreach (var c in Creatures) foreach (var dr in c.Drops) Check(dr.Item, "짐승 " + c.Species);
            foreach (var r in Recipes)
            {
                Check(r.Out, "레시피");
                foreach (var kv in r.In) Check(kv.Key, "레시피 " + r.Out);
                if (r.Station != null && !Buildings.Exists(b => b.Station == r.Station)) errors.Add($"레시피 {r.Out}: 없는 작업대 '{r.Station}'");
            }
            foreach (var b in Buildings) Check(b.Id, "건물");
            foreach (var i in Items) if (i.Kind == ItemKind.Building && Building(i.Id) == null) errors.Add($"건물 아이템 {i.Id}에 건물 정의가 없음");
            return errors;
        }
    }

    public enum ItemKind { Resource, Food, Tool, Weapon, Armor, Building }
    public enum ToolType { None, Axe, Pick }
    public enum EquipSlot { None, Weapon, Head, Body }

    public sealed class ItemDef
    {
        public string Id;
        public string Name;
        public ItemKind Kind;
        public int Tier = 1;
        public int Stack = 50;
        public ToolType Tool;
        public int Power;        // 캐는 힘 (손 = 1)
        public int Damage;       // 휘두를 때 피해
        public float Speed = 1f; // 휘두르기 속도 배율
        public int Armor;
        public EquipSlot Slot;
        public int Heal;         // 먹으면 회복
        public string Desc;
    }

    public sealed class DropDef
    {
        public string Item;
        public int Min = 1, Max = 1;
        public float Chance = 1f;
    }

    public sealed class NodeDef
    {
        public string Kind;
        public string Name;
        public int Hp = 5;
        public ToolType Tool;      // None = 손으로도 OK
        public int MinPower = 1;
        public float Respawn = 120f;
        public List<DropDef> Drops = new List<DropDef>();
    }

    public enum Behavior { Flee, Defensive, Aggressive }

    public sealed class CreatureDef
    {
        public string Species;
        public string Name;
        public int Hp = 30;
        public int Damage;
        public Behavior Behavior;
        public float Speed = 4f;
        public float AggroRange = 7f;
        public float AttackRange = 1.8f;
        public float Cooldown = 1.4f;
        public float Respawn = 120f;
        public int Tier = 1;
        public List<DropDef> Drops = new List<DropDef>();
    }

    public sealed class BuildingDef
    {
        public string Id;        // 건물 아이템 id 와 같음
        public string Station;   // campfire, workbench, forge, anvil (작업대 종류) 또는 null
        public int Storage;      // 보관 칸 수 (0 = 보관함 아님)
        public bool Blocks = true;
        public float Heal;       // 가까이 있으면 초당 회복
    }

    public sealed class RecipeDef
    {
        public string Out;
        public int Count = 1;
        public Dictionary<string, int> In = new Dictionary<string, int>();
        public string Station;   // null = 어디서나(손으로)
    }

    public sealed class PlayerDef
    {
        public int MaxHp = 100;
        public int HandDamage = 3;
        public float Regen = 0.4f;
        public float StationRange = 3.2f;
        public float ReachRange = 1.9f;
        public int InventorySlots = 24;
    }
}
