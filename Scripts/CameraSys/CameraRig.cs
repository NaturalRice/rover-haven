using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 45°俯视跟随相机：拖动/双指环绕、滚轮/捏合缩放、防穿地。基地车始终位于画面中心附近。
    /// 参数见 Resources/Configs/SystemConfig（GameConfig.Settings 相机/输入部分）。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class CameraRig : MonoBehaviour
    {
        public Transform target;

        public float Yaw { get; private set; }

        TerrainGenerator terrain;
        float distance;
        float pitch;

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null) terrain = gm.Terrain;
            if (target == null)
            {
                var v = FindObjectOfType<VehicleController>();
                if (v != null) target = v.transform;
            }
            var cfg = GameConfig.Settings;
            distance = cfg.cameraDefaultDistance;
            pitch = cfg.cameraDefaultPitch;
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
            if (newDistance > 0f) distance = Mathf.Clamp(newDistance, GameConfig.Settings.cameraMinDistance, GameConfig.Settings.cameraMaxDistance);
        }

        void LateUpdate()
        {
            if (target == null) return;

            var cfg = GameConfig.Settings;

            var gm = GameManager.Instance;
            if (gm != null && gm.Controls != null)
            {
                var input = gm.Controls;
                Yaw += input.LookDelta.x * cfg.orbitDegreesPerPixel;
                // 反向俯仰：鼠标/手指上移=镜头抬起（俯视角减小），下移=更俯视
                pitch = Mathf.Clamp(pitch - input.LookDelta.y * cfg.pitchPerPixel, cfg.cameraPitchMin, cfg.cameraPitchMax);
                if (Mathf.Abs(input.ZoomDelta) > 0.01f)
                    distance = Mathf.Clamp(distance * (1f - input.ZoomDelta * cfg.zoomFactorPerPixel), cfg.cameraMinDistance, cfg.cameraMaxDistance);
            }

            // 低仰角（抬头）时抬高视线焦点：
            // 车贴地时相机无法钻到地下，只压低只会"拍平"，必须把注视点抬向天空才能看到天。
            float lift = Mathf.Max(0f, -pitch) * 0.7f;
            Vector3 lookPoint = target.position + Vector3.up * (cfg.cameraLookHeight + lift);
            Vector3 dirToCam = Quaternion.Euler(pitch, Yaw, 0f) * Vector3.back;
            Vector3 desired = lookPoint + dirToCam * distance;

            if (terrain != null && terrain.IsReady)
            {
                float ground = terrain.SampleHeight(desired) + cfg.cameraGroundClearance;
                if (desired.y < ground) desired.y = ground;
            }

            float t = 1f - Mathf.Exp(-cfg.cameraFollowSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        }
    }
}
