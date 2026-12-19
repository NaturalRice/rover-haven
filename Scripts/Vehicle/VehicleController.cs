using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 基地车驾驶（灰盒阶段）：
    /// - 运动学驾驶（车体相对）：W沿车头前进、S倒车、A/D旋转车头，与相机视角无关
    /// - 贴地：采样地形高度与法线，平滑对齐
    /// - 简易圆形障碍推挤（树木/岩石/废墟建筑）；深水阻挡
    /// - 燃料消耗；车头灯手动开关（升级提升照射距离与光照强度，灯体自发光）；左下小画面相机管理
    /// 驾驶参数见 Resources/Configs/VehicleConfig（GameConfig.Vehicle）。
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class VehicleController : MonoBehaviour
    {
        [Header("引用")]
        public Transform frontWheelPivotL;
        public Transform frontWheelPivotR;
        public Transform rearWheelPivotL;    // 后轮（行驶滚动动画）
        public Transform rearWheelPivotR;
        public Light headlightL;
        public Light headlightR;
        public Camera miniViewCamera;

        [Header("测试/演示")]
        public Vector2 DebugDriveInput;   // 非零时覆盖玩家输入

        public float Speed => speed;
        public bool OutOfFuel => stats != null && stats.fuel <= 0.01f;
        public bool HeadlightsOn => headlightsOn;
        public RenderTexture MiniViewTexture => miniRT;
        /// <summary>基地是否已部署（展开状态：锁定驾驶，炮台功率提升）。</summary>
        public bool IsDeployed { get; private set; }

        /// <summary>手动切换车灯（开/关）。</summary>
        public void ToggleHeadlights() => SetHeadlights(!headlightsOn);

        /// <summary>设置车灯开关（灯光启用 + 灯体自发光同步）。</summary>
        public void SetHeadlights(bool on)
        {
            headlightsOn = on;
            ApplyHeadlights();
        }

        /// <summary>部署 / 收起基地。部署需先停稳。</summary>
        public void ToggleDeploy()
        {
            if (!IsDeployed)
            {
                if (Mathf.Abs(speed) > GameConfig.Vehicle.deployMaxSpeed) return;   // 需停稳
                IsDeployed = true;
            }
            else
            {
                IsDeployed = false;
            }
        }

        /// <summary>读档用：直接设置车辆位置与车头朝向。</summary>
        public void ApplySavedState(Vector3 pos, float heading)
        {
            transform.position = pos;
            headingYaw = heading;
            speed = 0f;
            spawned = true;
        }

        const float RideHeight = 0.02f;

        VehicleStats stats;
        TerrainGenerator terrain;
        float speed;
        float headingYaw;
        float steerVisual;
        bool spawned;
        RenderTexture miniRT;
        Quaternion frontWheelBaseL = Quaternion.identity, frontWheelBaseR = Quaternion.identity;
        Quaternion rearWheelBaseL = Quaternion.identity, rearWheelBaseR = Quaternion.identity;
        float wheelRollAngle;   // 车轮滚动角（度）：前进为正、倒车为负

        bool headlightsOn;            // 车灯开关状态（默认关闭，由玩家手动切换）
        Material[] headlightMats;     // 灯体材质实例（运行时克隆，避免改动共享材质资产）

        void Awake()
        {
            stats = GetComponent<VehicleStats>();
            headingYaw = transform.eulerAngles.y;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();

            // 记录车轮初始旋转：模型节点坐标系可能与车辆坐标不一致，转向/滚动需叠加在初始旋转之上
            if (frontWheelPivotL != null) frontWheelBaseL = frontWheelPivotL.localRotation;
            if (frontWheelPivotR != null) frontWheelBaseR = frontWheelPivotR.localRotation;
            if (rearWheelPivotL != null) rearWheelBaseL = rearWheelPivotL.localRotation;
            if (rearWheelPivotR != null) rearWheelBaseR = rearWheelPivotR.localRotation;

            SetupHeadlightGlow();
            ApplyHeadlights();
        }

        /// <summary>收集左右大灯节点的渲染器并克隆材质实例，供自发光开关使用。</summary>
        void SetupHeadlightGlow()
        {
            var mats = new System.Collections.Generic.List<Material>();
            CollectHeadlightMaterial(headlightL, mats);
            CollectHeadlightMaterial(headlightR, mats);
            headlightMats = mats.ToArray();
        }

        static void CollectHeadlightMaterial(Light light, System.Collections.Generic.List<Material> mats)
        {
            if (light == null) return;
            var node = light.transform.parent != null ? light.transform.parent : light.transform;
            foreach (var r in node.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                // renderer.material 会创建实例：每个车辆独立一份，不影响共享材质资产
                foreach (var m in r.materials)
                    if (m != null && !mats.Contains(m)) mats.Add(m);
            }
        }

        /// <summary>把车灯配置（基础值 + 升级加成）与开关状态应用到聚光灯和灯体自发光。</summary>
        void ApplyHeadlights()
        {
            var cfg = GameConfig.Vehicle;
            float range = cfg.headlightRange + (stats != null ? stats.bonusHeadlightRange : 0f);
            float intensity = cfg.headlightIntensity + (stats != null ? stats.bonusHeadlightIntensity : 0f);

            ApplyLight(headlightL, headlightsOn, range, intensity, cfg);
            ApplyLight(headlightR, headlightsOn, range, intensity, cfg);

            // 灯体自发光：开灯时发光（强度随灯光强度加成等比放大），关灯时不发光
            if (headlightMats != null)
            {
                float ratio = intensity / Mathf.Max(0.01f, cfg.headlightIntensity);
                Color emission = cfg.headlightEmissionColor * (cfg.headlightEmissionIntensity * ratio);
                for (int i = 0; i < headlightMats.Length; i++)
                {
                    var m = headlightMats[i];
                    if (m == null) continue;
                    if (headlightsOn)
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", emission);
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    else
                    {
                        m.DisableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", Color.black);
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    }
                }
            }
        }

        static void ApplyLight(Light l, bool on, float range, float intensity, VehicleConfig cfg)
        {
            if (l == null) return;
            l.enabled = on;
            l.range = range;
            l.intensity = intensity;
            l.spotAngle = cfg.headlightSpotAngle;
            l.color = cfg.headlightColor;
        }

        void Update()
        {
            ApplyHeadlights();   // 升级后射程/强度即时生效

            if (terrain == null || !terrain.IsReady) return;

            if (!spawned)
            {
                transform.position = terrain.FindSpawnPoint();
                spawned = true;
            }

            var cfg = GameConfig.Vehicle;
            Vector2 input = ReadInput();
            float dt = Time.deltaTime;
            float throttle = input.y;   // W前进 / S倒车
            float steer = input.x;      // A左转 / D右转
            bool destroyed = stats != null && stats.hp <= 0f;   // 发动机损毁：无法驾驶
            bool onFoot = PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot;
            bool inputLocked = destroyed || IsDeployed || onFoot;   // 损毁/已部署/已下车时锁定驾驶

            // 升级加成
            float effMaxSpeed = cfg.maxSpeed + (stats != null ? stats.bonusSpeed : 0f);
            float effTurn = cfg.turnDegreesPerSec + (stats != null ? stats.bonusTurn : 0f);

            // 转向：A/D 旋转车头（与相机视角无关）；倒车时左右反转（真实汽车倒车摆头规律）
            if (!OutOfFuel && !inputLocked && Mathf.Abs(steer) > 0.02f)
            {
                bool reversing = speed < -0.05f || (Mathf.Abs(speed) <= 0.05f && throttle < -0.02f);
                float steerSign = reversing ? -1f : 1f;
                float speedFactor = cfg.lowSpeedSteerFactor
                    + (1f - cfg.lowSpeedSteerFactor) * Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(0.01f, cfg.steerFullSpeedAt));
                headingYaw += steer * steerSign * effTurn * speedFactor * dt;
            }
            // 转向输入只在车上（未锁定）时生效：下车/部署/损毁时前轮回正，A/D 不再带动前轮转向
            float steerInput = inputLocked ? 0f : steer;
            steerVisual = Mathf.MoveTowards(steerVisual, Mathf.Abs(steerInput) > 0.02f ? steerInput : 0f, dt * 5f);

            // 速度：W沿车头前进 / S倒车
            float targetSpeed = 0f;
            if (!OutOfFuel && !inputLocked && input.sqrMagnitude > 0.02f)
                targetSpeed = throttle >= 0f ? throttle * effMaxSpeed : throttle * cfg.maxReverseSpeed;
            float rate = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) ? cfg.acceleration : cfg.braking;
            speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt);

            // 位移与障碍
            Vector3 fwd = Quaternion.Euler(0f, headingYaw, 0f) * Vector3.forward;
            Vector3 candidate = transform.position + fwd * (speed * dt);
            bool pushed = WorldObstacles.PushOut(ref candidate, cfg.vehicleRadius);
            if (pushed) speed *= cfg.obstacleSpeedFactor;
            if (terrain.IsStreaming)
            {
                // 流式无限模式：不再用 worldSize 裁剪，改为软坐标上限
                float lim = terrain.SoftCoordinateLimit - 6f;
                candidate.x = Mathf.Clamp(candidate.x, -lim, lim);
                candidate.z = Mathf.Clamp(candidate.z, -lim, lim);
            }
            else
            {
                candidate.x = Mathf.Clamp(candidate.x, 6f, terrain.WorldSize - 6f);
                candidate.z = Mathf.Clamp(candidate.z, 6f, terrain.WorldSize - 6f);
            }

            float candY = terrain.SampleHeight(candidate);
            if (candY < terrain.WaterLevelY - cfg.deepWaterBlockDepth)
            {
                speed *= 0.2f;   // 深水阻挡
            }
            else
            {
                candidate.y = candY + RideHeight;
                transform.position = candidate;
            }

            // 贴地对齐
            Vector3 pos = transform.position;
            Vector3 up = terrain.SampleNormal(pos);
            Vector3 fwdOnPlane = Vector3.ProjectOnPlane(fwd, up).normalized;
            if (fwdOnPlane.sqrMagnitude < 0.001f)
                fwdOnPlane = Vector3.ProjectOnPlane(transform.forward, up).normalized;
            Quaternion targetRot = Quaternion.LookRotation(fwdOnPlane, up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-10f * dt));

            // 燃料（前进/倒车均按里程消耗）
            if (Mathf.Abs(speed) > 0.05f && stats != null)
                stats.fuel = Mathf.Max(0f, stats.fuel - Mathf.Abs(speed) * dt * cfg.fuelPerMeter);

            // 车轮动画：前轮转向（偏航）+ 四轮行驶滚动（绕轮轴自旋，角速度=车速/轮半径）
            float steerAngle = steerVisual * 32f;
            wheelRollAngle = Mathf.Repeat(wheelRollAngle + (speed / Mathf.Max(0.1f, cfg.wheelRadius)) * Mathf.Rad2Deg * dt, 360f);
            if (frontWheelPivotL != null) frontWheelPivotL.localRotation = frontWheelBaseL * Quaternion.Euler(wheelRollAngle, steerAngle, 0f);
            if (frontWheelPivotR != null) frontWheelPivotR.localRotation = frontWheelBaseR * Quaternion.Euler(wheelRollAngle, steerAngle, 0f);
            if (rearWheelPivotL != null) rearWheelPivotL.localRotation = rearWheelBaseL * Quaternion.Euler(wheelRollAngle, 0f, 0f);
            if (rearWheelPivotR != null) rearWheelPivotR.localRotation = rearWheelBaseR * Quaternion.Euler(wheelRollAngle, 0f, 0f);
        }

        void LateUpdate()
        {
            UpdateMiniView();
        }

        Vector2 ReadInput()
        {
            if (DebugDriveInput != Vector2.zero) return Vector2.ClampMagnitude(DebugDriveInput, 1f);
            var gm = GameManager.Instance;
            if (gm != null && gm.Controls != null) return gm.Controls.Move;
            return Vector2.zero;
        }

        void UpdateMiniView()
        {
            if (miniViewCamera == null) return;

            // 渲染纹理尺寸跟随左下小画面尺寸（UIConfig.miniView × 倍率），
            // 保证画面比例与显示区域一致（现为 280×150），不会拉伸变形
            var ui = GameConfig.UI;
            int rtW = Mathf.Max(64, Mathf.RoundToInt(Mathf.Max(1f, ui.miniView.width) * Mathf.Max(1f, ui.miniViewSuperSample)));
            int rtH = Mathf.Max(64, Mathf.RoundToInt(Mathf.Max(1f, ui.miniView.height) * Mathf.Max(1f, ui.miniViewSuperSample)));

            if (miniRT == null || miniRT.width != rtW || miniRT.height != rtH)
            {
                if (miniRT != null)
                {
                    miniViewCamera.targetTexture = null;
                    miniRT.Release();
                }
                miniRT = new RenderTexture(rtW, rtH, 16, RenderTextureFormat.ARGB32);
                miniRT.Create();
                miniViewCamera.targetTexture = miniRT;
            }

            Vector3 offset = Quaternion.Euler(0f, headingYaw, 0f) * new Vector3(2.6f, 3.1f, -5.4f);
            miniViewCamera.transform.position = transform.position + offset;
            miniViewCamera.transform.LookAt(transform.position + Vector3.up * 1.7f);
        }

        void OnDestroy()
        {
            if (miniRT != null)
            {
                miniRT.Release();
                miniRT = null;
            }
        }
    }
}
