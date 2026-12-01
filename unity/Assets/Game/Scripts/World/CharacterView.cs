using UnityEngine;

namespace Primal.World
{
    /// <summary>
    /// 사람 캐릭터(KayKit 모델, 동작 76개) 화면. 반복 동작(서기·달리기)과 한 번 동작(베기·줍기)을 섞어 튼다.
    /// glTF를 Legacy 애니메이션으로 가져와 Animation 컴포넌트로 바로 재생한다(컨트롤러 파일 불필요).
    /// </summary>
    public sealed class CharacterView : MonoBehaviour
    {
        public const float Height = 1.9f;
        Animation anim;
        string loop;
        float oneShotUntil;

        public Animation Animation => anim;

        public static CharacterView Create(Transform parent, Vector3 pos, float yaw, string model = "chars/Barbarian")
        {
            var holder = Models.Place(model, parent, pos, yaw, height: Height, pose: "Idle");
            if (holder == null) holder = new GameObject("Character (모델 없음)");
            var view = holder.AddComponent<CharacterView>();
            view.Init();
            return view;
        }

        void Init()
        {
            anim = GetComponentInChildren<Animation>();
            // 기본 차림: 손도끼 하나. 방패·술잔·양손 도끼·왼손 도끼는 숨김 (장비 단계에서 켬)
            foreach (var part in new[] { "Barbarian_Round_Shield", "Mug", "2H_Axe", "1H_Axe_Offhand" }) Show(part, false);
            if (anim == null) return;
            foreach (AnimationState st in anim)
            {
                string n = st.name.ToLowerInvariant();
                bool looping = n.Contains("idle") || n.Contains("running") || n.Contains("walking") || n.Contains("blocking");
                st.wrapMode = looping ? WrapMode.Loop : WrapMode.Once;
            }
            Loop("Idle");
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
