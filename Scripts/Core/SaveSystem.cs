using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoverHaven
{
    /// <summary>
    /// 存档系统：JSON文件保存玩家/生存/车辆/位置状态；
    /// 自动存档间隔见 Resources/Configs/SystemConfig；配合标题界面提供 继续游戏 / 重新开始。
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        public const int SaveVersion = 1;

        public static bool HasSave => File.Exists(SavePath);

        static string SavePath => Path.Combine(Application.persistentDataPath, "roverhaven_save.json");

        [Serializable]
        class ItemSave
        {
            public string key;
            public int amount;
        }

        [Serializable]
        class PartSave
        {
            public string name;
            public int level;
            public float durability;
        }

        [Serializable]
        class SaveData
        {
            public int version = SaveVersion;
            public float playerHp;
            public int coins;
            public List<ItemSave> backpack = new List<ItemSave>();
            public List<ItemSave> inventory = new List<ItemSave>();
            public float hunger;
            public float thirst;
            public float vehHp;
            public float vehFuel;
            public float bonusSpeed, bonusTurn, bonusTurretDamage, bonusTurretRange, survivalBonusPct;
            public float bonusHeadlightRange, bonusHeadlightIntensity;
            public bool headlightsOn;
            public List<PartSave> parts = new List<PartSave>();
            public float vehX, vehY, vehZ, vehHeading;
            public bool deployed;
            // 玩家修改记录（区块流式加载）：已采集资源 + 玩家手动放置物体
            public List<HarvestRecord> harvest = new List<HarvestRecord>();
            public List<PlacedObjectRecord> placed = new List<PlacedObjectRecord>();
        }

        bool gameStarted;
        float autoSaveTimer;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            // 存档存在但玩家直接进入（未经标题界面，如编辑器测试）时，不自动应用
        }

        void Update()
        {
            if (!gameStarted) return;

            autoSaveTimer += Time.unscaledDeltaTime;
            if (autoSaveTimer >= GameConfig.Settings.autoSaveIntervalSeconds)
            {
                autoSaveTimer = 0f;
                Save();
            }
        }

        void OnApplicationQuit()
        {
            if (gameStarted) Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && gameStarted) Save();
        }

        /// <summary>标题界面点击任意开始按钮后调用：开始自动存档。</summary>
        public void NotifyGameStarted()
        {
            gameStarted = true;
        }

        // ---- 保存 ----

        public void Save()
        {
            try
            {
                var gm = GameManager.Instance;
                if (gm == null || gm.Player == null || gm.Vehicle == null) return;

                PlayerStats p = gm.Player;
                SurvivalSystem s = gm.Survival;
                VehicleController veh = gm.Vehicle;
                VehicleStats v = veh.GetComponent<VehicleStats>();

                var data = new SaveData
                {
                    version = SaveVersion,
                    playerHp = p.hp,
                    coins = p.coins,
                    hunger = s != null ? s.Hunger : 0f,
                    thirst = s != null ? s.Thirst : 0f,
                    vehHp = v.hp,
                    vehFuel = v.fuel,
                    bonusSpeed = v.bonusSpeed,
                    bonusTurn = v.bonusTurn,
                    bonusTurretDamage = v.bonusTurretDamage,
                    bonusTurretRange = v.bonusTurretRange,
                    survivalBonusPct = v.survivalBonusPct,
                    bonusHeadlightRange = v.bonusHeadlightRange,
                    bonusHeadlightIntensity = v.bonusHeadlightIntensity,
                    headlightsOn = veh.HeadlightsOn,
                    vehX = veh.transform.position.x,
                    vehY = veh.transform.position.y,
                    vehZ = veh.transform.position.z,
                    vehHeading = veh.transform.eulerAngles.y,
                    deployed = veh.IsDeployed,
                };

                foreach (var item in p.backpack) data.backpack.Add(new ItemSave { key = item.key, amount = item.amount });
                foreach (var item in p.baseInventory) data.inventory.Add(new ItemSave { key = item.key, amount = item.amount });
                foreach (var part in v.parts) data.parts.Add(new PartSave { name = part.displayName, level = part.level, durability = part.durability });

                // 玩家修改记录（单独保存，区块本身不保存）
                data.harvest = WorldModifications.ExportHarvest();
                data.placed = WorldModifications.ExportPlaced();

                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("存档失败: " + e.Message);
            }
        }

        // ---- 读取 ----

        /// <summary>读取并存档到当前运行状态（继续游戏）。返回是否成功。</summary>
        public bool ApplyLatest()
        {
            if (!HasSave) return false;

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("读档失败: " + e.Message);
                return false;
            }
            if (data == null || data.version != SaveVersion) return false;

            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.Vehicle == null) return false;

            PlayerStats p = gm.Player;
            p.hp = Mathf.Max(1f, data.playerHp);
            p.coins = data.coins;
            ApplyItems(p.backpack, data.backpack);
            ApplyItems(p.baseInventory, data.inventory);

            if (gm.Survival != null) gm.Survival.Set(data.hunger, data.thirst);

            VehicleController veh = gm.Vehicle;
            VehicleStats v = veh.GetComponent<VehicleStats>();
            v.hp = Mathf.Clamp(data.vehHp, 0f, v.hpMax);
            v.fuel = Mathf.Clamp(data.vehFuel, 0f, v.fuelMax);
            v.bonusSpeed = data.bonusSpeed;
            v.bonusTurn = data.bonusTurn;
            v.bonusTurretDamage = data.bonusTurretDamage;
            v.bonusTurretRange = data.bonusTurretRange;
            v.survivalBonusPct = data.survivalBonusPct;
            v.bonusHeadlightRange = data.bonusHeadlightRange;
            v.bonusHeadlightIntensity = data.bonusHeadlightIntensity;
            veh.SetHeadlights(data.headlightsOn);

            foreach (var part in data.parts)
            {
                for (int i = 0; i < v.parts.Count; i++)
                {
                    if (v.parts[i].displayName == part.name)
                    {
                        v.parts[i].level = part.level;
                        v.parts[i].durability = Mathf.Clamp(part.durability, 0f, v.parts[i].durabilityMax);
                        break;
                    }
                }
            }

            veh.ApplySavedState(new Vector3(data.vehX, data.vehY, data.vehZ), data.vehHeading);
            if (data.deployed && !veh.IsDeployed) veh.ToggleDeploy();

            // 玩家修改记录：导入后重新应用到已加载区块（已采集节点 / 放置物体）
            WorldModifications.Import(data.harvest, data.placed);
            if (gm.Terrain != null) gm.Terrain.ReapplyModifications();

            Debug.Log("已载入存档：" + SavePath);
            return true;
        }

        static void ApplyItems(List<ResourceItem> target, List<ItemSave> saved)
        {
            for (int i = 0; i < saved.Count; i++)
            {
                for (int k = 0; k < target.Count; k++)
                {
                    if (target[k].key == saved[i].key)
                    {
                        target[k].amount = saved[i].amount;
                        break;
                    }
                }
            }
        }

        // ---- 新游戏 ----

        /// <summary>重新开始：删除存档、重置生存时间、重载场景。</summary>
        public void NewGame()
        {
            DeleteSave();
            if (TimeSystem.Instance != null) TimeSystem.Instance.ResetSave();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("删档失败: " + e.Message);
            }
        }

        /// <summary>测试辅助：读取存档原始JSON文本。</summary>
        public static string ReadRawSave()
        {
            return HasSave ? File.ReadAllText(SavePath) : "";
        }
    }
}
