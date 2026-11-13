using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 玩家状态控制：开车 / 下车步行切换（F键或HUD按钮），
    /// 负责相机跟随目标切换、安全下车位置、上车距离限制、玩家死亡处理与基地部署快捷键（B）。
    /// 参数见 Resources/Configs/SurvivalConfig（GameConfig.Survival 下车步行部分）。
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class PlayerModeController : MonoBehaviour
    {
        public static PlayerModeController Instance { get; private set; }

        public bool OnFoot { get; private set; }
        public GameObject AvatarObject { get; private set; }

        /// <summary>当前操控实体的世界位置（步行=角色，否则=基地车）。供采集/怪物索敌等系统使用。</summary>
        public Vector3 ActivePosition
        {
            get
            {
                if (OnFoot && AvatarObject != null) return AvatarObject.transform.position;
                var veh = FindVehicle();
                return veh != null ? veh.transform.position : Vector3.zero;
            }
        }

        VehicleController cachedVehicle;
        CameraRig cachedRig;
        float switchCooldown;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            cachedVehicle = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            cachedRig = FindObjectOfType<CameraRig>();
        }

        VehicleController FindVehicle()
        {
            if (cachedVehicle != null) return cachedVehicle;
            var gm = GameManager.Instance;
            cachedVehicle = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            return cachedVehicle;
        }

        void Update()
        {
            switchCooldown = Mathf.Max(0f, switchCooldown - Time.deltaTime);
            if (switchCooldown > 0f) return;

            if (Input.GetKeyDown(KeyCode.F)) ToggleFoot();
            else if (Input.GetKeyDown(KeyCode.B))
            {
                var v = FindVehicle();
                if (v != null) v.ToggleDeploy();
            }
        }

        public void ToggleFoot()
        {
            if (OnFoot) EnterVehicle();
            else ExitVehicle();
        }

        void ExitVehicle()
        {
            var veh = FindVehicle();
            if (veh == null) return;

            var gm = GameManager.Instance;
            var terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
            if (terrain == null || !terrain.IsReady) return;

            if (AvatarObject == null) BuildAvatar();

            var cfg = GameConfig.Survival;

            // 选择安全下车点（车侧/车后优先，避开深水）
            Vector3 basePos = veh.transform.position;
            Vector3 right = veh.transform.right;
            Vector3[] candidates =
            {
                basePos + right * cfg.exitSideOffset,
                basePos - right * cfg.exitSideOffset,
                basePos - veh.transform.forward * cfg.exitFrontBackOffset,
                basePos + veh.transform.forward * cfg.exitFrontBackOffset,
            };
            Vector3 spawn = basePos;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (terrain.SampleHeight(candidates[i]) >= terrain.WaterLevelY + 0.6f) { spawn = candidates[i]; break; }
            }

            Vector3 p = new Vector3(spawn.x, 0f, spawn.z);
            WorldObstacles.PushOut(ref p, 0.5f);
            p.y = terrain.SampleHeight(p);

            AvatarObject.transform.position = p;
            AvatarObject.transform.rotation = Quaternion.Euler(0f, veh.transform.eulerAngles.y, 0f);
            AvatarObject.SetActive(true);
            OnFoot = true;

            if (cachedRig != null) cachedRig.SetTarget(AvatarObject.transform, cfg.footCameraDistance);
            switchCooldown = cfg.modeSwitchCooldown;
        }

        public void EnterVehicle()
        {
            var veh = FindVehicle();
            if (veh == null || AvatarObject == null)
            {
                OnFoot = false;
                return;
            }

            var cfg = GameConfig.Survival;

            // 距离太远不能上车
            if (Vector3.Distance(AvatarObject.transform.position, veh.transform.position) > cfg.enterVehicleRange) return;

            AvatarObject.SetActive(false);
            OnFoot = false;
            if (cachedRig != null) cachedRig.SetTarget(veh.transform, cfg.vehicleCameraDistance);
            switchCooldown = cfg.modeSwitchCooldown;
        }

        /// <summary>玩家生命归零：退回基地车，恢复少量生命。</summary>
        public void HandlePlayerDeath()
        {
            var veh = FindVehicle();
            var player = GameManager.Instance != null ? GameManager.Instance.Player : FindObjectOfType<PlayerStats>();

            if (veh != null && AvatarObject != null)
            {
                AvatarObject.transform.position = veh.transform.position;
                AvatarObject.SetActive(false);
            }
            OnFoot = false;
            if (player != null) player.hp = Mathf.Max(player.hp, GameConfig.Survival.deathRestoreHp);
            if (cachedRig != null && veh != null) cachedRig.SetTarget(veh.transform, GameConfig.Survival.vehicleCameraDistance);
            switchCooldown = 0.6f;
            Debug.Log("玩家被击倒，已退回基地车");
        }

        void BuildAvatar()
        {
            AvatarObject = new GameObject("PlayerAvatar");
            AvatarObject.AddComponent<PlayerAvatar>();
        }
    }
}
