using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 45°俯视跟随相机：拖动/双指环绕、滚轮/捏合缩放、防穿地。基地车始终位于画面中心附近。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class CameraRig : MonoBehaviour
    {
        public Transform target;

        [Header("参数")]
        public float distance = 26f;
        public float minDistance = 11f;
        public float maxDistance = 52f;
        public float pitch = 46f;
        public float pitchMin = 28f;
        public float pitchMax = 72f;
        public float followSpeed = 9f;
        public float orbitDegreesPerPixel = 0.22f;
        public float pitchPerPixel = 0.12f;
        public float zoomFactorPerPixel = 0.0011f;

        public float Yaw { get; private set; }

        TerrainGenerator terrain;

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null) terrain = gm.Terrain;
            if (target == null)
            {
                var v = FindObjectOfType<VehicleController>();
                if (v != null) target = v.transform;
            }
            Yaw = transform.eulerAngles.y;
        }

        /// <summary>调试/演示用：直接旋转视角。</summary>
        public void AddYaw(float degrees)
        {
            Yaw += degrees;
        }

        /// <summary>切换跟随目标（上下车时使用），可同时调整距离。</summary>
        public void SetTarget(Transform newTarget, float newDistance = -1f)
        {
            target = newTarget;
            if (newDistance > 0f) distance = Mathf.Clamp(newDistance, minDistance, maxDistance);
        }

        void LateUpdate()
        {
            if (target == null) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.Controls != null)
            {
                var input = gm.Controls;
                Yaw += input.LookDelta.x * orbitDegreesPerPixel;
                // 反向俯仰：鼠标/手指上移=镜头抬起（俯视角减小），下移=更俯视
                pitch = Mathf.Clamp(pitch - input.LookDelta.y * pitchPerPixel, pitchMin, pitchMax);
                if (Mathf.Abs(input.ZoomDelta) > 0.01f)
                    distance = Mathf.Clamp(distance * (1f - input.ZoomDelta * zoomFactorPerPixel), minDistance, maxDistance);
            }

            Vector3 lookPoint = target.position + Vector3.up * 1.6f;
            Vector3 dirToCam = Quaternion.Euler(pitch, Yaw, 0f) * Vector3.back;
            Vector3 desired = lookPoint + dirToCam * distance;

            if (terrain != null && terrain.IsReady)
            {
                float ground = terrain.SampleHeight(desired) + 2.4f;
                if (desired.y < ground) desired.y = ground;
            }

            float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        }
    }
}
