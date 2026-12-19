using System.Collections.Generic;
using System.IO;
using Horango.Core;
using Horango.Fx;
using Horango.Input;
using Horango.Player;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango
{
    /// <summary>
    /// 시작점. 씬에는 이 컴포넌트 하나만 두고 섬·캐릭터·카메라·조명·UI를 전부 코드로 만든다.
    /// 저장: 30초마다·끌 때·F5 자동 저장, 켤 때 이어하기. F9 두 번 = 새 게임.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public int Seed = IslandGenerator.DefaultSeed;
        /// <summary>false 면 저장 파일을 읽지도 쓰지도 않음 (자동 시연·테스트용)</summary>
        public bool UseSave = true;

        public GameState State { get; private set; }
        public WorldContext World { get; private set; }
        public PlayerController Player { get; private set; }
        public CameraRig Rig { get; private set; }
        public Hud Hud { get; private set; }
        public InputReader Input { get; private set; }
        public MercsView Mercs { get; private set; }
        /// <summary>타이틀 화면·일시정지 메뉴·설정 (HUD와 따로, 지역을 옮겨도 남음).</summary>
        public GameMenus Menus { get; private set; }
        /// <summary>저장 파일에서 이어서 시작했나 (타이틀의 [이어하기]·새 게임 확인).</summary>
        public bool LoadedSave { get; private set; }
        /// <summary>시험용: 배치 실행·저장을 안 쓰는 실행에서도 타이틀 화면부터 (TitlePlayTest).</summary>
        public bool ForceTitle;
        /// <summary>장면을 다시 불러올 때 한 번 타이틀을 건너뜀 (새 게임).</summary>
        static bool skipTitleOnce;

        float autosave = 30f, newGameArmed;
        /// <summary>사냥터에 나와 있는 동안 떠나 온 마을 (M8 — 메모리에는 한 지역만, 마을은 저장 형태로 들고 있음).</summary>
        SaveData village;
        bool traveling;
        public bool Traveling => traveling;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

        /// <summary>보드 '데이터' 탭이 쓰는 수치 덮어쓰기 (바꾼 칸만). 없으면 원본 그대로.</summary>
        public static string OverridesPath => Path.Combine(Application.persistentDataPath, "data_overrides.json");
        /// <summary>이번 판에 적용된 보드 수치 칸 수 (0 = 원본 그대로).</summary>
        public static int OverrideCells { get; private set; }

        /// <param name="overridesPath">시험용 (기본: <see cref="OverridesPath"/>)</param>
        public static GameData LoadData(bool useOverrides = false, string overridesPath = null)
        {
            var json = Resources.Load<TextAsset>("Data/game_data").text;
            OverrideCells = 0;
            overridesPath ??= OverridesPath;
            if (useOverrides && File.Exists(overridesPath))
            {
                try
                {
                    var notes = new List<string>();
                    var merged = GameData.ParseSafe(GameData.ApplyOverrides(json, File.ReadAllText(overridesPath), out int cells, notes));
                    foreach (var n in notes) Debug.LogWarning("[horango] 보드 수치: " + n);
                    var errors = merged?.Validate() ?? new List<string> { "읽지 못함" };
                    if (errors.Count == 0)
                    {
                        OverrideCells = cells;
                        if (cells > 0) Debug.Log($"[horango] 보드에서 고친 수치 {cells}칸 적용: {overridesPath}");
                        return merged;
                    }
                    foreach (var e in errors) Debug.LogWarning("[horango] 보드 수치에 문제가 있어 원래 값으로 시작: " + e);
                }
                catch (System.Exception e) { Debug.LogWarning("[horango] 보드 수치 파일을 못 읽어 원래 값으로 시작: " + e.Message); }
            }
            var data = GameData.Parse(json);
            foreach (var e in data.Validate()) Debug.LogError("[horango] 데이터 오류: " + e);
            return data;
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            if (System.Environment.GetCommandLineArgs() is var args && (System.Array.IndexOf(args, "-demo") >= 0 || System.Array.IndexOf(args, "-highlight") >= 0)) UseSave = false;
            var data = LoadData(UseSave);  // 자동 시연·하이라이트는 보드 수치 없이 원본으로
            GameOptions.Load(UseSave);     // 설정(음량·품질·화면) — 자동 시연은 저장된 값 대신 기본값으로
            var island = IslandGenerator.Generate(data);
            State = UseSave ? TryLoad(data, island) : null;
            LoadedSave = State != null;
            if (State == null) State = GameState.NewGame(data, island);
            // 하이라이트 영상(티라노)은 잿불 산에서 바로
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-highlight") >= 0)
                State = Expedition.Move(State, IslandGenerator.Generate(data, "emberpeak"), ref village);
            BuildScene();
            Menus = GameMenus.Create(this);
            // 타이틀 화면부터 — 자동 시연·하이라이트·배치 실행·새 게임 직후는 건너뛰고 바로 게임으로
            bool title = ForceTitle || (!skipTitleOnce && StartRules.ShowTitle(System.Environment.GetCommandLineArgs(), Application.isBatchMode, UseSave));
            skipTitleOnce = false;
            if (title) Menus.ShowTitle();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-demo") >= 0)
                gameObject.AddComponent<DemoDirector>().OutDir = DemoDirector.ArgDir();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-highlight") >= 0)
                gameObject.AddComponent<HighlightDirector>().OutDir = HighlightDirector.ArgDir();
        }

        GameState TryLoad(GameData data, Island island)
        {
            try
            {
                if (!File.Exists(SavePath)) return null;
                var save = SaveData.FromJson(File.ReadAllText(SavePath));
                if (save == null || save.Seed != Seed) return null;
                var s = save.Restore(data, island);
                Debug.Log("[horango] 이어하기: " + SavePath);
                return s;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[horango] 저장 파일을 못 읽어 새로 시작: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 지역 옮기기 (M8): 갈 수 있는지 보고, 새 맵 상태를 만든 뒤 화면을 통째로 다시 짓는다 (장면을 다시 불러오지 않음 — 자동 시연이 끊기지 않게).
        /// </summary>
        public bool Travel(string regionId)
        {
            if (traveling || State == null) return false;
            if (!State.Regions.CanTravel(regionId, out var why)) { Hud.Toast(why, UiKit.Bad); return false; }
            StartCoroutine(TravelRoutine(regionId));
            return true;
        }

        System.Collections.IEnumerator TravelRoutine(string regionId)
        {
            traveling = true;
            Fx.Sfx.Play("open");
            var data = State.Data;
            bool dungeon = data.Region(regionId)?.Dungeon ?? false;   // 던전은 들어갈 때마다 새 모양
            var next = Expedition.Move(State, IslandGenerator.Generate(data, regionId, dungeon ? System.Environment.TickCount & 0x7fffffff : (int?)null), ref village);
            Teardown();
            yield return null;   // 지운 것이 실제로 사라진 다음 프레임에 새로 짓기 (카메라·HUD 이름이 겹치지 않게)
            State = next;
            BuildScene(arrived: true);
            traveling = false;
            Save();
        }

        void Teardown()
        {
            if (Hud != null) Destroy(Hud.gameObject);
            if (Rig != null) Destroy(Rig.gameObject);
            if (Mercs != null) Destroy(Mercs);
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            Hud = null; Rig = null; Mercs = null; Player = null; World = null;
        }

        void BuildScene(bool arrived = false)
        {
            World = WorldContext.Build(State, transform);
            Input = new InputReader();
            Hud = Hud.Create(State, Input);
            var pos = State.PlayerPos;
            var view = CharacterView.Create(transform, new Vector3(pos.X, 0, pos.Z), 180f);
            view.name = "Player";
            Player = view.gameObject.AddComponent<PlayerController>();
            Player.Init(State, World.Terrain, Input, Hud, World.View, World.Buildings, World.Creatures);
            foreach (var c in World.Creatures)
            {
                c.PlayerPos = () => State.PlayerPos;
                c.OnHitPlayer = (cv, dmg) => { };
                c.OnEvent = (cv, e) =>
                {
                    var d = cv.State.Def;
                    if (e == "roar" && d.Rank != CreatureRank.Normal) Hud.Toast($"{d.Name}의 포효! 주변 무리가 몰려와요", UiKit.Bad);
                    else if (e == "enrage") Hud.Toast($"{d.Name}이(가) 격노했어요!", UiKit.Bad);
                };
            }
            // 상태 이상·지속 피해 글자 (M9)
            State.CreatureStatus += (cs, e) =>
            {
                if (!World.ByState.TryGetValue(cs, out var v) || v == null) return;
                var (txt, col) = e == StatusEffect.Bleed ? ("출혈", new Color(0.95f, 0.3f, 0.3f)) : e == StatusEffect.Burn ? ("화상", new Color(1f, 0.6f, 0.2f))
                    : e == StatusEffect.Slow ? ("둔화", new Color(0.55f, 0.85f, 1f)) : ("기절", new Color(1f, 0.92f, 0.4f));
                Hud.Float(v.transform.position + Vector3.up * (v.Radius * 1.6f + 1.6f), txt, col, 24);
            };
            State.CreatureDot += (cs, dmg, e) =>
            {
                if (!World.ByState.TryGetValue(cs, out var v) || v == null) return;
                Hud.Float(v.transform.position + Vector3.up * (v.Radius * 1.4f + 0.9f), dmg.ToString(), e == StatusEffect.Burn ? new Color(1f, 0.6f, 0.25f) : e == StatusEffect.None ? new Color(0.75f, 0.9f, 0.55f) : new Color(0.9f, 0.35f, 0.35f), 18);
            };
            Mercs = MercsView.Create(gameObject, State, World.Terrain, Hud, Player, World.ByState);
            Hud.BarSource = key => key is CreatureView c && c != null
                ? (c.transform.position + Vector3.up * c.BarHeight, (float)c.State.Hp / c.State.Def.Hp, !c.State.Dead)
                : key is MercView mv && mv != null
                ? (mv.transform.position + Vector3.up * (mv.Height + 0.45f), mv.State.Hp / Mathf.Max(1, State.Merc.MaxHp(mv.State)), mv.State.Active)
                : ((Vector3, float, bool)?)null;
            Hud.Touch.Building = () => Player.Building;
            Hud.Touch.CanBlock = () => State.Combat.CanBlock;
            Hud.QuickUse = i => Player.UseQuick(i);
            Hud.SkillUse = i => Player.UseSkill(i);
            Hud.QuickHidden = () => Player.Building;
            Rig = CameraRig.Create(Player.transform);
            Hud.Travel = id => Travel(id);
            var rg = State.Region;
            if (arrived)
                Hud.Toast(rg.IsVillage ? $"{rg.Name}로 돌아왔어요" : $"{rg.Name} — 권장 점수 {rg.Score} · 화톳불에서 마을로 돌아가요", UiKit.Gold);
            else
                Hud.Toast(File.Exists(SavePath) && UseSave ? "이어서 시작해요" : "변경 땅의 화톳불 곁에서 눈을 떴어요 — 나무와 돌을 모아 보세요 (E)", UiKit.Gold);
            if (OverrideCells > 0) Hud.Toast($"보드에서 고친 수치 {OverrideCells}칸으로 시작해요", UiKit.Gold);
            GameOptions.ApplyScene(World.Sun, Rig.Camera);   // 화면 품질 (해·카메라가 새로 생길 때마다)
        }

        void Update()
        {
            if (State == null || traveling || Hud == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            // 타이틀·일시정지 메뉴가 떠 있으면 게임 입력·게임 시계를 건너뛴다 (시간 배율도 0)
            Input.Blocked = Menus != null && Menus.Tick();
            if (Input.Blocked) return;
            Input.Tick();
            State.Clock.Tick(dt);

            if (Input.Pressed(GameAction.Inventory)) Hud.ToggleInventory();
            if (Input.Pressed(GameAction.Craft)) Hud.ToggleCraft();
            if (Input.Pressed(GameAction.Mercs)) Hud.ToggleMercs();
            if (Input.Pressed(GameAction.Build)) Player.ToggleBuild();
            if (Input.Pressed(GameAction.DepositAll) && !Player.Building) Hud.DepositAllToChest();
            // Esc 는 닫을 것(창·건축·타겟)이 있으면 그걸 닫고, 없으면 일시정지 메뉴. 패드 Start 는 언제나 일시정지
            bool escBusy = Input.Pressed(GameAction.Cancel) && (Hud.AnyPanelOpen || Player.Building || Player.Target != null);
            if (Input.Pressed(GameAction.Cancel))
            {
                // Esc: 창·건축 모드가 있으면 그걸 닫고, 없으면 타겟 취소
                if (Hud.AnyPanelOpen || Player.Building) { Hud.CloseAll(); Player.ExitBuild(); }
                else Player.ClearTarget();
            }
            if (Input.Pressed(GameAction.Pause) && !escBusy && Menus != null)
            {
                Hud.CloseAll();
                Player.ExitBuild();
                Menus.OpenPause();
                return;
            }
            if (Input.Pressed(GameAction.Save)) { Save(); Hud.Toast("저장했어요", UiKit.Good); }
            if (Input.Pressed(GameAction.TouchMode))
            {
                Hud.SetTouchMode(!Hud.TouchMode, true);
                Hud.Toast(Hud.TouchMode ? "터치 모드 켬 — 화면 조이스틱·버튼 (F2로 끄기)" : "터치 모드 끔", UiKit.Gold);
            }
            if (Input.Pressed(GameAction.ToonLook))
            {
                var m = Toon.Toggle();
                Hud.Toast(m == ToonMode.Off ? "툰 화면 끔 (F3)" : "툰 화면 켬 — 캐릭터·몬스터·무기 (F3)", UiKit.Gold);
            }
            if (Input.Pressed(GameAction.CameraView))
            {
                var v = Rig.NextView();
                Hud.Toast($"카메라 {v.Name} — 내려다보는 각도 {v.Pitch:0}°·거리 {v.Distance:0}m (F4)", UiKit.Gold);
            }
            if (Input.Pressed(GameAction.LookStyle))
            {
                // 바닥 재질·조명·카메라 거리는 세상을 세울 때 정해져서 여기서는 선택만 저장한다 (외곽선만 바로 바뀜)
                bool painted = !Look.Painted;
                Look.SetStyle(painted ? LookStyle.Painted : LookStyle.Classic, true);
                Toon.SetMode(painted ? ToonMode.Off : ToonMode.Actors, true);
                Hud.Toast(painted ? "화면 방식: 그림 세상 (시험) — 지역을 옮기거나 다시 시작하면 바뀌어요 (F6)" : "화면 방식: 예전 화면 — 지역을 옮기거나 다시 시작하면 바뀌어요 (F6)", UiKit.Gold);
            }
            if (Input.Pressed(GameAction.NewGame))
            {
                if (Time.time < newGameArmed) { NewGame(); return; }
                newGameArmed = Time.time + 2f;
                Hud.Toast("새 게임을 시작하려면 F9를 한 번 더 누르세요 (지금 저장은 지워져요)", UiKit.Bad);
            }

            World.View.UpdateCutaway(Player.transform.position);

            autosave -= dt;
            if (autosave <= 0) { autosave = 30f; Save(); }

            if (Rig != null && CameraShake.Amount > 0)
            {
                Rig.transform.position += Random.insideUnitSphere * CameraShake.Amount * 0.25f;
                CameraShake.Amount = Mathf.MoveTowards(CameraShake.Amount, 0, dt * 1.5f);
            }
        }

        public void Save()
        {
            if (!UseSave || State == null) return;
            try
            {
                var tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, SaveData.From(State).WithWorld(State.InVillage ? null : village).ToJson());
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
                Hud?.SetSaveNote("저장됨 " + System.DateTime.Now.ToString("HH:mm:ss"));
            }
            catch (System.Exception e) { Debug.LogWarning("[horango] 저장 실패: " + e.Message); }
        }

        void NewGame()
        {
            if (UseSave && File.Exists(SavePath)) File.Delete(SavePath);
            skipTitleOnce = true;   // 새 게임은 타이틀을 다시 거치지 않고 바로 시작
            Reload();
        }

        static void Reload() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);

        /// <summary>타이틀 [새 게임] (저장이 있으면 확인을 거친 뒤): 저장을 지우고 처음부터.</summary>
        public void StartNewGame() => NewGame();

        /// <summary>일시정지 [타이틀로]: 저장하고 타이틀 화면으로.</summary>
        public void ReturnToTitle()
        {
            Save();
            Reload();
        }

        /// <summary>[끝내기]: 저장하고 게임을 끈다 (에디터에선 플레이를 멈춤).</summary>
        public void Quit()
        {
            if (!FreshOnTitle) Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>저장 없이 켜서 아직 타이틀 화면인가 — 이때 끄면 저장을 만들지 않는다 (시작도 안 한 판에 [이어하기]가 생기지 않게).</summary>
        bool FreshOnTitle => !LoadedSave && Menus != null && Menus.TitleOpen;

        void OnApplicationQuit() { if (!traveling && !FreshOnTitle) Save(); }
    }

    /// <summary>섬 하나를 이루는 화면들. 게임(GameApp)과 에디터 사진 도구가 같이 쓴다.</summary>
    public sealed class WorldContext
    {
        public GameState State;
        public Island Island => State.Island;
        public TerrainView Terrain;
        public WorldView View;
        public BuildingView Buildings;
        public DungeonView Dungeon;
        public Light Sun;
        public readonly List<CreatureView> Creatures = new List<CreatureView>();
        public readonly Dictionary<CreatureState, CreatureView> ByState = new Dictionary<CreatureState, CreatureView>();

        public static WorldContext Build(GameState state, Transform parent)
        {
            var ctx = new WorldContext { State = state };
            var t0 = Time.realtimeSinceStartup;
            ctx.Sun = Look.Setup(parent, state.Region);
            ctx.Terrain = TerrainView.Build(state.Island, parent);
            ctx.View = WorldView.Build(state.Island, ctx.Terrain, parent);
            ctx.View.Bind(state);
            ctx.Dungeon = DungeonView.Build(state, ctx.Terrain, ctx.Sun, parent);   // 던전일 때만 (아니면 null)
            ctx.Buildings = new BuildingView(state, ctx.Terrain, parent);
            var creatures = new GameObject("Creatures").transform;
            creatures.SetParent(parent, false);
            var byState = ctx.ByState;
            foreach (var cs in state.Creatures)
            {
                var c = CreatureView.Create(cs, state, ctx.Terrain, creatures);
                if (c == null) continue;
                ctx.Creatures.Add(c);
                byState[cs] = c;
            }
            state.CreatureChanged += cs => { if (byState.TryGetValue(cs, out var v) && v != null) v.OnStateChanged(); };
            Debug.Log($"[horango] 섬 생성 {Time.realtimeSinceStartup - t0:F1}초 — 캘 것 {state.Nodes.Count}개, 건물 {state.Buildings.Count}개, 짐승 {ctx.Creatures.Count}마리");
            return ctx;
        }
    }
}
