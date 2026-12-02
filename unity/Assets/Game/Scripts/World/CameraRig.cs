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
        Camera cam;
        Vector3 focus;

        public Camera Camera => cam != null ? cam : cam = GetComponent<Camera>();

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
            c.fieldOfView = aspect < 1f ? FieldOfView * 1.35f : FieldOfView;
            var rot = Quaternion.Euler(Pitch, Yaw, 0);
            transform.SetPositionAndRotation(focus + Vector3.up * 1.0f + rot * (Vector3.back * Distance), rot);
        }
    }
}
