using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using UnityEngine;

namespace Horango.World
{
    /// <summary>
    /// 공룡 한 마리의 화면 (모델·애니메이션·쓰러진 뒤 가라앉기). 체력·죽음·드랍은 CombatSystem이,
    /// 배회·도망·추격·공격 타이밍 판단은 Core의 <see cref="CreatureBrain"/>이 한다.
    /// </summary>
    public sealed class CreatureView : MonoBehaviour
    {
        public sealed class Species
        {
            public string Model;
            public float WalkSpeed, WalkAnim;
            /// <summary>사람형 (M10 드라우그): 캐릭터 몸(같은 뼈대) + 손에 든 무기, 동작 이름은 Anims 로 바꿔 부름.</summary>
            public bool Humanoid;
            /// <summary>어두운 던전에서도 보이게 몸 색을 밝히는 배수(0 = 그대로)와 손에 든 무기 크기 배수(0 = 그대로).</summary>
            public float Lift, WeaponScale;
            public string Weapon;
            public float Length;
            public Dictionary<string, string> Anims;
        }

        static readonly Dictionary<string, string> HumanAnims = new Dictionary<string, string>
        {
            ["idle"] = "Idle", ["walk"] = "Walking_A", ["run"] = "Running_A", ["attack"] = "1H_Melee_Attack_Chop", ["death"] = "Death_A",
        };

        /// <summary>
        /// 종 → 모델 목록 id와 걷는 속도 (화면용). 몸길이(m)는 model_catalog.json 의 size_m.width, 체력·피해는 game_data.json.
        /// </summary>
        public static readonly Dictionary<string, Species> Table = new Dictionary<string, Species>
        {
            // 북유럽 들짐승 (CC0, tools/convert_animals.py — 동작 이름을 Idle·Walk·Run·Attack·Death 로 맞춰 둠).
            // 종 이름(키)은 저장 파일·테스트·시연이 써서 공룡 때 것 그대로 둔다. 몸길이는 모델 목록의 size_m.width.
            // 화면에 보이는 이름은 game_data.json 의 Name: 늑대·사슴·멧돼지·들소·큰뿔사슴. 티라노는 맞는 CC0 모델(곰)이 없어 아직 공룡.
            ["Velociraptor"] = new Species { Model = "creatures.wolf", WalkSpeed = 1.8f, WalkAnim = 1.4f },
            ["Parasaurolophus"] = new Species { Model = "creatures.deer", WalkSpeed = 1.3f, WalkAnim = 1.15f },
            ["Stegosaurus"] = new Species { Model = "creatures.boar", WalkSpeed = 1.0f, WalkAnim = 1.4f },
            ["Triceratops"] = new Species { Model = "creatures.bison", WalkSpeed = 1.1f, WalkAnim = 0.6f },
            ["Apatosaurus"] = new Species { Model = "creatures.stag", WalkSpeed = 1.1f, WalkAnim = 0.6f },
            ["Trex"] = new Species { Model = "creatures.trex", WalkSpeed = 1.6f, WalkAnim = 0.9f },
            // 사람형 몬스터 (원화 3D, 주인공과 같은 뼈대·동작) — 크기는 game_data 의 Scale
            ["Draugr"] = new Species { Model = "creatures.draugr", WalkSpeed = 1.2f, WalkAnim = 1f, Humanoid = true, Weapon = "stone_sword", Length = 1.6f, Lift = 1.55f, Anims = HumanAnims },
            ["DraugrBrute"] = new Species { Model = "creatures.draugr_brute", WalkSpeed = 1.2f, WalkAnim = 1f, Humanoid = true, Weapon = "stone_axe", Length = 1.6f, Lift = 1.55f, Anims = HumanAnims },
            ["GraveKing"] = new Species { Model = "creatures.barrow_king", WalkSpeed = 1.1f, WalkAnim = 0.9f, Humanoid = true, Weapon = "barrow_king_sword", WeaponScale = 0.85f, Length = 1.8f, Lift = 1.6f,
                Anims = new Dictionary<string, string>(HumanAnims) { ["attack"] = "2H_Melee_Attack_Chop" } },
        };

        public string SpeciesName { get; private set; }
        public CreatureState State { get; private set; }
        public CreatureBrain Brain { get; private set; }
        /// <summary>몸길이(m) — 모델 목록 크기.</summary>
        public float Length { get; private set; }
        public float Radius => Length * 0.22f;
        /// <summary>머리 위 체력 막대 높이(m). 길고 낮은 몸은 몸길이로, 키가 큰 네발짐승(뿔 달린 사슴 등)은 잰 키로.</summary>
        public float BarHeight { get; private set; }
        public Vec2 Pos { get => State.Pos; set => State.Pos = value; }

        GameState game;
        TerrainView terrain;
        Animation anim;
        Transform model;
        string playing;
        float sinkDepth;

        public System.Func<Vec2> PlayerPos;
        public System.Action<CreatureView, int> OnHitPlayer;
        /// <summary>패턴 사건 ("roar"·"slam"·"charge"·"enrage") — 알림용.</summary>
        public System.Action<CreatureView, string> OnEvent;

        Transform warnDisc, warnLane;   // 패턴 준비 중 바닥 경고 (원·길)
        Material warnMat;

        public static CreatureView Create(CreatureState cs, GameState game, TerrainView terrain, Transform parent)
        {
            var spawn = cs.Spawn;
            var def = cs.Def;
            string modelSpecies = def != null ? def.ModelSpecies : spawn.Species;
            if (!Table.TryGetValue(modelSpecies, out var sp))
            {
                Debug.LogWarning($"[horango] 공룡 화면 정보 없음(CreatureView.Table): {modelSpecies}");
                return null;
            }
            float scale = def != null && def.Scale > 0 ? def.Scale : 1f;
            var brain = new CreatureBrain(cs, game, sp.WalkSpeed, sp.WalkAnim);
            var pos = new Vector3(cs.Pos.X, terrain.HeightAt(cs.Pos.X, cs.Pos.Z), cs.Pos.Z);
            GameObject holder;
            if (sp.Humanoid)
            {
                var body = CharacterView.Create(parent, pos, brain.Yaw, sp.Model);
                if (body == null) return null;
                if (sp.WeaponScale > 0) body.WeaponScale = sp.WeaponScale;
                if (!string.IsNullOrEmpty(sp.Weapon)) body.ShowWeapon(sp.Weapon);
                holder = body.gameObject;
            }
            else holder = Models.Place(sp.Model, parent, pos, brain.Yaw, pose: "idle");
            if (holder == null) return null;
            var c = holder.AddComponent<CreatureView>();
            c.anims = sp.Anims;
            float length = sp.Length > 0 ? sp.Length : Models.Entry(sp.Model)?.Width ?? 0;
            if (length <= 0 && Models.MeasureBounds(holder, out var b)) length = Mathf.Max(b.size.x, b.size.z);
            c.Length = (length > 0 ? length : 3f) * scale;
            if (scale != 1f) holder.transform.localScale *= scale;
            if (def != null && !string.IsNullOrEmpty(def.Tint) && ColorUtility.TryParseHtmlString(def.Tint, out var tint)) Toon.Tint(holder, tint);
            else if (sp.Lift > 0) Toon.Tint(holder, new Color(sp.Lift, sp.Lift, sp.Lift * 1.04f));
            c.BarHeight = c.Radius * 1.6f + 1.2f;
            if (!sp.Humanoid && Models.MeasureBounds(holder, out var tall)) c.BarHeight = Mathf.Max(c.BarHeight, tall.size.y + 0.35f);
            brain.Radius = c.Radius;
            cs.Radius = c.Radius;
            c.SpeciesName = spawn.Species;
            c.State = cs;
            c.Brain = brain;
            c.game = game;
            c.terrain = terrain;
            c.model = holder.transform.childCount > 0 ? holder.transform.GetChild(0) : holder.transform;
            c.anim = holder.GetComponentInChildren<Animation>();
            if (c.anim != null)
                foreach (AnimationState st in c.anim)
                {
                    string n = st.name.ToLowerInvariant();
                    st.wrapMode = n.Contains("death") ? WrapMode.ClampForever : n.Contains("attack") || n.Contains("jump") ? WrapMode.Once : WrapMode.Loop;
                }
            c.Play("idle", 1f);
            if (brain.Current == CreatureBrain.Mode.Dead) c.gameObject.SetActive(false);
            return c;
        }

        Dictionary<string, string> anims;

        void Play(string key, float speed, bool restart = false)
        {
            if (anim == null) return;
            if (anims != null && anims.TryGetValue(key, out var mapped)) key = mapped;
            var clip = Models.FindClip(anim, key);
            if (clip == null) return;
            anim[clip.name].speed = speed;
            if (playing == clip.name && !restart) return;
            playing = clip.name;
            if (restart) anim[clip.name].time = 0;
            anim.CrossFade(clip.name, 0.2f);
        }

        /// <summary>판단 쪽이 고른 동작을 튼다.</summary>
        void ApplyAnim()
        {
            if (Brain.TakeAnim(out var key, out var speed, out var restart)) Play(key, speed, restart);
        }

        void OnSkillEvent(string e)
        {
            float big = Mathf.Clamp(Length / 4f, 0.6f, 2f);
            switch (e)
            {
                case "slam": CameraShake.Kick(0.35f * big); Sfx.Play("mine"); break;
                case "roar": CameraShake.Kick(0.25f * big); Shaker.Shake(model.gameObject, 5f, 0.5f); break;
                case "charge": Sfx.Play("roll"); break;
                case "enrage": HitFlash.Flash(model.gameObject, 0.3f, 0.9f); break;
            }
            OnEvent?.Invoke(this, e);
        }

        /// <summary>사진용: 패턴을 준비시키고 경고가 다 찬 모습으로 그린다.</summary>
        public bool ShowSkillWarning(SkillType type, Vec2 player)
        {
            if (!Brain.ForceSkill(type, Time.time - 5f, player)) return false;
            UpdateWarning();
            return true;
        }

        /// <summary>패턴 준비 중이면 바닥에 빨간 경고 (땅 찍기 = 원, 돌진 = 가는 길). 준비 시간 동안 차오른다.</summary>
        void UpdateWarning()
        {
            var sk = Brain.Casting;
            bool show = sk != null && Brain.Winding;
            bool slam = show && sk.Type == SkillType.Slam;
            bool lane = show && sk.Type == SkillType.Charge;
            if (warnDisc != null && warnDisc.gameObject.activeSelf != slam) warnDisc.gameObject.SetActive(slam);
            if (warnLane != null && warnLane.gameObject.activeSelf != lane) warnLane.gameObject.SetActive(lane);
            if (!slam && !lane) return;

            float k = Mathf.Clamp01((Time.time - Brain.CastStartedAt) / Mathf.Max(0.05f, sk.Windup));
            float grow = 0.35f + 0.65f * k;
            if (slam)
            {
                warnDisc ??= MakeWarning(PrimitiveType.Cylinder);
                float d = sk.Radius * 2f * grow;
                warnDisc.position = new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z) + 0.06f, Pos.Z);
                warnDisc.localScale = new Vector3(d, 0.01f, d);
            }
            else
            {
                warnLane ??= MakeWarning(PrimitiveType.Cube);
                var o = Brain.CastOrigin;
                var dir = Brain.CastDir;
                float len = sk.Range * grow;
                var mid = new Vector3(o.X + dir.X * len * 0.5f, 0, o.Z + dir.Z * len * 0.5f);
                mid.y = terrain.HeightAt(mid.x, mid.z) + 0.06f;
                warnLane.position = mid;
                warnLane.rotation = Quaternion.Euler(0, Mathf.Atan2(dir.X, dir.Z) * Mathf.Rad2Deg, 0);
                warnLane.localScale = new Vector3((Radius + sk.Radius) * 2f, 0.02f, len);
            }
        }

        Transform MakeWarning(PrimitiveType shape)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.name = "SkillWarning";
            var r = go.GetComponent<Renderer>();
            if (warnMat == null)
            {
                var baseMat = Resources.Load<Material>("Materials/Ghost");
                if (baseMat != null)
                {
                    warnMat = new Material(baseMat) { name = "SkillWarning" };
                    var col = new Color(1f, 0.22f, 0.12f, 0.38f);
                    if (warnMat.HasProperty("_BaseColor")) warnMat.SetColor("_BaseColor", col);
                    if (warnMat.HasProperty("_Color")) warnMat.SetColor("_Color", col);
                }
            }
            if (warnMat != null) r.sharedMaterial = warnMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void OnDestroy()
        {
            if (warnDisc != null) Destroy(warnDisc.gameObject);
            if (warnLane != null) Destroy(warnLane.gameObject);
            if (warnMat != null) Destroy(warnMat);
        }

        /// <summary>에디터 사진용: 특정 동작의 한 순간으로 멈춤.</summary>
        public void Freeze(string key, float t)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * t);
        }

        /// <summary>맞았을 때 (CombatSystem에서 체력은 이미 깎임): 흔들림 + 하얗게 번쩍 (치명타면 더 세게).</summary>
        public void OnHit(bool crit = false)
        {
            Shaker.Shake(model.gameObject, crit ? 7f : 4f, crit ? 0.28f : 0.2f);
            HitFlash.Flash(model.gameObject, crit ? 0.12f : 0.08f, crit ? 0.85f : 0.65f);
            Brain.OnHit(Time.time, PlayerPos != null ? PlayerPos() : Pos);
            ApplyAnim();
        }

        /// <summary>상태가 바뀜 (쓰러짐·다시 나타남 등).</summary>
        public void OnStateChanged()
        {
            bool revived = Brain.OnStateChanged();
            if (revived)
            {
                gameObject.SetActive(true);
                model.localPosition = new Vector3(model.localPosition.x, model.localPosition.y + sinkDepth, model.localPosition.z);
                sinkDepth = 0;
            }
            ApplyAnim();
            if (revived) gameObject.AddComponent<PopIn>();
        }

        void Update()
        {
            if (game == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);

            var player = PlayerPos != null ? PlayerPos() : new Vec2(-999, -999);
            int dmg = Brain.Update(dt, Time.time, player);
            if (dmg > 0) OnHitPlayer?.Invoke(this, dmg);
            ApplyAnim();
            if (Brain.TakeEvent(out var e)) OnSkillEvent(e);
            UpdateWarning();

            if (Brain.Current == CreatureBrain.Mode.Dead)
            {
                if (Brain.DeadFor > 2.5f)
                {
                    float d = dt * 0.6f;
                    sinkDepth += d;
                    model.localPosition -= new Vector3(0, d, 0);
                    if (Brain.DeadFor > 5f) gameObject.SetActive(false);
                }
                return;
            }
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, Brain.Yaw, 0));
        }
    }
}
