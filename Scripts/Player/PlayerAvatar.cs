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

        [Header("美术模型（由 PlayerModeController 注入）")]
        public GameObject model;
        public List<MonsterPartMaterial> materials;

        TerrainGenerator terrain;
        Transform visualRoot;
        MonsterModelRig rig;
        Vector3 lastPos;
        float locomotion;
        float bobPhase;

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
            Vector3 candidate = transform.position + dir * (moveSpeed * Time.deltaTime);
            WorldObstacles.PushOut(ref candidate, 0.45f);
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

            // 不涉深水
            if (terrain.SampleHeight(candidate) >= terrain.WaterLevelY - GameConfig.Survival.avatarWadeDepth)
                transform.position = new Vector3(candidate.x, terrain.SampleHeight(candidate), candidate.z);
            else
            {
                Vector3 p = transform.position;
                p.y = terrain.SampleHeight(p);
                transform.position = p;
            }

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
