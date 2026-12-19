using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
        /// <summary>가방의 생산도구 칸 (순서대로 그림). 새 도구 종류는 <see cref="ToolType"/>에 이름을 더하고 여기에 한 줄.</summary>
        public List<ToolSlotDef> ToolSlots = new List<ToolSlotDef>();
        public PlayerDef Player = new PlayerDef();
        /// <summary>장비 강화 (M6): 단계별 비용·필요 시설, 한 단계마다 오르는 비율.</summary>
        public UpgradeDef Upgrade = new UpgradeDef();
        /// <summary>기지 등급 효과 (M6): 모닥불 회복·기지 안 기력/마나 회복 배율.</summary>
        public BaseDef Base = new BaseDef();
        /// <summary>장비 점수 (레벨 대신 강함을 나타냄): 무기 공격×속도, 방어구 방어에 곱하는 값.</summary>
        public GearScoreDef GearScore = new GearScoreDef();
        /// <summary>용병 (C3): 종류별 능력치·고용 비용·스킬.</summary>
        public List<MercDef> Mercs = new List<MercDef>();
        /// <summary>용병 규칙: 기지 등급별 동행 인원, 쓰러진 뒤 쉬는 시간, 무기·갑옷 등급 비용.</summary>
        public MercRulesDef MercRules = new MercRulesDef();
        /// <summary>옛 아이템 id → 지금 id (M7 장비·재료 개편). 옛 저장을 열 때 바꿔 읽는다.</summary>
        public Dictionary<string, string> Renamed = new Dictionary<string, string>();
        /// <summary>지역 (M8): 마을과 사냥터. 첫 줄이 마을. 출정 문에서 골라 따로 불러온다.</summary>
        public List<RegionDef> Regions = new List<RegionDef>();
        /// <summary>전투 손맛 (M9): 계열별 이어 치기·마무리 일격, 방패 막기·받아치기, 상태 이상.</summary>
        public CombatDef Combat = new CombatDef();
        /// <summary>룬 (M10b): 무기·방어구마다 1칸. 룬 제단에서 RuneCost 를 내고 새긴다.</summary>
        public List<RuneDef> Runes = new List<RuneDef>();
        public Dictionary<string, int> RuneCost = new Dictionary<string, int>();
        /// <summary>드랍·상자에서 이 id 는 "룬 아무거나 하나".</summary>
        public const string AnyRune = "rune_any";
        /// <summary>장비 스킬 (M11a): 스킬석 아이템 id = 스킬 id. 무기 1~2칸·방패 1칸에 새겨 쓴다.</summary>
        public List<GearSkillDef> GearSkills = new List<GearSkillDef>();
        public const string AnySkill = "skill_any";
        public GearSkillDef GearSkill(string id) => id != null ? GearSkills.Find(k => k.Id == id) : null;
        public RuneDef Rune(string id) => id != null ? Runes.Find(r => r.Id == id) : null;

        public const string VillageId = "village";
        public RegionDef Region(string id) => Regions.Find(r => r.Id == id);
        public RegionDef Village => Region(VillageId) ?? RegionDef.Fallback;

        /// <summary>옛 id 면 지금 id 로 (바뀐 게 없으면 그대로).</summary>
        public string CurrentId(string id)
        {
            for (int guard = 0; id != null && guard < 8 && Renamed != null && Renamed.TryGetValue(id, out var next); guard++) id = next;
            return id;
        }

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

        static readonly (string table, string key)[] OverrideTables =
            { ("Items", "Id"), ("Nodes", "Kind"), ("Creatures", "Species"), ("Recipes", "Out") };

        /// <summary>
        /// 보드 '데이터' 탭에서 고친 값(저장 폴더의 data_overrides.json — 바꾼 칸만)을 원본 json 위에 얹은 json.
        /// 규칙은 asset_board/gamedata.py 의 merge 와 같다: Player 칸은 그대로 바꾸고, 표는 키(Id·Kind·Species·Out)로 줄을 찾아 그 칸만 바꾼다.
        /// 원본에 없는 줄은 건너뛰고 <paramref name="notes"/>에 적는다. <paramref name="cells"/> = 바꾼 칸 수.
        /// </summary>
        public static string ApplyOverrides(string json, string overridesJson, out int cells, List<string> notes = null)
        {
            var root = JObject.Parse(json);
            var ov = JObject.Parse(overridesJson);
            cells = 0;
            if (ov["Player"] is JObject p && root["Player"] is JObject rp)
                foreach (var kv in p) { rp[kv.Key] = kv.Value.DeepClone(); cells++; }
            foreach (var (table, key) in OverrideTables)
            {
                if (!(ov[table] is JObject rows) || !(root[table] is JArray arr)) continue;
                foreach (var row in rows)
                {
                    var target = arr.OfType<JObject>().FirstOrDefault(o => (string)o[key] == row.Key);
                    if (target == null || !(row.Value is JObject fields)) { notes?.Add($"{table} '{row.Key}' 이(가) 원본에 없어 건너뜀"); continue; }
                    foreach (var f in fields) { target[f.Key] = f.Value.DeepClone(); cells++; }
                }
            }
            return root.ToString(Formatting.None);
        }

        /// <summary>읽다 형식 오류(숫자 칸에 글자 등)가 나면 null.</summary>
        public static GameData ParseSafe(string json)
        {
            try { return Parse(json); }
            catch (JsonException) { return null; }
        }

        void Index()
        {
            items.Clear(); nodes.Clear(); creatures.Clear(); buildings.Clear();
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
        public ToolSlotDef ToolSlot(ToolType tool) => ToolSlots.Find(t => t.Tool == tool);
        public string ToolName(ToolType tool) => ToolSlot(tool)?.Name ?? tool.ToString();

        /// <summary>표에 적힌 순서 (가방 정렬에 씀). 없는 아이템은 맨 뒤.</summary>
        public int OrderOf(string itemId)
        {
            int i = Items.FindIndex(d => d.Id == itemId);
            return i < 0 ? int.MaxValue : i;
        }

        /// <summary>표 안의 참조(드랍 아이템·레시피 재료 등)가 모두 실제 아이템을 가리키는지. 문제 목록을 돌려준다.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            void Check(string id, string where) { if (id != AnyRune && id != AnySkill && Item(id) == null) errors.Add($"{where}: 없는 아이템 '{id}'"); }
            foreach (var r in Runes) if (Item(r.Id)?.Kind != ItemKind.Rune) errors.Add($"룬 {r.Id}: 룬 아이템이 없음");
            foreach (var k in GearSkills)
            {
                if (Item(k.Id)?.Kind != ItemKind.SkillStone) errors.Add($"스킬 {k.Id}: 스킬석 아이템이 없음");
                if (k.Families.Count == 0) errors.Add($"스킬 {k.Id}: 쓸 수 있는 무기 계열(Families)이 없음");
                if (k.Shape == SkillShape.Buff ? k.Duration <= 0 || k.Value <= 0 : k.Damage <= 0) errors.Add($"스킬 {k.Id}: 피해·지속 값이 없음");
            }
            foreach (var it in Items) if (it.Kind == ItemKind.SkillStone && GearSkill(it.Id) == null) errors.Add($"스킬석 {it.Id}: 스킬 정의가 없음");
            foreach (var kv in RuneCost) Check(kv.Key, "룬 새기기 비용");
            foreach (var n in Nodes) foreach (var dr in n.Drops) Check(dr.Item, "캘 것 " + n.Kind);
            foreach (var c in Creatures) foreach (var dr in c.Drops) Check(dr.Item, "짐승 " + c.Species);
            foreach (var m in Mercs)
            {
                foreach (var kv in m.Hire) Check(kv.Key, "용병 고용 " + m.Id);
                if (!string.IsNullOrEmpty(m.Weapon)) Check(m.Weapon, "용병 무기 " + m.Id);
            }
            foreach (var t in MercRules.Weapon) foreach (var kv in t.In) Check(kv.Key, "용병 무기 등급 " + t.Tier);
            foreach (var t in MercRules.Armor) foreach (var kv in t.In) Check(kv.Key, "용병 갑옷 등급 " + t.Tier);
            if (MercRules.SlotsByBase.Count == 0) errors.Add("용병 동행 인원 표가 비어 있음");
            foreach (var c in Creatures)
            {
                if (!string.IsNullOrEmpty(c.Model) && Creature(c.Model) == null) errors.Add($"짐승 {c.Species}: 모델을 빌려 올 종 '{c.Model}'이 없음");
                if (c.Scale <= 0) errors.Add($"짐승 {c.Species}: 크기 배율이 0 이하");
                foreach (var sk in c.Skills)
                    if (sk.Type == SkillType.Charge && sk.Range <= sk.MinRange) errors.Add($"짐승 {c.Species}: 돌진 거리(Range)가 MinRange보다 작음");
            }
            foreach (var r in Recipes)
            {
                Check(r.Out, "레시피");
                foreach (var kv in r.In) Check(kv.Key, "레시피 " + r.Out);
                if (r.Station != null && !Buildings.Exists(b => b.Station == r.Station)) errors.Add($"레시피 {r.Out}: 없는 작업대 '{r.Station}'");
            }
            foreach (var b in Buildings) Check(b.Id, "건물");
            if (Region(VillageId) == null) errors.Add("지역: 마을(village)이 없음");
            foreach (var rg in Regions)
            {
                if (rg.Size < 64) errors.Add($"지역 {rg.Id}: 크기가 너무 작음 ({rg.Size})");
                if (rg.Unlock != null && Creature(rg.Unlock) == null) errors.Add($"지역 {rg.Id}: 여는 조건 우두머리 '{rg.Unlock}'이 없음");
                foreach (var sp in rg.Pool) if (Creature(sp) == null) errors.Add($"던전 {rg.Id}: 없는 적 '{sp}'");
                if (rg.Dungeon && Creature(rg.Boss) == null) errors.Add($"던전 {rg.Id}: 보스 '{rg.Boss}'이 없음");
                foreach (var dr in rg.Treasure) Check(dr.Item, "던전 보물 " + rg.Id);
                foreach (var dr in rg.BossReward) Check(dr.Item, "던전 보스 보상 " + rg.Id);
                foreach (var h in rg.Herds)
                {
                    if (Creature(h.Species) == null) errors.Add($"지역 {rg.Id}: 없는 짐승 '{h.Species}'");
                    if (!RegionDef.Anchors.Contains(h.At)) errors.Add($"지역 {rg.Id}: 모르는 자리 '{h.At}'");
                }
            }
            for (int n = 0; n < Upgrade.Levels.Count; n++)
            {
                var u = Upgrade.Levels[n];
                if (u.Level != n + 1) errors.Add($"강화 {n + 1}단계: Level 이 {u.Level} (1부터 차례로)");
                foreach (var kv in u.In) Check(kv.Key, "강화 +" + u.Level);
                if (u.Station != null && !Buildings.Exists(b => b.Station == u.Station)) errors.Add($"강화 +{u.Level}: 없는 작업대 '{u.Station}'");
            }
            foreach (var i in Items) if (i.Kind == ItemKind.Building && Building(i.Id) == null) errors.Add($"건물 아이템 {i.Id}에 건물 정의가 없음");
            foreach (var i in Items)
            {
                if (i.Kind == ItemKind.Tool && (i.Tool == ToolType.None || ToolSlot(i.Tool) == null)) errors.Add($"도구 {i.Id}: 생산도구 칸이 없는 종류 '{i.Tool}'");
                if (i.Kind == ItemKind.Tool && i.Slot != EquipSlot.None) errors.Add($"도구 {i.Id}: 도구는 무기 칸이 아니라 생산도구 칸에 낌 (Slot 빼기)");
                if (!string.IsNullOrEmpty(i.Ammo) && Item(i.Ammo)?.Kind != ItemKind.Ammo) errors.Add($"원거리 무기 {i.Id}: 화살 '{i.Ammo}'이 Ammo 아이템이 아님");
                if (i.IsRanged && (i.Range <= 0 || i.Cooldown <= 0)) errors.Add($"원거리 무기 {i.Id}: Range·Cooldown 이 있어야 함");
                if ((!string.IsNullOrEmpty(i.Ammo) || i.Mana > 0) && i.Kind != ItemKind.Weapon) errors.Add($"{i.Id}: Ammo·Mana 는 무기에만");
            }
            return errors;
        }
    }

    /// <summary>Ammo = 화살 같은 소모품(원거리 무기가 한 발에 하나씩 씀).</summary>
    public enum ItemKind { Resource, Food, Tool, Weapon, Armor, Building, Ammo, Rune, SkillStone, Bag }
    /// <summary>생산도구 종류 (생산도구 칸 하나씩). 삽·낚싯대는 칸만 먼저 — 쓰는 곳(흙·물고기)은 나중.</summary>
    public enum ToolType { None, Axe, Pick, Shovel, Rod }
    public enum EquipSlot { None, Weapon, Head, Body, Offhand }

    /// <summary>무기·도구 계열 (아이템 id 끝말로 정함) — 공격 동작·손에 든 모양을 고른다.</summary>
    public enum WeaponFamily { None, Sword, Spear, Hammer, Bow, Staff, Axe, Pick, Shield }

    /// <summary>가방 탭. 장비 = 무기·방어구·도구·화살, 재료 = 재료·건물, 식량 = 먹을 것.</summary>
    public enum ItemTab { All, Gear, Material, Food }

    public enum StatusEffect { None, Bleed, Stun, Burn, Slow }

    /// <summary>
    /// 전투 규칙 (M9). 마무리 일격 = 계열의 마지막 이어 치기(검 3타째·창/망치/도끼 2타째) — 배율·밀쳐내기·상태 이상.
    /// 막기: 방패를 들고 막기 키를 누르는 동안 앞에서 오는 피해를 줄이고 기력을 씀. 막기 시작 직후(ParryWindow)에 맞으면 받아치기 — 피해 0, 상대 기절, 다음 한 방 배율.
    /// 상태 이상: 출혈·화상 = 그 한 방 피해의 Share 만큼을 Time 초 동안 나눠 깎음, 기절 = Time 초 동안 아무것도 못 함(우두머리는 BossStunScale 배).
    /// </summary>
    public sealed class CombatDef
    {
        public float ComboWindow = 0.6f;
        public List<FamilyCombatDef> Families = new List<FamilyCombatDef>();
        public float BlockReduce = 0.6f, BlockPerArmor = 0.02f, BlockMax = 0.9f, BlockStamina = 10f, BlockSpeed = 0.45f;
        public float ParryWindow = 0.25f, ParryStun = 1.6f, CounterTime = 1.5f, CounterBonus = 1.8f;
        public float BleedTime = 4f, BleedShare = 0.45f;
        public float BurnTime = 3f, BurnShare = 0.4f, BurnChance = 0.3f;
        public float StunTime = 1.2f, BossStunScale = 0.4f;
        /// <summary>둔화 (서리 룬): Time 초 동안 이동 속도 × Mul.</summary>
        public float SlowTime = 2.5f, SlowMul = 0.55f;
        /// <summary>몬스터 비전투 회복 (보드 w19): 싸움이 끝나고 Delay 초 뒤부터 초당 최대 체력의 Rate 만큼 찬다 (0 = 안 참).</summary>
        public float CreatureRegenDelay = 3f, CreatureRegenRate = 0.1f;

        static readonly FamilyCombatDef Plain = new FamilyCombatDef();
        public FamilyCombatDef For(WeaponFamily f) => Families.Find(x => x.Family == f) ?? Plain;
    }

    public sealed class FamilyCombatDef
    {
        public WeaponFamily Family;
        /// <summary>이어 치기 몇 타 (1 = 이어 치기 없음).</summary>
        public int Hits = 1;
        public float Finisher = 1;
        /// <summary>마무리 일격이 밀쳐내는 거리 (m, 우두머리는 안 밀림).</summary>
        public float Knock;
        /// <summary>이 계열의 상태 이상: 마무리 일격이면 반드시, 다른 타는 Chance 확률.</summary>
        public StatusEffect Status;
        public float Chance;
    }

    /// <summary>
    /// 지역 하나 (M8). 같은 섬 생성기에 지역 규칙(크기·지형 비중·짐승 표)을 넣어 만든다. 시드 고정 → 늘 같은 맵.
    /// Forest·Rock·Bad·Pond = 숲·바위 언덕·잿빛 황무지·늪(못)의 넓이 배율(0 = 없음). DarkRock = 바위 언덕의 바위 중 흑요석 바위 비율.
    /// </summary>
    public sealed class RegionDef
    {
        public string Id;
        public string Name;
        public string Desc;
        /// <summary>권장 장비 점수 (표시만, 막지 않음).</summary>
        public int Score;
        public int Size = 112;
        public int Seed = 20261201;
        public float Forest = 1, Rock = 1, Bad = 1, Pond = 1;
        public float DarkRock;
        /// <summary>던전 (M10): 들어갈 때마다 방 조각을 새로 이어 붙인다. Rooms = 보스방 앞 방 수, Pool = 전투방 적, Boss = 마지막 방.</summary>
        public bool Dungeon;
        public int Rooms = 4;
        public List<string> Pool = new List<string>();
        public string Boss;
        /// <summary>보물방 상자·보스 보상 상자 안에 넣는 것.</summary>
        public List<DropDef> Treasure = new List<DropDef>();
        public List<DropDef> BossReward = new List<DropDef>();
        /// <summary>해·주변광 밝기 배율 (던전은 어둡게).</summary>
        public float Light = 1f;
        /// <summary>지역 색 (M8, 화면용): 땅 색을 Tint 쪽으로 TintAmount 만큼 섞고, 안개·하늘은 Fog, 물은 Water 색 (hex, 없으면 기본).</summary>
        public string Tint, Fog, Water;
        public float TintAmount;
        /// <summary>이 우두머리를 잡아야 열림 (null = 처음부터).</summary>
        public string Unlock;
        /// <summary>나오는 재료 (선택 창에 보여 줄 아이템 id).</summary>
        public List<string> Loot = new List<string>();
        public List<HerdDef> Herds = new List<HerdDef>();

        [JsonIgnore] public bool IsVillage => Id == GameData.VillageId;
        public static readonly HashSet<string> Anchors = new HashSet<string> { "Camp", "Forest", "Rocks", "Badlands", "Pond", "Center" };
        /// <summary>데이터 없이 만들 때(옛 테스트) 쓰는 마을.</summary>
        public static readonly RegionDef Fallback = new RegionDef { Id = GameData.VillageId, Name = "마을" };
    }

    /// <summary>짐승 무리: At(Camp·Forest·Rocks·Badlands·Pond·Center) + (Dx, Dz) 자리에 Count 마리, R 반경 안을 돌아다님.</summary>
    public sealed class HerdDef
    {
        public string Species;
        public string At = "Center";
        public float Dx, Dz;
        public int Count = 1;
        public float R = 5;
    }

    public sealed class ToolSlotDef
    {
        public ToolType Tool;
        public string Name;      // 칸에 보이는 이름 (도끼·곡괭이·삽·낚싯대)
    }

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
        public float Range;      // 공격 사거리(m) — 0 이면 손 거리(Player.ReachRange). 창은 길게, 단검은 짧게
        public int Armor;
        public EquipSlot Slot;
        public int Heal;         // 먹으면 회복
        /// <summary>배낭(Kind = Bag): 메면 가방이 이 칸 수가 된다 (기본 Player.InventorySlots 보다 커야 뜻이 있음).</summary>
        public int BagSlots;
        public string Desc;

        // 원거리 무기 (v0.4) — Ammo 나 Mana 가 있으면 원거리: 공격 = 쏘기(Range 안의 적에게 날아감)
        /// <summary>한 발에 쓰는 소모품 아이템 id (활 = arrow). 가방에 없으면 못 쏨.</summary>
        public string Ammo;
        /// <summary>한 번에 쓰는 마나 (마법 지팡이).</summary>
        public int Mana;
        /// <summary>쏜 뒤 다음 발까지 기다리는 시간(초).</summary>
        public float Cooldown;

        [JsonIgnore] public bool IsRanged => Kind == ItemKind.Weapon && (!string.IsNullOrEmpty(Ammo) || Mana > 0);
        [JsonIgnore] public bool IsMagic => IsRanged && Mana > 0;
        /// <summary>두 손 무기(활·지팡이) — 방패와 같이 못 든다.</summary>
        [JsonIgnore] public bool TwoHanded => IsRanged;
        [JsonIgnore] public WeaponFamily Family => FamilyOf(Id, Slot);

        public static WeaponFamily FamilyOf(string id, EquipSlot slot = EquipSlot.None)
        {
            if (string.IsNullOrEmpty(id)) return WeaponFamily.None;
            if (slot == EquipSlot.Offhand || id.EndsWith("_shield")) return WeaponFamily.Shield;
            if (id.EndsWith("_sword") || id.EndsWith("_dagger")) return WeaponFamily.Sword;
            if (id.EndsWith("_spear")) return WeaponFamily.Spear;
            if (id.EndsWith("_hammer") || id.EndsWith("_club")) return WeaponFamily.Hammer;
            if (id.EndsWith("_bow")) return WeaponFamily.Bow;
            if (id.EndsWith("_staff")) return WeaponFamily.Staff;
            if (id.EndsWith("_pickaxe")) return WeaponFamily.Pick;
            if (id.EndsWith("_axe")) return WeaponFamily.Axe;
            return WeaponFamily.None;
        }

        [JsonIgnore]
        public ItemTab Tab => Kind switch
        {
            ItemKind.Weapon or ItemKind.Armor or ItemKind.Tool or ItemKind.Ammo or ItemKind.Bag => ItemTab.Gear,
            ItemKind.Food => ItemTab.Food,
            _ => ItemTab.Material,
        };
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
        /// <summary>권장 장비 점수 — 이보다 낮으면 이름표가 빨갛게 (0 = 표시 안 함).</summary>
        public int Recommended;
        public List<DropDef> Drops = new List<DropDef>();

        // ── 변종 (C2): 같은 모델에 색·크기·능력치·패턴만 바꿔 종류를 늘린다
        /// <summary>모델을 빌려 올 종 (비우면 자기 Species). 예: 우두머리 랩터 → "Velociraptor".</summary>
        public string Model;
        /// <summary>크기 배율 (모델·몸 반지름).</summary>
        public float Scale = 1f;
        /// <summary>몸 색에 곱할 색 "#RRGGBB" (비우면 그대로).</summary>
        public string Tint;
        public CreatureRank Rank;
        /// <summary>행동 패턴 부품 (돌진·땅 찍기·포효·격노) — 보스는 여러 개를 조합.</summary>
        public List<SkillDef> Skills = new List<SkillDef>();

        [JsonIgnore] public string ModelSpecies => string.IsNullOrEmpty(Model) ? Species : Model;
    }

    public enum CreatureRank { Normal, Elite, Boss }

    public enum RuneSlot { Weapon, Armor }

    /// <summary>룬 효과. 무기: 불꽃(화상 확률)·서리(둔화 확률)·천둥(기절 확률)·핏빛(출혈 확률)·흡혈(준 피해 비율 회복)·힘(공격 +비율). 방어구: 가시(받은 피해 비율 되돌림)·질주(이동 +비율)·수호(방어 +값)·활력(최대 체력 +값)·숨결(기력 회복 +비율)·재생(초당 체력).</summary>
    public enum RuneEffect { Burn, Slow, Stun, Bleed, Leech, Might, Thorns, Haste, Ward, Vigor, Breath, Mend }

    /// <summary>장비 스킬 판정 모양: 앞 부채꼴 · 내 둘레 · 앞 직선 · 노린 곳 폭발 · 가까운 적 여럿 · 내 몸 강화.</summary>
    public enum SkillShape { Arc, Circle, Line, Blast, Volley, Buff }
    public enum SkillBuff { Attack, Guard }

    /// <summary>장비 스킬 (M11a). Id = 스킬석 아이템 id.</summary>
    public sealed class GearSkillDef
    {
        public string Id;
        public string Name;
        /// <summary>이 계열 장비에만 새긴다 (검·창·망치·활·지팡이·도끼·곡괭이·방패).</summary>
        public List<WeaponFamily> Families = new List<WeaponFamily>();
        public SkillShape Shape;
        /// <summary>피해 = 공격력 × 이 값 (맞은 적마다).</summary>
        public float Damage = 1f;
        /// <summary>부채꼴·직선 길이, 폭발·여러 적 쏘기가 닿는 거리(m).</summary>
        public float Range = 3f;
        /// <summary>둘레·폭발 반경, 직선의 반 폭(m).</summary>
        public float Radius = 3f;
        /// <summary>부채꼴 각도(도).</summary>
        public float Angle = 120f;
        /// <summary>여러 적 쏘기: 몇 마리까지.</summary>
        public int Count = 3;
        public float Knock;
        /// <summary>맞은 적에게 반드시 거는 상태 이상.</summary>
        public StatusEffect Status;
        public SkillBuff Buff;
        /// <summary>강화 세기(비율)와 지속(초).</summary>
        public float Value, Duration;
        public float Cooldown = 8f;
        public float Stamina = 25f;
        /// <summary>새긴 장비를 끼면 더해지는 장비 점수.</summary>
        public int Score = 15;
        /// <summary>동작(클립 이름)과 이펙트 id (화면용 — 이펙트는 model_catalog 의 effects.&lt;Fx&gt;, 없으면 임시 모양).</summary>
        public string Anim, Fx;
        /// <summary>이펙트 색 (#RRGGBB).</summary>
        public string Color;
    }

    public sealed class RuneDef
    {
        public string Id;
        public RuneSlot Slot;
        public RuneEffect Effect;
        public float Value;
        /// <summary>새긴 장비를 끼면 더해지는 장비 점수.</summary>
        public int Score = 30;
    }

    public enum MercRole { Melee, Ranged, Healer }

    /// <summary>용병 스킬 — 무기 등급(Tier)이 되면 열린다.</summary>
    public enum MercSkillType
    {
        /// <summary>도발: Radius 안 화난 적이 Duration 초 동안 나를 노림 (전사).</summary>
        Taunt,
        /// <summary>회전베기: 둘레 Radius 안 적 모두에게 공격 × Damage (전사).</summary>
        Whirl,
        /// <summary>관통 사격: 대상에게 공격 × Damage (궁수).</summary>
        Pierce,
        /// <summary>화살비: 대상 둘레 Radius 안 적 모두에게 공격 × Damage (궁수).</summary>
        Volley,
        /// <summary>함께 치유: 누군가 체력 60% 아래면 Radius 안 나·용병 모두 Heal 회복 (치유사).</summary>
        GroupHeal,
        /// <summary>큰 치유: 누군가 체력 40% 아래면 Radius 안 모두 Heal 회복 (치유사).</summary>
        BigHeal,
    }

    public sealed class MercDef
    {
        public string Id;
        public string Name;
        /// <summary>모델 목록 id (캐릭터).</summary>
        public string Model;
        /// <summary>손에 보일 무기 아이템 id (모습만, 비우면 모델 그대로).</summary>
        public string Weapon;
        /// <summary>몸 색에 곱할 색 "#RRGGBB".</summary>
        public string Tint;
        public MercRole Role;
        public int Hp = 100;
        public int Damage = 8;
        public int Armor = 2;
        public float AttackRange = 2f;
        public float Cooldown = 1.2f;
        public float Speed = 4.6f;
        /// <summary>치유사: 한 번에 회복 (무기 등급이 오르면 같이 오름).</summary>
        public int Heal;
        public Dictionary<string, int> Hire = new Dictionary<string, int>();
        public List<MercSkillDef> Skills = new List<MercSkillDef>();
        public string Desc;
    }

    public sealed class MercSkillDef
    {
        public MercSkillType Type;
        public string Name;
        /// <summary>이 무기 등급부터 씀.</summary>
        public int Tier = 2;
        public float Cooldown = 10f;
        public float Radius = 4f;
        public float Damage = 1.5f;
        public int Heal;
        public float Duration = 5f;
    }

    public sealed class MercRulesDef
    {
        /// <summary>기지 등급(0~3)별 같이 다닐 수 있는 인원.</summary>
        public List<int> SlotsByBase = new List<int> { 1, 1, 2, 3 };
        /// <summary>쓰러지면 숙소에서 쉬는 시간(초) — 지나면 다시 합류.</summary>
        public float Rest = 45f;
        /// <summary>무기 등급 하나마다 공격·치유 +비율.</summary>
        public float WeaponBonus = 0.5f;
        /// <summary>갑옷 등급 하나마다 최대 체력 +비율, 방어 +값.</summary>
        public float ArmorHpBonus = 0.4f;
        public int ArmorPerTier = 4;
        /// <summary>같이 다니는 동안 초당 체력 회복.</summary>
        public float Regen = 1f;
        public List<MercTierDef> Weapon = new List<MercTierDef>();
        public List<MercTierDef> Armor = new List<MercTierDef>();

        public MercTierDef WeaponStep(int tier) => Weapon.Find(t => t.Tier == tier);
        public MercTierDef ArmorStep(int tier) => Armor.Find(t => t.Tier == tier);
    }

    /// <summary>용병 무기·갑옷 등급 하나 (용병 숙소 옆에서, 기지 등급 BaseLevel 이상).</summary>
    public sealed class MercTierDef
    {
        public int Tier;
        public int BaseLevel;
        public Dictionary<string, int> In = new Dictionary<string, int>();
    }

    /// <summary>몬스터 행동 패턴 종류.</summary>
    public enum SkillType
    {
        /// <summary>돌진: 거리를 두고 노려보다(Windup) 정한 방향으로 빠르게 달려 부딪힘.</summary>
        Charge,
        /// <summary>땅 찍기: 제자리에서 준비(Windup) 후 둘레 Radius 안 모두에게 피해.</summary>
        Slam,
        /// <summary>포효: 싸움이 시작되면(또는 체력이 HpBelow 아래로) Radius 안 동료를 불러 같이 덤비게 함.</summary>
        Roar,
        /// <summary>격노: 체력이 HpBelow 아래로 떨어지면 빨라지고 공격 간격이 짧아짐(한 번).</summary>
        Enrage,
    }

    public sealed class SkillDef
    {
        public SkillType Type;
        /// <summary>다시 쓰기까지(초).</summary>
        public float Cooldown = 8f;
        /// <summary>준비 시간(초) — 바닥에 경고가 보이는 동안. 이때 구르거나 벗어나면 피함.</summary>
        public float Windup = 0.8f;
        /// <summary>피해 = 기본 공격 피해 × 이 값.</summary>
        public float Damage = 1.5f;
        /// <summary>땅 찍기·포효 반경, 돌진의 부딪히는 폭(m).</summary>
        public float Radius = 4f;
        /// <summary>돌진: 이 거리 안에서 쓰고(최소 MinRange), 이만큼 달린다(m).</summary>
        public float Range = 10f;
        public float MinRange = 4f;
        /// <summary>돌진 속도 = 달리기 속도 × 이 값. 격노 속도 배율로도 씀.</summary>
        public float Speed = 2.5f;
        /// <summary>체력 비율이 이 아래로 떨어지면 발동 (격노·포효, 0 = 싸움 시작 때).</summary>
        public float HpBelow;
    }

    /// <summary>장비 점수 = 무기(공격×속도×Weapon) + 방어구 방어 합×Armor. 강화 수치를 반영.</summary>
    public sealed class GearScoreDef
    {
        public float Weapon = 10f;
        public float Armor = 10f;
    }

    public sealed class BuildingDef
    {
        public string Id;        // 건물 아이템 id 와 같음
        public string Station;   // campfire, workbench, forge, anvil (작업대 종류) 또는 null
        public int Storage;      // 보관 칸 수 (0 = 보관함 아님)
        public bool Blocks = true;
        public float Heal;       // 가까이 있으면 초당 회복
        /// <summary>이 건물이 있으면 기지 등급이 적어도 이만큼 (작업대 1·돌 화로 2·뼈 모루 3, 0 = 상관없음).</summary>
        public int BaseLevel;
    }

    public sealed class UpgradeDef
    {
        /// <summary>강화 한 단계마다 공격력·방어력이 이 비율만큼 오름 (최소 +1).</summary>
        public float Bonus = 0.15f;
        public List<UpgradeLevelDef> Levels = new List<UpgradeLevelDef>();
        [JsonIgnore] public int MaxLevel => Levels.Count;
        public UpgradeLevelDef Step(int level) => level >= 1 && level <= Levels.Count ? Levels[level - 1] : null;
    }

    /// <summary>+Level 로 올리는 비용과 가까이 있어야 하는 시설.</summary>
    public sealed class UpgradeLevelDef
    {
        public int Level;
        public string Station;
        public Dictionary<string, int> In = new Dictionary<string, int>();
    }

    public sealed class BaseDef
    {
        /// <summary>모닥불에서 이 거리(m) 안이 '기지 안'.</summary>
        public float Radius = 8f;
        /// <summary>모닥불 회복 = 기본 × (1 + 이 값 × 기지 등급).</summary>
        public float HealPerLevel = 0.5f;
        /// <summary>기지 안 기력·마나 회복 = 기본 × (1 + 이 값 × 기지 등급).</summary>
        public float RegenPerLevel = 0.5f;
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
        /// <summary>생산도구로 맞는 자원을 칠 때 피해 배율 (도구 공격력 × 이 값). 맞는 도구가 없으면 맨손 피해.</summary>
        public float ToolBonus = 4f;

        // 전투 손맛 (v0.3)
        /// <summary>공격 피해 흔들림: 무기 공격력 × (1 ± 이 값).</summary>
        public float DamageSpread = 0.2f;
        public float CritChance = 0.1f;
        public float CritMultiplier = 1.5f;

        // 기력 (구르기에만 씀 — 달리기는 기력 없이, 12-04 사용자 결정)
        public float MaxStamina = 100f;
        public float RollCost = 25f;
        public float RollCooldown = 0.6f;
        /// <summary>구르기 시작부터 이 시간(초) 동안 공룡에게 안 맞음.</summary>
        public float RollInvulnerable = 0.4f;
        public float RollDistance = 3.2f;
        /// <summary>달리기 속도 배율 (Shift 를 누르는 동안, 기력 안 씀).</summary>
        public float RunSpeed = 1.6f;
        /// <summary>안 쓰고 StaminaDelay 초가 지나면 초당 이만큼 참.</summary>
        public float StaminaRegen = 25f;
        public float StaminaDelay = 1f;
        // 마나 (마법 무기에만 씀) — 천천히 참
        public float MaxMana = 100f;
        public float ManaRegen = 5f;
        /// <summary>Tab 으로 고를 수 있는 적까지의 거리(m) — 화면에 보이는 것 중에서.</summary>
        public float TargetRange = 30f;
        public float Regen = 0.4f;
        public float StationRange = 3.2f;
        public float ReachRange = 1.9f;
        public int InventorySlots = 24;
    }
}
