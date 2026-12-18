using System.Collections.Generic;
using Horango.Core;
using UnityEngine;

namespace Horango.World
{
    /// <summary>
    /// 사람 캐릭터(KayKit 모델, 동작 76개) 화면. 반복 동작(서기·달리기)과 한 번 동작(베기·줍기)을 섞어 튼다.
    /// glTF를 Legacy 애니메이션으로 가져와 Animation 컴포넌트로 바로 재생한다(컨트롤러 파일 불필요).
    /// </summary>
    public sealed class CharacterView : MonoBehaviour
    {
        /// <summary>주인공 모델 (모델 목록 id). 키 1.9m 등 크기는 model_catalog.json.</summary>
        public const string PlayerModel = "characters.barbarian";
        Animation anim;
        string loop;
        float oneShotUntil;

        public Animation Animation => anim;

        public static CharacterView Create(Transform parent, Vector3 pos, float yaw, string model = PlayerModel)
        {
            var holder = Models.Place(model, parent, pos, yaw, pose: "Idle");
            if (holder == null) holder = new GameObject("Character (모델 없음)");
            var view = holder.AddComponent<CharacterView>();
            view.Init();
            if (model == PlayerModel) view.ArmRelax = HeroArmRelax;
            return view;
        }

        // ───────────────────────── 팔 내리기 (서 있기·걷기·달리기)
        // 동작은 어깨가 넓은 KayKit 몸에 맞춰 팔을 옆으로 벌리고 있다. 몸이 가는 주인공은 그대로면 "팔 들고 서 있는" 모습이라,
        // 이동 동작일 때만 위팔을 아래로 ArmRelax 도까지 내린다(공격·구르기 같은 한 번 동작에선 0으로 풀림).

        /// <summary>주인공 몸에 쓰는 값(도).</summary>
        public const float HeroArmRelax = 30f;
        /// <summary>이동 동작에서 위팔을 아래로 내리는 최대 각도(도). 0 = 끔.</summary>
        public float ArmRelax;
        Transform armL, armR, foreL, foreR;
        float armWeight;

        void LateUpdate()
        {
            if (ArmRelax <= 0 || anim == null || armL == null) return;
            bool loco = Time.time >= oneShotUntil && rollStart < 0 && loop != null && (loop.Contains("Idle") || loop.Contains("Walking") || loop.Contains("Running"));
            armWeight = Mathf.MoveTowards(armWeight, loco ? 1f : 0f, Time.deltaTime * 7f);
            if (armWeight <= 0.001f) return;
            Lower(armL, foreL, -transform.right);
            Lower(armR, foreR, transform.right);
        }

        void Lower(Transform upper, Transform fore, Vector3 outward)
        {
            var dir = fore.position - upper.position;
            if (dir.sqrMagnitude < 1e-6f) return;
            // 목표: 거의 아래, 몸을 파고들지 않게 살짝 바깥
            var goal = (-transform.up + outward * 0.22f).normalized;
            var to = Vector3.RotateTowards(dir.normalized, goal, ArmRelax * Mathf.Deg2Rad * armWeight, 0f);
            upper.rotation = Quaternion.FromToRotation(dir, to) * upper.rotation;
        }

        void Init()
        {
            anim = GetComponentInChildren<Animation>();
            armL = Find(transform, "upperarm.l"); foreL = Find(transform, "lowerarm.l");
            armR = Find(transform, "upperarm.r"); foreR = Find(transform, "lowerarm.r");
            if (foreL == null || foreR == null) armL = null;
            // 원래 붙어 있는 방패·술잔·도끼는 숨기고, 장비는 ApplyEquipment 가 따로 붙인다
            foreach (var part in new[] { "Barbarian_Round_Shield", "Mug", "2H_Axe", "1H_Axe_Offhand" }) Show(part, false);
            BuildMount();
            if (anim == null) return;
            foreach (AnimationState st in anim)
            {
                string n = st.name.ToLowerInvariant();
                bool looping = n.Contains("idle") || n.Contains("running") || n.Contains("walking") || n.Contains("blocking");
                st.wrapMode = looping ? WrapMode.Loop : WrapMode.Once;
            }
            Loop("Idle");
        }

        // ───────────────────────── 장비 모습

        Transform mount;              // 오른손 무기 자리 (원래 손도끼와 같은 위치·방향)
        int axis;                     // 손잡이 방향 축 (0=x,1=y,2=z)
        float axisSign = 1f, handleLen = 1f;
        Vector3 gripCenter;
        GameObject weaponGo;
        string shownWeapon;           // 지금 손에 보이는 것
        string equippedWeapon;        // 무기 칸
        string heldOverride;          // 채집 동안 잠깐 든 생산도구 ("" = 빈손, null = 무기 그대로)
        float heldUntil;

        void BuildMount()
        {
            var axe = Find(transform, "1H_Axe");
            if (axe == null) return;
            var r = axe.GetComponentInChildren<Renderer>(true);
            Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r != null ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
            var rt = r != null ? r.transform : axe;
            mount = new GameObject("WeaponMount").transform;
            mount.SetParent(rt.parent, false);
            mount.localPosition = rt.localPosition;
            mount.localRotation = rt.localRotation;
            mount.localScale = rt.localScale;
            if (mesh != null)
            {
                var b = mesh.bounds;
                var size = b.size;
                axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                handleLen = size[axis];
                // 손잡이 방향 성분만 쓴다 — 도끼날이 옆으로 튀어나와 상자 가운데가 손잡이 선에서 0.23(약 20cm) 비켜 있어
                // 예전엔 모든 무기가 손 옆에 떠 있었다. 손(=도끼 원점)은 손잡이 선 위에 있다 (2026-12-14)
                gripCenter = Vector3.zero;
                gripCenter[axis] = b.center[axis];
                // 도끼날(무거운 쪽)이 어느 끝에 있는지: 꼭짓점 평균이 가운데에서 어느 쪽으로 쏠렸나
                if (mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    float avg = 0;
                    foreach (var v in verts) avg += v[axis];
                    avg /= Mathf.Max(1, verts.Length);
                    axisSign = avg >= b.center[axis] ? 1f : -1f;
                }
            }
            axe.gameObject.SetActive(false);
        }

        Vector3 Axis => (axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward) * axisSign;
        Vector3 Side => axis == 1 ? Vector3.right : Vector3.up;

        static readonly Color Wood = new Color(0.48f, 0.32f, 0.21f), Stone = new Color(0.55f, 0.55f, 0.53f), Flint = new Color(0.36f, 0.34f, 0.38f),
            Bone = new Color(0.92f, 0.87f, 0.76f), Fang = new Color(0.97f, 0.92f, 0.8f), Obsidian = new Color(0.2f, 0.16f, 0.26f), Teal = new Color(0.25f, 0.62f, 0.6f),
            BoneDark = new Color(0.74f, 0.68f, 0.56f), LavaRock = new Color(0.3f, 0.22f, 0.2f);   // 밝은 뼈색은 툰에서 하얗게 날아가 어둡게 (12-17)

        /// <summary>장착한 무기·머리·몸 장비를 캐릭터에 보이게 한다.</summary>
        public void ApplyEquipment(GameState state)
        {
            state.Equipped.TryGetValue(EquipSlot.Weapon, out equippedWeapon);
            ShowInHand(heldOverride ?? equippedWeapon);
            state.Equipped.TryGetValue(EquipSlot.Offhand, out var shield);
            ShowShield(shield);
            state.Equipped.TryGetValue(EquipSlot.Head, out var head);
            state.Equipped.TryGetValue(EquipSlot.Body, out var body);
            // 방어구 겉모습: 새 기본 몸(A3)의 Hat·Cape 는 빈 자리 표시(흰 공)라 늘 숨김.
            // 3D가 있는 투구·갑옷은 몸 뼈에 묶어 입히고, 없으면 맨몸(능력치만 적용)
            Show("Barbarian_Hat", false);
            Show("Barbarian_Cape", false);
            Wear(ref headGo, ref wornHead, head, "Helmet_");
            Wear(ref bodyGo, ref wornBody, body, "Armor_");
            Show("Hair", headGo == null);   // 투구를 쓰면 머리카락이 뚫고 나오지 않게 숨김
        }

        GameObject headGo, bodyGo;
        string wornHead, wornBody;

        /// <summary>
        /// 방어구 glb(몸과 같은 41뼈 armature + skin 메시)를 입힌다: 메시가 가리키는 뼈를 이름으로 내 몸 뼈에 다시 묶고,
        /// 딸려 온 armature 는 버린다 → 몸과 똑같이 움직인다.
        /// </summary>
        void Wear(ref GameObject go, ref string worn, string id, string prefix)
        {
            if (id == worn) return;
            worn = id;
            if (go != null) { if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }
            go = null;
            if (id == null || Models.Entry("equipment." + id) == null) return;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
            var made = Models.Spawn("equipment." + id, transform);
            if (made == null) return;
            var holder = new GameObject(prefix + id);
            holder.transform.SetParent(transform, false);
            foreach (var smr in made.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = smr.bones;
                var dst = new Transform[src.Length];
                bool ok = true;
                for (int i = 0; i < src.Length; i++)
                    if (src[i] == null || !bones.TryGetValue(src[i].name, out dst[i])) { ok = false; break; }
                if (!ok) { Debug.LogWarning($"[armor] {id}/{smr.name}: 몸에 없는 뼈가 있어 입히지 못함"); continue; }
                smr.bones = dst;
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
                smr.updateWhenOffscreen = true;   // 묶인 뼈가 바뀌어 처음 상자가 틀릴 수 있음 — 화면 밖 판정 때문에 사라지지 않게
                smr.transform.SetParent(holder.transform, false);
            }
            if (Application.isPlaying) Destroy(made); else DestroyImmediate(made);
            if (holder.transform.childCount == 0) { if (Application.isPlaying) Destroy(holder); else DestroyImmediate(holder); return; }
            Toon.Apply(holder, true);
            go = holder;
        }

        /// <summary>손에 무기 하나를 보이게 한다 (용병 — 가방·장비 칸과 상관없이 모습만).</summary>
        /// <summary>손에 든 무기 크기 배수 (몸이 큰 보스가 든 무기가 지나치게 커지지 않게).</summary>
        public float WeaponScale = 1f;

        public void ShowWeapon(string itemId)
        {
            equippedWeapon = itemId;
            ShowInHand(itemId);
        }

        /// <summary>채집할 때 생산도구(null = 빈손)를 잠깐 손에 든다. seconds 뒤 무기로 돌아간다 (자동 바꿔 들기).</summary>
        public void HoldFor(string itemId, float seconds)
        {
            heldOverride = itemId ?? "";
            heldUntil = Time.time + seconds;
            ShowInHand(heldOverride);
        }

        void ShowInHand(string id)
        {
            if (id == "") id = null;
            if (id == shownWeapon) return;
            shownWeapon = id;
            if (weaponGo != null) { if (Application.isPlaying) Destroy(weaponGo); else DestroyImmediate(weaponGo); }
            weaponGo = id != null ? BuildWeapon(id) : null;
            Toon.Apply(weaponGo, true);
        }

        static Color ArmorColor(string id) => id == null ? Color.white
            : id.StartsWith("bone") ? new Color(1.15f, 1.12f, 1.05f)
            : id.StartsWith("lava") ? new Color(1.25f, 0.6f, 0.45f)
            : Color.white;

        GameObject shieldGo;
        string shownShield;

        /// <summary>왼손 방패 (임시 모양: 둥근 판 + 가운데 돌기). 원화 3D 장비가 오면 모델로 바꾼다.</summary>
        void ShowShield(string id)
        {
            if (id == shownShield) return;
            shownShield = id;
            if (shieldGo != null) { if (Application.isPlaying) Destroy(shieldGo); else DestroyImmediate(shieldGo); }
            shieldGo = null;
            var hand = Find(transform, "handslot.l");
            if (id == null || hand == null) return;
            // 원화 3D 방패 (A2): KayKit Barbarian_Round_Shield 와 같은 틀(원판 가운데, 앞면 −Y)로 만들어짐 → 그 자리에 그대로
            // 몸에 KayKit 방패 오브젝트가 없으면(원화 생존자 몸) KayKit Barbarian.glb 의 handslot.l 기준 값을 그대로 씀
            var kit = Find(transform, "Barbarian_Round_Shield");
            var kr = kit != null ? kit.GetComponentInChildren<Renderer>(true) : null;
            var made = Models.Spawn("equipment." + id, kr != null ? kr.transform.parent : hand);
            if (made != null)
            {
                made.name = "Shield_" + id;
                made.transform.localPosition = kr != null ? kr.transform.localPosition : new Vector3(0, 0.017f, 0.156f);
                made.transform.localRotation = kr != null ? kr.transform.localRotation : Quaternion.identity;
                made.transform.localScale = kr != null ? kr.transform.localScale : Vector3.one;
                shieldGo = made;
                Toon.Apply(shieldGo, true);
                return;
            }
            shieldGo = new GameObject("Shield_" + id);
            shieldGo.transform.SetParent(hand, false);
            bool lava = id.StartsWith("lava"), bone = id.StartsWith("bone");
            float L = handleLen;
            // 손잡이 축(Axis)과 옆(Side)에 수직인 쪽 = 손등 바깥 → 판의 앞면
            Vector3 up = Axis, side = Side, outward = Vector3.Cross(side, up).normalized;
            var board = Part(shieldGo, PrimitiveType.Cylinder, outward * 0.06f * L, outward, new Vector3(0.62f, 0.025f, 0.62f) * L,
                lava ? LavaRock : bone ? BoneDark : Wood);
            Part(shieldGo, PrimitiveType.Sphere, outward * 0.1f * L, outward, new Vector3(0.16f, 0.06f, 0.16f) * L, lava ? Obsidian : bone ? Obsidian : Stone);
            if (lava)
            {
                var core = Part(shieldGo, PrimitiveType.Sphere, outward * 0.12f * L, outward, Vector3.one * 0.1f * L, Color.white);
                var flame = Resources.Load<Material>("Materials/Flame");
                if (flame != null) core.GetComponent<Renderer>().sharedMaterial = flame;
            }
            Toon.Apply(shieldGo, true);
        }

        void TintPart(string part, Color c)
        {
            var t = Find(transform, part);
            if (t == null) return;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("baseColorFactor", c);
                r.SetPropertyBlock(mpb);
            }
        }

        GameObject BuildWeapon(string id)
        {
            if (mount == null) return null;
            // 원화 3D 장비 (A2): 손잡이 원점·자루 +Y·날 +X 로 만들어져 KayKit 도끼(날 −X)와 같은 틀 → Y축 180° 돌려 그대로
            var made = Models.Spawn("equipment." + id, mount);
            if (made != null)
            {
                made.name = "Weapon_" + id;
                made.transform.localPosition = Vector3.zero;
                made.transform.localRotation = Quaternion.Euler(0, 180, 0);
                made.transform.localScale = Vector3.one * WeaponScale;
                return made;
            }
            var root = new GameObject("Weapon_" + id);
            root.transform.SetParent(mount, false);
            float L = handleLen;
            Vector3 up = Axis, side = Side, c = gripCenter;
            var flame = Resources.Load<Material>("Materials/Flame");
            // 계열(id 끝말) × 재질(id 앞말)로 모양을 만든다 — 원화 3D 장비가 들어오기 전 임시 모양
            var fam = ItemDef.FamilyOf(id);
            bool lava = id.StartsWith("lava"), dark = id.StartsWith("obsidian") || id.StartsWith("bone_obsidian") || id.StartsWith("bone_");
            Color handle = lava ? Obsidian : dark ? BoneDark : Wood;
            Color head = lava ? LavaRock : dark ? Obsidian : Stone;
            Color edge = lava ? LavaRock : dark ? Obsidian : Flint;
            void Core(Vector3 at, float size)
            {
                if (!lava) return;
                var core = Part(root, PrimitiveType.Sphere, at, up, Vector3.one * size * L, Color.white);
                if (flame != null) core.GetComponent<Renderer>().sharedMaterial = flame;
            }
            switch (fam)
            {
                case WeaponFamily.Axe:
                    Part(root, PrimitiveType.Cylinder, c, up, new Vector3(0.07f, 0.5f, 0.07f) * L, handle);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.36f + side * L * 0.12f, up, new Vector3(0.3f, 0.2f, 0.07f) * L, head, side);
                    Core(c + up * L * 0.36f + side * L * 0.12f, 0.1f);
                    break;
                case WeaponFamily.Pick:
                    Part(root, PrimitiveType.Cylinder, c, up, new Vector3(0.07f, 0.5f, 0.07f) * L, handle);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.4f, up, new Vector3(0.62f, 0.1f, 0.08f) * L, head, side);
                    Core(c + up * L * 0.4f, 0.09f);
                    break;
                case WeaponFamily.Spear:
                {
                    // 손(c - 0.28L)이 자루 뒤쪽 1/3쯤을 쥐게: 자루 길이 1.4L(약 1.5m), 손 뒤 0.5L · 앞 0.9L (2026-12-14)
                    Part(root, PrimitiveType.Cylinder, c - up * L * 0.08f, up, new Vector3(0.06f, 0.7f, 0.06f) * L, handle);
                    var t = Part(root, PrimitiveType.Cube, c + up * L * 0.69f, up, new Vector3(0.13f, 0.13f, 0.04f) * L * 1.4f, edge, side);
                    t.transform.localRotation *= Quaternion.AngleAxis(45f, Vector3.forward);
                    if (dark) Part(root, PrimitiveType.Cube, c + up * L * 0.52f, up, new Vector3(0.12f, 0.05f, 0.12f) * L, Teal);
                    Core(c + up * L * 0.55f, 0.09f);
                    break;
                }
                case WeaponFamily.Sword:
                    Part(root, PrimitiveType.Cylinder, c - up * L * 0.12f, up, new Vector3(0.06f, 0.14f, 0.06f) * L, handle);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.03f, up, new Vector3(0.26f, 0.05f, 0.08f) * L, lava ? Obsidian : dark ? Teal : Wood, side);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.42f, up, new Vector3(0.11f, 0.75f, 0.035f) * L, edge, side);
                    Core(c + up * L * 0.03f, 0.08f);
                    break;
                case WeaponFamily.Hammer:
                    Part(root, PrimitiveType.Cylinder, c, up, new Vector3(0.08f, 0.55f, 0.08f) * L, handle);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.45f, up, new Vector3(0.48f, 0.26f, 0.26f) * L, head, side);
                    Core(c + up * L * 0.45f + side * L * 0.25f, 0.16f);
                    break;
                case WeaponFamily.Bow:
                {
                    // 손잡이(가운데)에서 위아래로 뻗은 활대 두 개가 앞쪽으로 휘고, 끝을 시위가 잇는다 (길이 약 1.3L)
                    var limb = lava ? Obsidian : dark ? BoneDark : Wood;
                    var fwd = Vector3.Cross(side, up).normalized;   // 활대가 휘는 쪽
                    Part(root, PrimitiveType.Cube, c, up, new Vector3(0.07f, 0.2f, 0.07f) * L, dark ? Obsidian : new Color(0.36f, 0.24f, 0.15f));
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        var dir = (up * sgn * 0.92f + fwd * 0.39f).normalized;
                        Part(root, PrimitiveType.Cube, c + dir * L * 0.36f, dir, new Vector3(0.05f, 0.58f, 0.05f) * L, limb);
                    }
                    var tipFwd = fwd * L * 0.27f;
                    Part(root, PrimitiveType.Cylinder, c + tipFwd, up, new Vector3(0.012f, 0.62f, 0.012f) * L, new Color(0.9f, 0.88f, 0.8f));
                    Core(c, 0.09f);
                    break;
                }
                case WeaponFamily.Staff:
                {
                    // 긴 나무 지팡이 끝에 빛나는 호박 (불덩이가 여기서 나감)
                    Part(root, PrimitiveType.Cylinder, c + up * L * 0.15f, up, new Vector3(0.06f, 0.75f, 0.06f) * L, Wood);
                    Part(root, PrimitiveType.Cube, c + up * L * 0.86f, up, new Vector3(0.18f, 0.06f, 0.18f) * L, new Color(0.36f, 0.24f, 0.15f));
                    var gem = Part(root, PrimitiveType.Sphere, c + up * L * 0.98f, up, Vector3.one * 0.2f * L, new Color(1f, 0.62f, 0.12f));
                    if (flame != null) gem.GetComponent<Renderer>().sharedMaterial = flame;
                    break;
                }
                default:
                    Part(root, PrimitiveType.Cylinder, c, up, new Vector3(0.07f, 0.5f, 0.07f) * L, handle);
                    break;
            }
            return root;
        }

        static Material litBase;

        static GameObject Part(GameObject root, PrimitiveType type, Vector3 localPos, Vector3 up, Vector3 scale, Color color, Vector3? side = null)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = localPos;
            // 로컬 X → side, 로컬 Y → up (손잡이 방향) 이 되게 돌린다
            var s = side ?? (Mathf.Abs(Vector3.Dot(up, Vector3.right)) > 0.9f ? Vector3.up : Vector3.right);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(s, up), up);
            go.transform.localScale = scale;
            litBase ??= Resources.Load<Material>("Materials/Ground");
            var m = new Material(litBase);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            return go;
        }

        public void Show(string part, bool on)
        {
            var t = Find(transform, part);
            if (t != null) t.gameObject.SetActive(on);
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>반복 동작 (한 번 동작이 끝나면 이걸로 돌아감).</summary>
        public void Loop(string name, float speed = 1f)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, name);
            if (clip == null) return;
            anim[clip.name].speed = speed;
            if (loop == clip.name && Time.time < oneShotUntil) return;
            if (loop != clip.name || !anim.IsPlaying(clip.name))
            {
                loop = clip.name;
                if (Time.time >= oneShotUntil) anim.CrossFade(clip.name, 0.15f);
            }
        }

        // ───────────────────────── 구르기 (코드로 몸을 한 바퀴)

        Transform body;
        Vector3 bodyPos, bodyScale;
        Quaternion bodyRot;
        float bodyHeight;
        float rollStart = -1, rollDur;

        /// <summary>구르기 진행 0~1 (안 구르면 -1) — 자동 시연 사진용.</summary>
        public float RollProgress => rollStart < 0 ? -1 : Mathf.Clamp01((Time.time - rollStart) / rollDur);

        /// <summary>
        /// 구르기: 웅크린 자세(Jump_Idle)로 몸을 조금 작게 말고, 몸 한가운데를 축 삼아 앞으로 한 바퀴.
        /// 축을 (말린) 몸 높이의 절반에 두어 거꾸로 선 순간에도 머리가 땅에 박히지 않는다.
        /// KayKit 모델엔 Dodge(대쉬) 동작만 있고 구르기 동작이 없어서 코드로 돌린다.
        /// </summary>
        public void PlayRoll(float duration)
        {
            if (body == null && transform.childCount > 0)
            {
                body = transform.GetChild(0);
                bodyPos = body.localPosition;
                bodyRot = body.localRotation;
                bodyScale = body.localScale;
                // 몸 높이(홀더 기준): 피부 메시만 잼 — 손에 든 무기는 빼고
                float top = 0;
                foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
                bodyHeight = top > 0.1f ? top / Mathf.Max(1e-4f, transform.lossyScale.y) : 1.9f;
            }
            rollStart = Time.time;
            rollDur = Mathf.Max(0.1f, duration);
            if (anim != null)
            {
                var clip = Models.FindClip(anim, "Jump_Idle");
                if (clip != null) { anim[clip.name].speed = 1f; anim.CrossFade(clip.name, 0.05f); }
            }
            oneShotUntil = Time.time + rollDur;
        }

        void TickRoll()
        {
            if (rollStart < 0 || body == null) return;
            float t = (Time.time - rollStart) / rollDur;
            if (t >= 1f)
            {
                rollStart = -1;
                body.localPosition = bodyPos;
                body.localRotation = bodyRot;
                body.localScale = bodyScale;
                return;
            }
            float e = t * t * (3 - 2 * t);                               // 처음·끝은 천천히
            float tuck = 1f - 0.25f * Mathf.Sin(Mathf.PI * t);           // 구르는 동안 몸을 말아 조금 작게
            var spin = Quaternion.AngleAxis(360f * e, Vector3.right);   // 앞으로 한 바퀴 (머리가 앞으로)
            var pivot = new Vector3(0, bodyHeight * 0.5f * tuck, 0);     // 말린 몸의 한가운데
            body.localScale = bodyScale * tuck;
            body.localPosition = pivot + spin * (bodyPos * tuck - pivot);
            body.localRotation = spin * bodyRot;
        }

        /// <summary>한 번 동작. 끝까지 걸리는 시간(초)을 돌려준다.</summary>
        public float OneShot(string name, float speed = 1f)
        {
            if (anim == null) return 0;
            var clip = Models.FindClip(anim, name);
            if (clip == null) return 0;
            var st = anim[clip.name];
            st.speed = speed;
            st.time = 0;
            anim.CrossFade(clip.name, 0.06f);
            float dur = clip.length / Mathf.Max(0.01f, speed);
            oneShotUntil = Time.time + dur * 0.92f;
            return dur;
        }

        public bool Busy => Time.time < oneShotUntil;

        void Update()
        {
            if (heldOverride != null && Time.time >= heldUntil) { heldOverride = null; ShowInHand(equippedWeapon); }
            TickRoll();
            if (anim == null || loop == null) return;
            if (Time.time >= oneShotUntil && !anim.IsPlaying(loop)) anim.CrossFade(loop, 0.12f);
        }

        /// <summary>에디터 사진용: 특정 동작의 특정 순간 자세로 멈춤.</summary>
        public void Freeze(string name, float normalizedTime)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, name);
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * normalizedTime);
        }
    }
}
