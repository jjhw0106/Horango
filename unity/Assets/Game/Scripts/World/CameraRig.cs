using UnityEngine;

namespace Horango.World
{
    /// <summary>쿼터뷰 카메라. 북쪽(+Z)을 보고 비스듬히 내려다보며 대상을 부드럽게 따라간다.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public float Pitch = 50f;
        public float Yaw = 0f;
        public float Distance = 21f;
        public float FieldOfView = 30f;
        public float Follow = 6f;
        /// <summary>"그림 세상"에서 시야각을 이만큼 좁힌다(거리는 그만큼 늘려 같은 넓이를 담음).</summary>
        public const float PaintedFovScale = 0.45f;
        Camera cam;
        Vector3 focus;

        public Camera Camera => cam != null ? cam : cam = GetComponent<Camera>();

        /// <summary>카메라 각도·거리 한 벌 (화면 실험용 — F4로 돌려 봄).</summary>
        public readonly struct View
        {
            public readonly string Name;
            public readonly float Pitch, Distance;
            public View(string name, float pitch, float distance) { Name = name; Pitch = pitch; Distance = distance; }
        }

        /// <summary>A = 예전 기본(50°·21m), B = 40°·17m(기본, 12-15 사용자 결정), C = 35°·15m. 낮을수록 얼굴·옷이 잘 보이고 앞쪽 땅은 덜 보인다.</summary>
        public static readonly View[] Views =
        {
            new View("A", 50f, 21f),
            new View("B", 40f, 17f),
            new View("C", 35f, 15f),
        };

        const string ViewPref = "camera_view";
        /// <summary>F4로 고른 적이 없을 때의 각도 = B(40°·17m).</summary>
        public const int DefaultView = 1;
        int viewIndex;

        /// <summary>처음 각도: -camview A|B|C 인자 → 저장된 선택(F4) → B(기본).</summary>
        void UseInitialView()
        {
            int index = Mathf.Clamp(PlayerPrefs.GetInt(ViewPref, DefaultView), 0, Views.Length - 1);
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-camview")
                    for (int k = 0; k < Views.Length; k++)
                        if (string.Equals(args[i + 1], Views[k].Name, System.StringComparison.OrdinalIgnoreCase)) index = k;
            UseView(index, false);
        }

        public void UseView(int index, bool remember)
        {
            viewIndex = (index % Views.Length + Views.Length) % Views.Length;
            Pitch = Views[viewIndex].Pitch;
            Distance = Views[viewIndex].Distance;
            if (remember) PlayerPrefs.SetInt(ViewPref, viewIndex);
        }

        /// <summary>F4: 다음 각도로 (다음 실행에도 기억).</summary>
        public View NextView()
        {
            UseView(viewIndex + 1, true);
            return Views[viewIndex];
        }

        public static CameraRig Create(Transform target)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 260f;
            Look.SetupCamera(cam);
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<CameraRig>();
            rig.cam = cam;
            rig.Target = target;
            rig.UseInitialView();
            rig.Snap();
            return rig;
        }

        public void Snap()
        {
            if (Target != null) focus = Target.position;
            Apply();
        }

        public void LookAt(Vector3 point)
        {
            Target = null;
            focus = point;
            Apply();
        }

        void LateUpdate()
        {
            if (Target != null) focus = Vector3.Lerp(focus, Target.position, 1f - Mathf.Exp(-Follow * Time.deltaTime));
            Apply();
        }

        void Apply()
        {
            var c = Camera;
            float aspect = c.pixelHeight > 0 ? (float)c.pixelWidth / c.pixelHeight : 16f / 9f;
            float fov = aspect < 1f ? FieldOfView * 1.35f : FieldOfView;
            float distance = Distance;
            if (Look.FlatCamera)
            {
                // "그림 세상": 화면에 담기는 넓이는 그대로 두고 멀리서 좁은 각도로 본다 → 원근이 약해져 옛 2D 쿼터뷰처럼 보인다
                float flat = fov * PaintedFovScale;
                distance *= Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(flat * 0.5f * Mathf.Deg2Rad);
                fov = flat;
            }
            c.fieldOfView = fov;
            var rot = Quaternion.Euler(Pitch, Yaw, 0);
            transform.SetPositionAndRotation(focus + Vector3.up * 1.0f + rot * (Vector3.back * distance), rot);
            Look.Follow(focus, distance);
        }
    }
}
