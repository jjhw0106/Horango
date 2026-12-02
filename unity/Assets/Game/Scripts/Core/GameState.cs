using System;
using System.Collections.Generic;

namespace Horango.Core
{
    public sealed class NodeState
    {
        public NodeSpawn Spawn;
        public NodeDef Def;
        public int Hp;
        public bool Depleted;
        public double RespawnAt;
        public int Id => Spawn.Id;
    }

    public sealed class Building
    {
        public int Id;
        public string Type;
        public int X, Z;
        public int Rot;           // 0~3 (90도 단위)
        public Inventory Storage; // 보관함이면
        public Vec2 Center => new Vec2(X + 0.5f, Z + 0.5f);
    }

    public sealed class CreatureState
    {
        public int Index;
        public CreatureSpawn Spawn;
        public CreatureDef Def;
        public int Hp;
        public bool Dead;
        public double RespawnAt;
        public bool Angry;        // 맞아서 화남(반격형) / 겁먹음(도망형)
        public Vec2 Pos;
    }

    /// <summary>한 번 휘두르거나 캔 결과 (화면 연출용).</summary>
    public struct ActionResult
    {
        public bool Ok;
        public string Message;
        public int Damage;
        public bool Finished;               // 다 캤음 / 쓰러뜨림
        public List<ItemStack> Gained;
    }

    /// <summary>
    /// 게임 규칙 전체 (유니티 없음). 화면은 이 상태를 읽어 그리고, 행동은 여기 메서드를 불러 바꾼다.
    /// </summary>
    public sealed class GameState
    {
        public const int BuildingIdBase = 1_000_000;

        public readonly GameData Data;
        public readonly Island Island;
        public WorldMap Map => Island.Map;
        public readonly Inventory Inventory;
        public readonly Dictionary<EquipSlot, string> Equipped = new Dictionary<EquipSlot, string>();
        public readonly Dictionary<int, NodeState> Nodes = new Dictionary<int, NodeState>();
        public readonly Dictionary<int, Building> Buildings = new Dictionary<int, Building>();
        public readonly List<CreatureState> Creatures = new List<CreatureState>();

        public float Hp;
        public bool Dead;
        public Vec2 PlayerPos;
        public double Time;
        int nextBuildingId = BuildingIdBase;
        readonly Random rng;

        public int MaxHp => Data.Player.MaxHp;

        public event Action<NodeState> NodeChanged;
        public event Action<Building> BuildingAdded;
        public event Action<Building> BuildingRemoved;
        public event Action<CreatureState> CreatureChanged;
        public event Action EquipmentChanged;
        public event Action<int> PlayerHurt;
        public event Action PlayerDied;
        public event Action<string> Message;

        public GameState(GameData data, Island island, int rngSeed = 1)
        {
            Data = data;
            Island = island;
            rng = new Random(rngSeed);
            Inventory = new Inventory(data, data.Player.InventorySlots);
            foreach (var n in island.Nodes)
            {
                var def = data.Node(n.Kind);
                if (def == null) continue;
                Nodes[n.Id] = new NodeState { Spawn = n, Def = def, Hp = def.Hp };
            }
            for (int i = 0; i < island.Creatures.Count; i++)
            {
                var sp = island.Creatures[i];
                var def = data.Creature(sp.Species);
                if (def == null) continue;
                Creatures.Add(new CreatureState { Index = i, Spawn = sp, Def = def, Hp = def.Hp, Pos = new Vec2(sp.X, sp.Z) });
            }
            Hp = MaxHp;
            PlayerPos = island.PlayerSpawn;
        }

        /// <summary>새 게임: 야영지 가운데에 처음 모닥불 하나.</summary>
        public static GameState NewGame(GameData data, Island island)
        {
            var s = new GameState(data, island);
            var c = island.Field.Camp;
            s.AddBuilding("campfire", (int)Math.Floor(c.X), (int)Math.Floor(c.Z), 0);
            return s;
        }

        void Say(string msg) => Message?.Invoke(msg);

        // ───────────────────────── 장비·능력치

        public ItemDef EquippedDef(EquipSlot slot) => Equipped.TryGetValue(slot, out var id) ? Data.Item(id) : null;

        public int AttackDamage => EquippedDef(EquipSlot.Weapon)?.Damage ?? Data.Player.HandDamage;
        public float AttackSpeed => EquippedDef(EquipSlot.Weapon)?.Speed ?? 1f;

        public int Armor
        {
            get
            {
                int a = 0;
                foreach (var kv in Equipped) a += Data.Item(kv.Value)?.Armor ?? 0;
                return a;
            }
        }

        /// <summary>가방에 있는 도구·장착 무기 중 이 종류에서 가장 센 캐는 힘 (없으면 손 = 1).</summary>
        public int ToolPower(ToolType tool, out ItemDef best)
        {
            best = null;
            int power = 1;
            if (tool == ToolType.None) return power;
            var ids = new List<string>();
            foreach (var s in Inventory.All()) ids.Add(s.Id);
            ids.AddRange(Equipped.Values);
            foreach (var id in ids)
            {
                var d = Data.Item(id);
                if (d != null && d.Tool == tool && d.Power > power) { power = d.Power; best = d; }
            }
            return power;
        }

        public ActionResult Equip(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Slot == EquipSlot.None) return Fail("장착할 수 없는 물건이에요");
            if (!Inventory.Remove(itemId, 1)) return Fail("가방에 없어요");
            if (Equipped.TryGetValue(d.Slot, out var old) && old != null) Inventory.Add(old, 1);
            Equipped[d.Slot] = itemId;
            EquipmentChanged?.Invoke();
            return new ActionResult { Ok = true, Message = d.Name + " 장착" };
        }

        public ActionResult Unequip(EquipSlot slot)
        {
            if (!Equipped.TryGetValue(slot, out var id) || id == null) return Fail("빈 칸이에요");
            if (!Inventory.CanAdd(id, 1)) return Fail("가방이 가득 찼어요");
            Inventory.Add(id, 1);
            Equipped.Remove(slot);
            EquipmentChanged?.Invoke();
            return new ActionResult { Ok = true, Message = Data.NameOf(id) + " 벗음" };
        }

        public ActionResult Eat(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Heal <= 0) return Fail("먹을 수 없어요");
            if (!Inventory.Remove(itemId, 1)) return Fail("가방에 없어요");
            Hp = Math.Min(MaxHp, Hp + d.Heal);
            return new ActionResult { Ok = true, Message = $"{d.Name} 먹음 (+{d.Heal})" };
        }

        /// <summary>장비·음식·건물 아이템을 "쓴다" (가방에서 누름).</summary>
        public ActionResult Use(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null) return Fail("?");
            if (d.Heal > 0) return Eat(itemId);
            if (d.Slot != EquipSlot.None) return Equip(itemId);
            return Fail(d.Kind == ItemKind.Building ? "B 키로 건축 모드에서 놓아요" : "재료예요");
        }

        static ActionResult Fail(string msg) => new ActionResult { Ok = false, Message = msg };

        // ───────────────────────── 채집

        public NodeState NearestNode(Vec2 p, float range)
        {
            NodeState best = null;
            float bestD = range;
            foreach (var n in Nodes.Values)
            {
                if (n.Depleted) continue;
                float d = Vec2.Distance(p, new Vec2(n.Spawn.X, n.Spawn.Z));
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        public ActionResult Gather(int nodeId)
        {
            if (Dead) return Fail("");
            if (!Nodes.TryGetValue(nodeId, out var n) || n.Depleted) return Fail("이미 다 캤어요");
            int power = ToolPower(n.Def.Tool, out _);
            if (power < n.Def.MinPower)
                return Fail(n.Def.Tool == ToolType.Pick ? "더 좋은 곡괭이가 필요해요" : "더 좋은 도끼가 필요해요");
            n.Hp -= power;
            var r = new ActionResult { Ok = true, Damage = power };
            if (n.Hp <= 0)
            {
                n.Depleted = true;
                n.Hp = 0;
                n.RespawnAt = Time + n.Def.Respawn;
                Map.Clear(n.Spawn.CellX, n.Spawn.CellZ);
                r.Finished = true;
                r.Gained = Grant(n.Def.Drops);
            }
            NodeChanged?.Invoke(n);
            return r;
        }

        List<ItemStack> Grant(List<DropDef> drops)
        {
            var got = new List<ItemStack>();
            foreach (var d in drops)
            {
                if (d.Chance < 1f && rng.NextDouble() > d.Chance) continue;
                int count = d.Min + rng.Next(Math.Max(1, d.Max - d.Min + 1));
                if (count <= 0) continue;
                int left = Inventory.Add(d.Item, count);
                if (count - left > 0) got.Add(new ItemStack(d.Item, count - left));
                if (left > 0) Say($"가방이 가득 차서 {Data.NameOf(d.Item)} {left}개를 못 챙겼어요");
            }
            return got;
        }

        // ───────────────────────── 제작

        public Building NearestStation(string station, Vec2 p, float range)
        {
            Building best = null;
            float bestD = range;
            foreach (var b in Buildings.Values)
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
            if (r.Station != null && NearestStation(r.Station, PlayerPos, Data.Player.StationRange) == null)
            {
                reason = StationName(r.Station) + " 가까이에서 만들 수 있어요";
                return false;
            }
            if (!Inventory.Has(r.In)) { reason = "재료가 모자라요"; return false; }
            return true;
        }

        public string StationName(string station) => station switch
        {
            "campfire" => Data.NameOf("campfire"),
            "workbench" => Data.NameOf("workbench"),
            "forge" => Data.NameOf("stone_forge"),
            "anvil" => Data.NameOf("bone_anvil"),
            _ => station,
        };

        public ActionResult Craft(RecipeDef r)
        {
            if (!CanCraft(r, out var why)) return Fail(why);
            Inventory.RemoveAll(r.In);
            int left = Inventory.Add(r.Out, r.Count);
            if (left > 0)
            {
                // 가방이 꽉 차면 되돌린다
                Inventory.Remove(r.Out, r.Count - left);
                foreach (var kv in r.In) Inventory.Add(kv.Key, kv.Value);
                return Fail("가방이 가득 찼어요");
            }
            return new ActionResult { Ok = true, Message = $"{Data.NameOf(r.Out)} 만듦", Gained = new List<ItemStack> { new ItemStack(r.Out, r.Count) } };
        }

        // ───────────────────────── 건축

        public bool CanPlace(string type, int x, int z, out string reason)
        {
            reason = null;
            if (Data.Building(type) == null) { reason = "건물이 아니에요"; return false; }
            if (Inventory.Count(type) <= 0) { reason = Data.NameOf(type) + "이(가) 없어요"; return false; }
            if (!Map.InBounds(x, z) || Map.GroundAt(x, z) == Ground.Water) { reason = "물 위엔 못 지어요"; return false; }
            if (Map.OccupantAt(x, z) != 0) { reason = "이미 무언가 있어요"; return false; }
            int px = (int)Math.Floor(PlayerPos.X), pz = (int)Math.Floor(PlayerPos.Z);
            if (CellTouchesBox(x, z, PlayerPos, Movement.PlayerRadius))
            { reason = "서 있는 자리에는 못 지어요"; return false; }
            if (Math.Max(Math.Abs(x - px), Math.Abs(z - pz)) > 3) { reason = "너무 멀어요"; return false; }
            return true;
        }

        static bool CellTouchesBox(int cx, int cz, Vec2 p, float r) =>
            p.X + r > cx && p.X - r < cx + 1 && p.Z + r > cz && p.Z - r < cz + 1;

        public ActionResult Place(string type, int x, int z, int rot)
        {
            if (!CanPlace(type, x, z, out var why)) return Fail(why);
            Inventory.Remove(type, 1);
            AddBuilding(type, x, z, rot);
            return new ActionResult { Ok = true, Message = Data.NameOf(type) + " 지음" };
        }

        public Building AddBuilding(string type, int x, int z, int rot, int id = 0)
        {
            var def = Data.Building(type);
            var b = new Building { Id = id != 0 ? id : nextBuildingId++, Type = type, X = x, Z = z, Rot = rot & 3 };
            if (id >= nextBuildingId) nextBuildingId = id + 1;
            if (def != null && def.Storage > 0) b.Storage = new Inventory(Data, def.Storage);
            Buildings[b.Id] = b;
            Map.Occupy(x, z, b.Id);
            BuildingAdded?.Invoke(b);
            return b;
        }

        public Building BuildingAt(int x, int z) => Buildings.TryGetValue(Map.OccupantAt(x, z), out var b) ? b : null;

        public ActionResult Demolish(int buildingId)
        {
            if (!Buildings.TryGetValue(buildingId, out var b)) return Fail("없어요");
            if (b.Storage != null && HasAny(b.Storage)) return Fail("보관함을 먼저 비워 주세요");
            if (!Inventory.CanAdd(b.Type, 1)) return Fail("가방이 가득 찼어요");
            Inventory.Add(b.Type, 1);
            Buildings.Remove(b.Id);
            Map.Clear(b.X, b.Z);
            BuildingRemoved?.Invoke(b);
            return new ActionResult { Ok = true, Message = Data.NameOf(b.Type) + " 철거 (가방으로)" };
        }

        static bool HasAny(Inventory inv) { foreach (var _ in inv.All()) return true; return false; }

        // ───────────────────────── 전투

        public CreatureState NearestCreature(Vec2 p, float range, bool aliveOnly = true)
        {
            CreatureState best = null;
            float bestD = range;
            foreach (var c in Creatures)
            {
                if (aliveOnly && c.Dead) continue;
                float d = Vec2.Distance(p, c.Pos);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        public ActionResult HitCreature(CreatureState c)
        {
            if (Dead || c == null || c.Dead) return Fail("");
            int dmg = AttackDamage;
            c.Hp -= dmg;
            c.Angry = true;
            var r = new ActionResult { Ok = true, Damage = dmg };
            if (c.Hp <= 0)
            {
                c.Hp = 0;
                c.Dead = true;
                c.RespawnAt = Time + c.Def.Respawn;
                r.Finished = true;
                r.Gained = Grant(c.Def.Drops);
            }
            CreatureChanged?.Invoke(c);
            return r;
        }

        /// <summary>짐승이 나를 문다. 방어력이 피해를 줄인다: 피해 × 25/(25+방어력).</summary>
        public int CreatureHitsPlayer(CreatureState c)
        {
            if (Dead || c.Dead) return 0;
            int dmg = ReduceByArmor(c.Def.Damage, Armor);
            if (dmg <= 0) return 0;
            Hp -= dmg;
            PlayerHurt?.Invoke(dmg);
            if (Hp <= 0)
            {
                Hp = 0;
                Dead = true;
                PlayerDied?.Invoke();
            }
            return dmg;
        }

        public static int ReduceByArmor(int damage, int armor) => damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(damage * 25.0 / (25.0 + armor)));

        /// <summary>쓰러진 뒤 가장 가까운 모닥불 옆에서 다시 일어난다 (가방은 그대로).</summary>
        public void Revive()
        {
            var fire = NearestStation("campfire", PlayerPos, float.MaxValue);
            var at = fire != null ? fire.Center + new Vec2(1.2f, -1.2f) : Island.PlayerSpawn;
            var (fx, fz) = Map.NearestFree((int)Math.Floor(at.X), (int)Math.Floor(at.Z));
            PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
            Hp = MaxHp;
            Dead = false;
            foreach (var c in Creatures) c.Angry = false;
        }

        // ───────────────────────── 시간

        public float HealRateAt(Vec2 p)
        {
            float rate = Data.Player.Regen;
            foreach (var b in Buildings.Values)
            {
                var def = Data.Building(b.Type);
                if (def == null || def.Heal <= 0) continue;
                if (Vec2.Distance(p, b.Center) <= 5f) rate = Math.Max(rate, def.Heal);
            }
            return rate;
        }

        public void Tick(float dt)
        {
            Time += dt;
            if (!Dead && Hp < MaxHp) Hp = Math.Min(MaxHp, Hp + HealRateAt(PlayerPos) * dt);

            foreach (var n in Nodes.Values)
            {
                if (!n.Depleted || Time < n.RespawnAt) continue;
                int cx = n.Spawn.CellX, cz = n.Spawn.CellZ;
                bool playerThere = CellTouchesBox(cx, cz, PlayerPos, Movement.PlayerRadius + 0.2f);
                if (Map.OccupantAt(cx, cz) != 0 || playerThere) { n.RespawnAt = Time + 10; continue; }
                n.Depleted = false;
                n.Hp = n.Def.Hp;
                Map.Occupy(cx, cz, n.Id);
                NodeChanged?.Invoke(n);
            }
            foreach (var c in Creatures)
            {
                if (!c.Dead || Time < c.RespawnAt) continue;
                c.Dead = false;
                c.Hp = c.Def.Hp;
                c.Angry = false;
                c.Pos = new Vec2(c.Spawn.X, c.Spawn.Z);
                CreatureChanged?.Invoke(c);
            }
        }
    }
}
