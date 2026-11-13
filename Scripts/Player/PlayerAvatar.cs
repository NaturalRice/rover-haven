using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 离车步行角色（灰盒）：相机相对8方向移动、贴地、障碍推挤、不涉深水、简单摆动动画。
    /// 仅在下车模式（PlayerModeController.OnFoot）下响应输入。
    /// 移动速度见 Resources/Configs/SurvivalConfig。
    /// </summary>
    [DefaultExecutionOrder(5)]
    public class PlayerAvatar : MonoBehaviour
    {
        [Header("测试/演示")]
        public Vector2 DebugMoveInput;   // 非零时覆盖玩家输入

        TerrainGenerator terrain;
        Transform visualRoot;
        float bobPhase;

        void Awake()
        {
            bobPhase = Random.value * 10f;
            BuildVisual();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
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

            Vector3 candidate = transform.position + dir * (GameConfig.Survival.avatarMoveSpeed * Time.deltaTime);
            WorldObstacles.PushOut(ref candidate, 0.45f);
            candidate.x = Mathf.Clamp(candidate.x, 5f, terrain.WorldSize - 5f);
            candidate.z = Mathf.Clamp(candidate.z, 5f, terrain.WorldSize - 5f);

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

            // 走动摆动
            if (visualRoot != null)
            {
                float bob = dir != Vector3.zero ? Mathf.Sin(Time.time * 11f + bobPhase) * 0.06f : 0f;
                visualRoot.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        void BuildVisual()
        {
            var root = new GameObject("Visual").transform;
            root.SetParent(transform, false);
            visualRoot = root;

            Material body = new Material(Shader.Find("Standard")) { color = new Color(0.78f, 0.48f, 0.16f) };   // 亮橙色便于辨认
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
