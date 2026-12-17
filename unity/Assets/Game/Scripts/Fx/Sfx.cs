using System.Collections.Generic;
using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 효과음 (M8 일부, 12-17). 소리 파일은 Resources/Audio/&lt;이름&gt;_&lt;번호&gt;.ogg — 같은 이름이 여러 개면 무작위로 골라
    /// 높낮이를 살짝 흔들어 같은 소리가 반복돼도 덜 지루하게. 쿼터뷰라 위치 없는 2D 소리. Kenney CC0(docs/LICENSES.md).
    /// 이름: chop·mine·pick(채집) hit·crit·kill(때림) hurt·dodge·roll(나) bow·magic(쏘기) loot craft upgrade build error click open close step.
    /// </summary>
    public static class Sfx
    {
        /// <summary>전체 크기 (0 = 끔).</summary>
        public static float Volume = 0.8f;
        /// <summary>시연·검사용: 지금까지 낸 소리 수(이름별).</summary>
        public static readonly Dictionary<string, int> Played = new Dictionary<string, int>();

        static readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        static readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();
        static AudioSource[] pool;
        static int next;

        /// <summary>이름별 기본 크기 (발소리·클릭은 작게).</summary>
        static readonly Dictionary<string, float> baseVolume = new Dictionary<string, float>
        {
            { "step", 0.25f }, { "click", 0.45f }, { "open", 0.5f }, { "close", 0.5f }, { "loot", 0.6f },
            { "pick", 0.7f }, { "roll", 0.6f }, { "dodge", 0.7f }, { "error", 0.55f }, { "upgrade", 0.75f },
        };

        static void Init()
        {
            if (pool != null) return;
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                pool[i] = a;
            }
            foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
            {
                int cut = c.name.LastIndexOf('_');
                string key = cut > 0 ? c.name.Substring(0, cut) : c.name;
                if (!clips.TryGetValue(key, out var list)) clips[key] = list = new List<AudioClip>();
                list.Add(c);
            }
        }

        /// <summary>소리 하나. 같은 소리를 0.04초 안에 또 부르면 무시(한 프레임에 겹쳐 커지는 것 막기).</summary>
        public static void Play(string name, float volume = 1f, float pitchJitter = 0.08f)
        {
            if (Volume <= 0f || string.IsNullOrEmpty(name)) return;
            Init();
            if (!clips.TryGetValue(name, out var list) || list.Count == 0) return;
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(name, out var t) && now - t < 0.04f) return;
            lastAt[name] = now;
            Played[name] = (Played.TryGetValue(name, out var n) ? n : 0) + 1;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            float v = (baseVolume.TryGetValue(name, out var bv) ? bv : 1f) * volume * Volume;
            src.PlayOneShot(list[Random.Range(0, list.Count)], v);
        }
    }
}
