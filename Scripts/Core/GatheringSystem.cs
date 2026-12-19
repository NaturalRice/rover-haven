using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 采集系统：检测基地车附近（默认7米）最近的可用资源节点，或邻近的水体；
    /// 按 E / 点击HUD采集按钮进行短通道采集（带进度），产出进入玩家背包。
    /// 参数见 Resources/Configs/EconomyConfig（GameConfig.Economy）。
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class GatheringSystem : MonoBehaviour
    {
        public static GatheringSystem Instance { get; private set; }

        public ResourceNode Target { get; private set; }
        public bool IsWaterTarget { get; private set; }
        public bool Gathering { get; private set; }
        public float Progress01 { get; private set; }

        VehicleController vehicle;
        TerrainGenerator terrain;
        PlayerStats player;
        float channelTimer;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            vehicle = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
            player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
        }

        void Update()
        {
            if (vehicle == null || terrain == null || !terrain.IsReady) return;

            // 只有下车步行状态才允许采集；在车上（或切换瞬间）禁止并取消采集
            var mode = PlayerModeController.Instance;
            if (mode == null || !mode.OnFoot)
            {
                if (Gathering) CancelGather();
                Target = null;
                IsWaterTarget = false;
                return;
            }

            FindTarget();

            var cfg = GameConfig.Economy;
            if (Gathering)
            {
                bool outOfRange = Target != null
                    ? Vector3.Distance(GatherOrigin, Target.transform.position) > cfg.gatherRange + Target.extraGatherRange + 2f
                    : !IsWaterTarget;
                if (outOfRange)
                {
                    CancelGather();
                }
                else
                {
                    channelTimer += Time.deltaTime;
                    Progress01 = Mathf.Clamp01(channelTimer / cfg.channelSeconds);
                    if (channelTimer >= cfg.channelSeconds) CompleteGather();
                }
            }

            if (Input.GetKeyDown(KeyCode.E)) TryStartGather();
        }

        /// <summary>采集原点：步行时为角色位置，否则为基地车位置。</summary>
        Vector3 GatherOrigin
        {
            get
            {
                var mode = PlayerModeController.Instance;
                if (mode != null && mode.OnFoot) return mode.ActivePosition;
                return vehicle != null ? vehicle.transform.position : Vector3.zero;
            }
        }

        void FindTarget()
        {
            if (Gathering) return;   // 采集期间锁定目标

            var cfg = GameConfig.Economy;
            Vector3 vp = GatherOrigin;
            ResourceNode best = null;
            float bestD = float.MaxValue;

            var nodes = ResourceNode.All;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode n = nodes[i];
                if (!n.Available) continue;
                // 排名按原始距离（近者优先）；大型障碍（如废墟建筑）仅放宽可采范围上限
                float d = Vector3.Distance(vp, n.transform.position);
                if (d > cfg.gatherRange + n.extraGatherRange) continue;
                if (d < bestD)
                {
                    bestD = d;
                    best = n;
                }
            }

            Target = best;
            IsWaterTarget = best == null && NearWater(vp);
        }

        bool NearWater(Vector3 p)
        {
            var cfg = GameConfig.Economy;
            for (int d = 0; d < 8; d++)
            {
                float ang = d * 45f * Mathf.Deg2Rad;
                Vector3 q = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * cfg.waterProbeDistance;
                if (!terrain.IsStreaming && (q.x < 0f || q.z < 0f || q.x > terrain.WorldSize || q.z > terrain.WorldSize)) continue;
                if (terrain.SampleHeight(q) < terrain.WaterLevelY - cfg.waterDepthMargin) return true;
            }
            return false;
        }

        public void TryStartGather()
        {
            var mode = PlayerModeController.Instance;
            if (mode == null || !mode.OnFoot) return;   // 上车状态禁止采集
            if (Gathering || (Target == null && !IsWaterTarget)) return;
            Gathering = true;
            channelTimer = 0f;
            Progress01 = 0f;
        }

        public void CancelGather()
        {
            Gathering = false;
            channelTimer = 0f;
            Progress01 = 0f;
        }

        void CompleteGather()
        {
            Gathering = false;
            channelTimer = 0f;
            Progress01 = 0f;

            int yield = GameConfig.Economy.yieldPerGather;
            if (Target != null)
            {
                int got = Target.TryGather(yield);
                if (got > 0)
                {
                    player.AddResource(Target.ResourceKey, got);
                    AudioManager.PlayGatherDone();
                }
            }
            else if (IsWaterTarget)
            {
                player.AddResource("water", yield);
                AudioManager.PlayGatherDone();
            }
        }
    }
}
