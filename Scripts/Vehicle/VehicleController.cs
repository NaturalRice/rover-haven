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
        float slideSpeed;       // 陡坡溜车速度（米/秒，沿坡面向下）
        float posePitch;        // 车身姿态附加俯仰角（度，正=车头抬起；来自低矮障碍顶面探针，平滑插值）
        float poseRoll;         // 车身姿态附加侧倾角（度，正=右侧抬起；来自四轮探针，平滑插值）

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

            // 分层探测 ①：独立实体障碍（WorldObstacles）——低矮环境小物件（LowObstacle 且高度 ≤ maxStepHeight）可碾过，
            // 其余为实体障碍 → 原地刹停（与"坡度太陡爬不上去"区分开）
            bool blockedBySolid = WorldObstacles.PushOutVehicle(ref candidate, cfg.vehicleRadius, cfg.maxStepHeight);
            if (blockedBySolid)
            {
                speed = 0f;
                slideSpeed = 0f;
            }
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
            bool blockedBySlope = false;
            if (candY < terrain.WaterLevelY - cfg.deepWaterBlockDepth)
            {
                speed *= 0.2f;   // 深水阻挡
            }
            else if (!blockedBySolid)
            {
                // 分层探测 ②：地形地面（只采样地形高度，不包含石头/树木等独立物件的高度）
                // - 台阶：沿行进方向 1m 探针的地面抬升超过 maxStepHeight → 过高台阶，原地阻挡（与帧率/车速无关）
                // - 坡度：候选点地形坡度超过 maxClimbSlopeDeg 且不比当前位置更缓 → 陡坡，不能继续向上爬（改为溜车）
                float curY = terrain.SampleHeight(transform.position);
                float candSlope = Vector3.Angle(terrain.SampleNormal(candidate), Vector3.up);
                float curSlope = Vector3.Angle(terrain.SampleNormal(transform.position), Vector3.up);
                Vector3 moveSign = fwd * (speed >= 0f ? 1f : -1f);
                float stepRise = terrain.SampleHeight(transform.position + moveSign) - curY;
                bool stepBlocked = stepRise > cfg.maxStepHeight;
                blockedBySlope = candSlope > cfg.maxClimbSlopeDeg && candSlope >= curSlope;

                if (blockedBySlope)
                {
                    // 陡坡爬不上去：不锁死原地，停止向前推进力，改为沿坡面向下缓慢溜车（见下方溜车逻辑）
                    speed = 0f;
                }
                else if (stepBlocked)
                {
                    speed = 0f;   // 过高台阶：原地阻挡
                }
                else
                {
                    // 跨越可通行低矮障碍时抬高车体：地面高度 = max(地形高度, 可通行低矮障碍顶面高度)
                    float lowTop = WorldObstacles.PassableLowObstacleTopAt(candidate.x, candidate.z, cfg.maxStepHeight);
                    float groundHere = Mathf.Max(candY, lowTop);
                    candidate.y = groundHere + RideHeight;
                    transform.position = candidate;
                }
            }

            // 陡坡溜车：仅"坡度太陡爬不上去"时生效（被实体障碍挡住 / 过高台阶时原地刹停，不溜车）
            if (blockedBySlope && !blockedBySolid)
            {
                Vector3 n = terrain.SampleNormal(transform.position);
                Vector3 downhill = new Vector3(n.x, 0f, n.z);   // 地形法线水平分量 = 下坡方向
                if (downhill.sqrMagnitude > 1e-5f)
                {
                    downhill.Normalize();
                    // 溜车加速并受坡阻力抵抗，受溜车速度上限约束
                    slideSpeed = Mathf.MoveTowards(slideSpeed, cfg.slideSpeedMax, cfg.slideAccel * dt);
                    slideSpeed = Mathf.Max(0f, slideSpeed - cfg.slideResistance * dt);

                    Vector3 slideCand = transform.position + downhill * (slideSpeed * dt);
                    bool slideSolid = WorldObstacles.PushOutVehicle(ref slideCand, cfg.vehicleRadius, cfg.maxStepHeight);
                    if (slideSolid)
                    {
                        slideSpeed = 0f;   // 溜车方向被实体障碍挡住 → 停
                    }
                    else
                    {
                        if (terrain.IsStreaming)
                        {
                            float lim = terrain.SoftCoordinateLimit - 6f;
                            slideCand.x = Mathf.Clamp(slideCand.x, -lim, lim);
                            slideCand.z = Mathf.Clamp(slideCand.z, -lim, lim);
                        }
                        else
                        {
                            slideCand.x = Mathf.Clamp(slideCand.x, 6f, terrain.WorldSize - 6f);
                            slideCand.z = Mathf.Clamp(slideCand.z, 6f, terrain.WorldSize - 6f);
                        }
                        float sy = terrain.SampleHeight(slideCand);
                        if (sy >= terrain.WaterLevelY - cfg.deepWaterBlockDepth)
                        {
                            slideCand.y = sy + RideHeight;
                            transform.position = slideCand;
                        }
                    }
                }
            }
            else
            {
                // 离开陡坡：溜车速度按坡阻力回落
                slideSpeed = Mathf.MoveTowards(slideSpeed, 0f, cfg.slideResistance * dt);
            }

            // 贴地对齐
            Vector3 pos = transform.position;
            Vector3 up = terrain.SampleNormal(pos);
            Vector3 fwdOnPlane = Vector3.ProjectOnPlane(fwd, up).normalized;
            if (fwdOnPlane.sqrMagnitude < 0.001f)
                fwdOnPlane = Vector3.ProjectOnPlane(transform.forward, up).normalized;

            // 车身姿态探针（四点：前左/前右/后左/后右，对应四个车轮位置）
            // 每点取 max(地形高度, 可通行低矮障碍顶面高度)；地形法线对齐已处理地形坡面，这里只取"低矮障碍"带来的附加俯仰/侧倾
            float probeDist = Mathf.Max(0.5f, cfg.poseProbeDistance);
            float rollOff = Mathf.Max(0.1f, cfg.rollProbeOffset);
            Vector3 rightDir = Vector3.Cross(up, fwd);
            rightDir.y = 0f;
            rightDir = rightDir.sqrMagnitude > 1e-4f ? rightDir.normalized : transform.right;

            Vector3 pFL = pos + fwd * probeDist - rightDir * rollOff;
            Vector3 pFR = pos + fwd * probeDist + rightDir * rollOff;
            Vector3 pRL = pos - fwd * probeDist - rightDir * rollOff;
            Vector3 pRR = pos - fwd * probeDist + rightDir * rollOff;

            float tFL = terrain.SampleHeight(pFL), tFR = terrain.SampleHeight(pFR);
            float tRL = terrain.SampleHeight(pRL), tRR = terrain.SampleHeight(pRR);
            float hFL = Mathf.Max(tFL, WorldObstacles.PassableLowObstacleTopAt(pFL.x, pFL.z, cfg.maxStepHeight));
            float hFR = Mathf.Max(tFR, WorldObstacles.PassableLowObstacleTopAt(pFR.x, pFR.z, cfg.maxStepHeight));
            float hRL = Mathf.Max(tRL, WorldObstacles.PassableLowObstacleTopAt(pRL.x, pRL.z, cfg.maxStepHeight));
            float hRR = Mathf.Max(tRR, WorldObstacles.PassableLowObstacleTopAt(pRR.x, pRR.z, cfg.maxStepHeight));

            // 俯仰（Pitch）：前平均 − 后平均（正=车头抬起）；减去地形自身坡度项（法线对齐已包含），只留低矮障碍附加量
            float frontAvg = (hFL + hFR) * 0.5f, rearAvg = (hRL + hRR) * 0.5f;
            float tFrontAvg = (tFL + tFR) * 0.5f, tRearAvg = (tRL + tRR) * 0.5f;
            float surfacePitch = Mathf.Atan2(frontAvg - rearAvg, 2f * probeDist) * Mathf.Rad2Deg;
            float terrainPitch = Mathf.Atan2(tFrontAvg - tRearAvg, 2f * probeDist) * Mathf.Rad2Deg;
            float wheelPitch = surfacePitch - terrainPitch;

            // 车体中心探针（补充俯仰）：障碍落在车体中部、四轮探针都还没踩上时，中心先拉高 → 带出车头抬起的过渡趋势
            // 只比较"低矮障碍带来的抬升量"：centerLift（中心）− wheelLift（四轮平均），且仅取正值（四轮已抬起时不产生反向俯仰）
            float tCenter = terrain.SampleHeight(pos);
            float hCenter = Mathf.Max(tCenter, WorldObstacles.PassableLowObstacleTopAt(pos.x, pos.z, cfg.maxStepHeight));
            float centerLift = hCenter - tCenter;
            float wheelLift = ((frontAvg + rearAvg) * 0.5f) - ((tFrontAvg + tRearAvg) * 0.5f);
            float centerDelta = Mathf.Max(0f, centerLift - wheelLift);
            float centerPitch = Mathf.Atan2(centerDelta, probeDist) * Mathf.Rad2Deg;
            float targetPosePitch = Mathf.Clamp(wheelPitch + cfg.centerProbeWeight * centerPitch, -cfg.poseMaxPitchDeg, cfg.poseMaxPitchDeg);
            posePitch = Mathf.Lerp(posePitch, targetPosePitch, 1f - Mathf.Exp(-Mathf.Max(0.01f, cfg.poseSmoothSpeed) * dt));

            // 侧倾（Roll）：右平均 − 左平均（正=右侧抬高、向左倾）；同样减去地形自身横坡项，只留低矮障碍附加量
            float rightAvg = (hFR + hRR) * 0.5f, leftAvg = (hFL + hRL) * 0.5f;
            float tRightAvg = (tFR + tRR) * 0.5f, tLeftAvg = (tFL + tRL) * 0.5f;
            float surfaceRoll = Mathf.Atan2(rightAvg - leftAvg, 2f * rollOff) * Mathf.Rad2Deg;
            float terrainRoll = Mathf.Atan2(tRightAvg - tLeftAvg, 2f * rollOff) * Mathf.Rad2Deg;
            float targetPoseRoll = Mathf.Clamp(surfaceRoll - terrainRoll, -cfg.poseMaxRollDeg, cfg.poseMaxRollDeg);
            poseRoll = Mathf.Lerp(poseRoll, targetPoseRoll, 1f - Mathf.Exp(-Mathf.Max(0.01f, cfg.rollSmoothSpeed) * dt));

            // 最终旋转 = 地形法线对齐旋转 × 附加俯仰（Pitch）× 附加侧倾（Roll）
            Quaternion targetRot = Quaternion.LookRotation(fwdOnPlane, up)
                                   * Quaternion.Euler(-posePitch, 0f, 0f)
                                   * Quaternion.Euler(0f, 0f, poseRoll);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-10f * dt));

            // 燃料（前进/倒车均按里程消耗）
            if (Mathf.Abs(speed) > 0.05f && stats != null)
                stats.fuel = Mathf.Max(0f, stats.fuel - Mathf.Abs(speed) * dt * cfg.fuelPerMeter);

            // 车轮动画：前轮转向（偏航）+ 四轮行驶滚动（绕轮轴自旋，角速度=车速/轮半径）
            float steerAngle = steerVisual * 32f;
            wheelRollAngle = Mathf.Repeat(wheelRollAngle + ((speed - slideSpeed) / Mathf.Max(0.1f, cfg.wheelRadius)) * Mathf.Rad2Deg * dt, 360f);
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
