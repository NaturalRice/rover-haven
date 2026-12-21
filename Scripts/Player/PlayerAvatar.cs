using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 离车步行角色：相机相对8方向移动、贴地、障碍推挤、不涉深水。
    /// 仅在下车模式（PlayerModeController.OnFoot）下响应输入。
    /// 视觉：优先使用美术模型（m_player，15 段拆分），复用 MonsterModelRig 的程序化双足动画
    /// （与丧尸同一套骨架规范：Body → Head/Backpack/四肢链，枢轴在关节）；无模型时回退灰盒。
    /// </summary>
    [DefaultExecutionOrder(5)]
    public class PlayerAvatar : MonoBehaviour
    {
        [Header("测试/演示")]
        public Vector2 DebugMoveInput;   // 非零时覆盖玩家输入
        public bool DebugJumpRequest;    // 置 true 触发一次跳跃（等价按空格；测试用）

        [Header("美术模型（由 PlayerModeController 注入）")]
        public GameObject model;
        public List<MonsterPartMaterial> materials;

        TerrainGenerator terrain;
        Transform visualRoot;
        MonsterModelRig rig;
        Vector3 lastPos;
        float locomotion;
        float bobPhase;
        float verticalVelocity;   // 跳跃/重力垂直速度
        bool grounded = true;     // 着地状态（地面探测结果，供调试/测试读取）

        /// <summary>当前是否着地（地面探测判定；跳跃中为 false）。</summary>
        public bool Grounded => grounded;

        /// <summary>由 PlayerModeController 在激活前注入（Awake 之前调用）。</summary>
        public void Configure(GameObject modelPrefab, List<MonsterPartMaterial> partMaterials)
        {
            model = modelPrefab;
            materials = partMaterials;
        }

        void Awake()
        {
            bobPhase = Random.value * 10f;
            BuildVisual();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
            lastPos = transform.position;
        }

        void BuildVisual()
        {
            if (model != null)
            {
                var inst = Instantiate(model, transform);
                inst.name = "Visual";
                inst.transform.localPosition = Vector3.zero;   // 保留 FBX 根旋转（轴向转换），只对齐位置
                inst.transform.localScale = Vector3.one;
                visualRoot = inst.transform;

                rig = MonsterModelRig.Build(inst, materials);
                rig.armForwardAngle = 0f;   // 玩家自然垂臂（丧尸是前伸姿势）
                return;
            }

            // ---- 灰盒回退 ----
            var root = new GameObject("Visual").transform;
            root.SetParent(transform, false);
            visualRoot = root;

            Material body = new Material(Shader.Find("Standard")) { color = new Color(0.78f, 0.48f, 0.16f) };
            Material skin = new Material(Shader.Find("Standard")) { color = new Color(0.92f, 0.78f, 0.62f) };
            Material pack = new Material(Shader.Find("Standard")) { color = new Color(0.25f, 0.22f, 0.18f) };

            Box("Body", root, new Vector3(0f, 1.05f, 0f), new Vector3(0.46f, 0.62f, 0.3f), body);
            Box("Head", root, new Vector3(0f, 1.56f, 0f), new Vector3(0.3f, 0.3f, 0.3f), skin);
            Box("Backpack", root, new Vector3(0f, 1.12f, -0.22f), new Vector3(0.36f, 0.46f, 0.2f), pack);
            Box("LegL", root, new Vector3(0.12f, 0.38f, 0f), new Vector3(0.17f, 0.72f, 0.19f), pack);
            Box("LegR", root, new Vector3(-0.12f, 0.38f, 0f), new Vector3(0.17f, 0.72f, 0.19f), pack);
            Box("ArmL", root, new Vector3(0.3f, 1.12f, 0f), new Vector3(0.14f, 0.5f, 0.16f), body);
            Box("ArmR", root, new Vector3(-0.3f, 1.12f, 0f), new Vector3(0.14f, 0.5f, 0.16f), body);
        }

        void Update()
        {
            var mode = PlayerModeController.Instance;
            if (mode == null || !mode.OnFoot || terrain == null || !terrain.IsReady) return;

            var gm = GameManager.Instance;
            Vector2 input = DebugMoveInput != Vector2.zero
                ? Vector2.ClampMagnitude(DebugMoveInput, 1f)
                : (gm != null && gm.Controls != null ? gm.Controls.Move : Vector2.zero);

            // 相机相对移动方向
            var cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            right.y = 0f;
            right = right.sqrMagnitude > 0.001f ? right.normalized : Vector3.right;

            Vector3 dir = fwd * input.y + right * input.x;
            if (dir.sqrMagnitude > 0.01f) dir.Normalize();
            else dir = Vector3.zero;

            var survivalCfg = GameConfig.Survival;
            // 步行时按住 Shift 切换跑步，松开回到普通步行（仅在 OnFoot 分支内生效，上车后不执行）
            bool running = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float moveSpeed = running ? survivalCfg.avatarRunSpeed : survivalCfg.avatarMoveSpeed;

            Vector3 pos = transform.position;
            // 地面探测（稳定判定，不依赖 y 速度）：与地面高度差 ≤ jumpGroundCheckDistance 视为着地
            // 地面高度 = 地形高度，并叠加低矮环境障碍顶面（低矮石块：脚部达到顶面高度时可站上去）
            float groundY = terrain.SampleHeight(pos);
            float lowTop = WorldObstacles.LowObstacleTopAt(pos.x, pos.z, pos.y);
            if (lowTop > groundY) groundY = lowTop;
            bool onGround = (pos.y - groundY) <= survivalCfg.jumpGroundCheckDistance;
            if (onGround && verticalVelocity < 0f) verticalVelocity = 0f;

            // 跳跃：仅 OnFoot 分支内执行（上车时空格无效）；仅着地可跳（空中不能二段跳）
            bool jumpPressed = Input.GetKeyDown(KeyCode.Space) || DebugJumpRequest;
            DebugJumpRequest = false;
            if (onGround && jumpPressed)
            {
                verticalVelocity = survivalCfg.jumpVelocity;
                onGround = false;
            }

            Vector3 candidate = pos + dir * (moveSpeed * Time.deltaTime);
            // 步行推挤：低矮障碍当脚部达到/高于其顶面时不再横向阻挡（可跳上/站立顶面）
            WorldObstacles.PushOutOnFoot(ref candidate, 0.45f, pos.y);
            if (terrain.IsStreaming)
            {
                // 流式无限模式：不再用 worldSize 裁剪，改为软坐标上限
                float lim = terrain.SoftCoordinateLimit - 5f;
                candidate.x = Mathf.Clamp(candidate.x, -lim, lim);
                candidate.z = Mathf.Clamp(candidate.z, -lim, lim);
            }
            else
            {
                candidate.x = Mathf.Clamp(candidate.x, 5f, terrain.WorldSize - 5f);
                candidate.z = Mathf.Clamp(candidate.z, 5f, terrain.WorldSize - 5f);
            }

            // 水平移动（不涉深水，保留原逻辑）
            Vector3 next = pos;
            if (terrain.SampleHeight(candidate) >= terrain.WaterLevelY - survivalCfg.avatarWadeDepth)
            {
                next.x = candidate.x;
                next.z = candidate.z;
            }

            // 垂直运动：着地时贴地跟随地形（上下坡）；离地（跳跃中）受重力，落地钳到地面（不穿透地形）
            float nextGroundY = terrain.SampleHeight(next);
            float nextLowTop = WorldObstacles.LowObstacleTopAt(next.x, next.z, pos.y);
            if (nextLowTop > nextGroundY) nextGroundY = nextLowTop;
            if (onGround)
            {
                next.y = nextGroundY;
                verticalVelocity = 0f;
                grounded = true;
            }
            else
            {
                verticalVelocity -= survivalCfg.jumpGravity * Time.deltaTime;
                float y = pos.y + verticalVelocity * Time.deltaTime;
                if (y <= nextGroundY)
                {
                    y = nextGroundY;
                    verticalVelocity = 0f;
                    grounded = true;
                }
                else grounded = false;
                next.y = y;
            }
            transform.position = next;

            if (dir != Vector3.zero)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-12f * Time.deltaTime));

            // 行走动画：按实际位移推算移动强度驱动程序化骨架
            if (rig != null)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                float spd = Vector3.Distance(transform.position, lastPos) / dt;
                lastPos = transform.position;
                locomotion = Mathf.Lerp(locomotion, Mathf.Clamp01(spd / Mathf.Max(0.2f, moveSpeed)), dt * 8f);
                rig.SetLocomotion(locomotion);
            }
            else if (visualRoot != null)
            {
                // 灰盒回退：简单摆动
                float bob = dir != Vector3.zero ? Mathf.Sin(Time.time * 11f + bobPhase) * 0.06f : 0f;
                visualRoot.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        static void Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
