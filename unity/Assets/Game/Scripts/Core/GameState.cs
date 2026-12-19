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
        /// <summary>몸 반지름(m) — 화면이 모델 크기로 정함 (용병이 거리 잴 때).</summary>
        public float Radius = 1f;
        /// <summary>나 대신 노리는 용병 (용병에게 맞았거나 도발) — FocusLeft 초 동안.</summary>
        public MercState Focus;
        public float FocusLeft;
        /// <summary>상태 이상 (M9): 남은 시간·초당 피해.</summary>
        public float StunLeft, BleedLeft, BleedDps, BurnLeft, BurnDps, SlowLeft;
        internal float DotAcc;
        public bool Stunned => StunLeft > 0 && !Dead;
    }

    /// <summary>용병 한 명의 상태 (C3). 규칙은 <see cref="MercSystem"/>, 행동은 <see cref="MercBrain"/>.</summary>
    public sealed class MercState
    {
        public MercDef Def;
        public bool Hired;
        /// <summary>같이 다님 (아니면 숙소에서 쉼).</summary>
        public bool Following;
        public int WeaponTier = 1, ArmorTier = 1;
        public float Hp;
        public Vec2 Pos;
        /// <summary>쓰러져 숙소에서 쉬는 남은 시간(초).</summary>
        public float DownLeft;
        public bool Down => DownLeft > 0;
        /// <summary>지금 곁에서 싸우는 중.</summary>
        public bool Active => Hired && Following && !Down;
    }

    /// <summary>한 번 휘두르거나 캔 결과 (화면 연출용).</summary>
    public struct ActionResult
    {
        public bool Ok;
        public string Message;
        public int Damage;
        public bool Finished;               // 다 캤음 / 쓰러뜨림
        public bool Bonus;                  // 생산도구로 맞는 자원을 쳤음 (×4)
        public bool Crit;                   // 치명타
        public bool Finisher;               // 이어 치기 마무리 일격 (M9)
        public bool Counter;                // 받아치기 뒤 한 방 (M9)
        public StatusEffect Status;         // 이번에 건 상태 이상
        public List<ItemStack> Gained;

        public static ActionResult Fail(string msg) => new ActionResult { Ok = false, Message = msg };
    }

    /// <summary>
    /// 게임 상태(데이터)와 알림(이벤트). 유니티 없음.
    /// 규칙은 시스템별로 나뉘어 있다 — 장비·도구 <see cref="Gear"/> · 채집 <see cref="Gathering"/> · 제작 <see cref="Crafting"/>
    /// · 건축 <see cref="Construction"/> · 전투 <see cref="Combat"/> · 원거리 <see cref="Ranged"/> · 퀵슬롯 <see cref="Quick"/>
    /// · 기력 <see cref="Stamina"/> · 시간 <see cref="Clock"/> · 강화 <see cref="Upgrade"/> · 기지 등급 <see cref="Base"/> (공룡 행동은 <see cref="CreatureBrain"/>).
    /// 화면은 이 상태를 읽어 그리고, 행동은 시스템 메서드를 불러 바꾼다.
    /// </summary>
    public sealed class GameState
    {
        public const int BuildingIdBase = 1_000_000;

        public readonly GameData Data;
        public readonly Island Island;
        public WorldMap Map => Island.Map;
        public readonly Inventory Inventory;
        public readonly Dictionary<EquipSlot, string> Equipped = new Dictionary<EquipSlot, string>();
        /// <summary>생산도구 칸 (도끼·곡괭이·삽·낚싯대). 채집할 때 맞는 도구가 자동으로 손에 들린다.</summary>
        public readonly Dictionary<ToolType, string> Tools = new Dictionary<ToolType, string>();
        /// <summary>메고 있는 배낭 아이템 id (없으면 null) — 가방 칸 수를 정한다. 한 번 메면 계속(더 큰 배낭으로만 바뀜).</summary>
        public string Bag;
        /// <summary>마지막에 버린 것 하나 (버리기 칸을 누르면 되돌림). 다른 것을 버리면 사라지고, 저장하지 않는다.</summary>
        public ItemStack Trash;
        public readonly Dictionary<int, NodeState> Nodes = new Dictionary<int, NodeState>();
        public readonly Dictionary<int, Building> Buildings = new Dictionary<int, Building>();
        public readonly List<CreatureState> Creatures = new List<CreatureState>();
        /// <summary>퀵슬롯 1~8 에 등록한 아이템 id (null = 빈 칸). 규칙은 <see cref="QuickbarSystem"/>.</summary>
        public readonly string[] Quickbar = new string[QuickbarSystem.Size];
        /// <summary>장비 강화 단계 (아이템 id → +1~+3). 규칙은 <see cref="UpgradeSystem"/>.</summary>
        public readonly Dictionary<string, int> Upgrades = new Dictionary<string, int>();
        /// <summary>용병 (데이터의 용병 종류마다 하나, 고용 전엔 Hired = false).</summary>
        public readonly List<MercState> Mercs = new List<MercState>();
        /// <summary>잡은 정예·우두머리 종 (다음 지역을 연다, M8).</summary>
        public readonly HashSet<string> Bosses = new HashSet<string>();
        /// <summary>장비 id → 새긴 룬 id (M10b, 장비마다 1칸).</summary>
        public readonly Dictionary<string, string> Runes = new Dictionary<string, string>();
        /// <summary>장비 id → 새긴 스킬 id들 (칸 순서, M11a).</summary>
        public readonly Dictionary<string, List<string>> Skills = new Dictionary<string, List<string>>();
        /// <summary>사냥터에 나와 있을 때 마을 등급 (마을 건물이 메모리에 없으니 떠날 때 값을 들고 옴).</summary>
        public int VillageLevel;
        public RegionDef Region => Island.Region;
        public bool InVillage => Island.Region.IsVillage;

        public float Hp;
        public bool Dead;
        public Vec2 PlayerPos;
        /// <summary>내가 보는 방향 (막기는 앞에서 오는 공격만, M9). 화면이 매 프레임 넣는다.</summary>
        public Vec2 PlayerFacing = new Vec2(0, 1);
        /// <summary>막기 시작한 시각 (-1 = 안 막음).</summary>
        public double BlockSince = -1;
        public bool Blocking => BlockSince >= 0;
        /// <summary>받아치기 뒤 이 시각까지 다음 한 방이 세짐.</summary>
        public double CounterUntil = -1;
        public double Time;
        internal int NextBuildingId = BuildingIdBase;
        internal readonly Random Rng;
        /// <summary>전투 피해 굴리기용 (드랍 굴림과 따로 — 서로의 결과가 섞이지 않게).</summary>
        internal readonly Random CombatRng;

        public int MaxHp => Data.Player.MaxHp + (int)Rune.Sum(RuneEffect.Vigor);

        // ───────────────────────── 시스템 (규칙)

        public readonly GearSystem Gear;
        public readonly GatheringSystem Gathering;
        public readonly CraftingSystem Crafting;
        public readonly ConstructionSystem Construction;
        public readonly CombatSystem Combat;
        public readonly ClockSystem Clock;
        public readonly StaminaSystem Stamina;
        public readonly RangedSystem Ranged;
        public readonly QuickbarSystem Quick;
        public readonly UpgradeSystem Upgrade;
        public readonly BaseSystem Base;
        public readonly MercSystem Merc;
        public readonly RegionSystem Regions;
        public readonly RuneSystem Rune;
        public readonly GearSkillSystem Skill;

        // ───────────────────────── 알림

        public event Action<NodeState> NodeChanged;
        public event Action<Building> BuildingAdded;
        public event Action<Building> BuildingRemoved;
        public event Action<CreatureState> CreatureChanged;
        public event Action EquipmentChanged;
        public event Action<int> PlayerHurt;
        public event Action PlayerDied;
        public event Action<string> Message;
        /// <summary>구르는 중이라 공룡 공격을 피함.</summary>
        public event Action PlayerDodged;
        public event Action QuickbarChanged;
        /// <summary>용병 고용·동행·등급·쓰러짐·복귀.</summary>
        public event Action<MercState> MercChanged;
        public event Action<CreatureState, StatusEffect> CreatureStatus;
        public event Action<CreatureState, int, StatusEffect> CreatureDot;
        public event Action<CreatureState> Parried;
        public event Action<int> Blocked;
        internal void RaiseCreatureStatus(CreatureState c, StatusEffect e) => CreatureStatus?.Invoke(c, e);
        internal void RaiseCreatureDot(CreatureState c, int dmg, StatusEffect e) => CreatureDot?.Invoke(c, dmg, e);
        internal void RaiseParried(CreatureState c) => Parried?.Invoke(c);
        internal void RaiseBlocked(int dmg) => Blocked?.Invoke(dmg);
        /// <summary>용병이 맞음 (피해).</summary>
        public event Action<MercState, int> MercHurt;
        internal void RaiseMercChanged(MercState m) => MercChanged?.Invoke(m);
        internal void RaiseMercHurt(MercState m, int dmg) => MercHurt?.Invoke(m, dmg);

        internal void RaiseNodeChanged(NodeState n) => NodeChanged?.Invoke(n);
        internal void RaiseBuildingAdded(Building b) => BuildingAdded?.Invoke(b);
        internal void RaiseBuildingRemoved(Building b) => BuildingRemoved?.Invoke(b);
        internal void RaiseCreatureChanged(CreatureState c) => CreatureChanged?.Invoke(c);
        internal void RaiseEquipmentChanged() => EquipmentChanged?.Invoke();
        internal void RaisePlayerHurt(int dmg) => PlayerHurt?.Invoke(dmg);
        internal void RaisePlayerDied() => PlayerDied?.Invoke();
        internal void Say(string msg) => Message?.Invoke(msg);
        internal void RaisePlayerDodged() => PlayerDodged?.Invoke();
        internal void RaiseQuickbarChanged() => QuickbarChanged?.Invoke();

        public GameState(GameData data, Island island, int rngSeed = 1)
        {
            Data = data;
            Island = island;
            Rng = new Random(rngSeed);
            CombatRng = new Random(rngSeed * 7919 + 17);
            Gear = new GearSystem(this);
            Gathering = new GatheringSystem(this);
            Crafting = new CraftingSystem(this);
            Construction = new ConstructionSystem(this);
            Combat = new CombatSystem(this);
            Clock = new ClockSystem(this);
            Stamina = new StaminaSystem(this);
            Ranged = new RangedSystem(this);
            Quick = new QuickbarSystem(this);
            Upgrade = new UpgradeSystem(this);
            Base = new BaseSystem(this);
            Merc = new MercSystem(this);
            Regions = new RegionSystem(this);
            Rune = new RuneSystem(this);
            Skill = new GearSkillSystem(this);
            foreach (var md in data.Mercs) Mercs.Add(new MercState { Def = md });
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
            s.Construction.AddBuilding("campfire", (int)Math.Floor(c.X), (int)Math.Floor(c.Z), 0);
            s.Regions.EnsureGate();
            s.Regions.SetupDungeon();
            return s;
        }

        /// <summary>드랍 id 풀기: "rune_any" 는 룬 하나를, "skill_any" 는 스킬석 하나를 무작위로.</summary>
        public string Resolve(string item)
        {
            if (item == GameData.AnySkill) return Data.GearSkills.Count == 0 ? null : Data.GearSkills[Rng.Next(Data.GearSkills.Count)].Id;
            if (item != GameData.AnyRune) return item;
            return Data.Runes.Count == 0 ? null : Data.Runes[Rng.Next(Data.Runes.Count)].Id;
        }

        /// <summary>드랍을 굴려 가방에 넣는다 (채집·사냥 공용). 못 넣은 것은 알림.</summary>
        internal List<ItemStack> Grant(List<DropDef> drops)
        {
            var got = new List<ItemStack>();
            foreach (var d in drops)
            {
                if (d.Chance < 1f && Rng.NextDouble() > d.Chance) continue;
                int count = d.Min + Rng.Next(Math.Max(1, d.Max - d.Min + 1));
                if (count <= 0) continue;
                string item = Resolve(d.Item);
                if (item == null) continue;
                int left = Inventory.Add(item, count);
                if (count - left > 0) got.Add(new ItemStack(item, count - left));
                if (left > 0) Say($"가방이 가득 차서 {Data.NameOf(item)} {left}개를 못 챙겼어요");
            }
            return got;
        }
    }
}
