using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 生存消耗系统：饥饿/口渴随游戏时间上升，满值后持续扣血；
    /// 支持进食（食物）、饮水（水）、治疗（药品）与为基地车加注（燃料）。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class SurvivalSystem : MonoBehaviour
    {
        public static SurvivalSystem Instance { get; private set; }

        [Header("速率（每游戏小时）")]
        public float hungerPerHour = 8.5f;     // 饥饿上升
        public float thirstPerHour = 12f;      // 口渴上升
        public float starveHpPerHour = 4f;     // 饥饿满时扣血
        public float dehydrateHpPerHour = 8f;  // 口渴满时扣血

        [Header("动作效果")]
        public float eatHungerReduction = 40f;
        public float drinkThirstReduction = 40f;
        public float medicineHpRestore = 35f;
        public float vehicleFuelPerItem = 10f; // 每份燃料加注的能量
        public const int RepairSteelCost = 2;   // 维修消耗钢材
        public float repairHpRestore = 40f;     // 每次维修恢复血量
        public float repairPartRestore = 15f;    // 每次维修恢复部件耐久

        public float Hunger { get; private set; }
        public float Thirst { get; private set; }

        PlayerStats player;
        VehicleStats vehicleStats;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
            vehicleStats = gm != null && gm.Vehicle != null ? gm.Vehicle.GetComponent<VehicleStats>() : null;
        }

        void Update()
        {
            var clock = TimeSystem.Instance;
            if (clock == null) return;

            float gameHours = Time.deltaTime * (TimeSystem.GameMinutesPerRealSecond / 60f) * clock.DebugTimeScale;

            // 生活舱升级：饥渴消耗降低
            float survivalFactor = 1f - Mathf.Clamp01(vehicleStats != null ? vehicleStats.survivalBonusPct : 0f);

            Hunger = Mathf.Min(100f, Hunger + hungerPerHour * survivalFactor * gameHours);
            Thirst = Mathf.Min(100f, Thirst + thirstPerHour * survivalFactor * gameHours);

            float hpDrain = 0f;
            if (Hunger >= 99.9f) hpDrain += starveHpPerHour;
            if (Thirst >= 99.9f) hpDrain += dehydrateHpPerHour;
            if (hpDrain > 0f && player != null)
                player.hp = Mathf.Max(0f, player.hp - hpDrain * gameHours);
        }

        // ---- 动作 ----

        public bool TryEat()
        {
            if (player == null || !player.ConsumeResource("food", 1)) return false;
            Hunger = Mathf.Max(0f, Hunger - eatHungerReduction);
            return true;
        }

        public bool TryDrink()
        {
            if (player == null || !player.ConsumeResource("water", 1)) return false;
            Thirst = Mathf.Max(0f, Thirst - drinkThirstReduction);
            return true;
        }

        public bool TryUseMedicine()
        {
            if (player == null || !player.ConsumeResource("medicine", 1)) return false;
            player.hp = Mathf.Min(player.hpMax, player.hp + medicineHpRestore);
            return true;
        }

        /// <summary>消耗1份背包燃料为基地车加注能量。</summary>
        public bool TryRefuelVehicle()
        {
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : null;
            if (veh == null || player == null) return false;

            var stats = veh.GetComponent<VehicleStats>();
            if (stats == null || stats.fuel >= stats.fuelMax - 0.01f) return false;
            if (!player.ConsumeResource("fuel", 1)) return false;

            stats.fuel = Mathf.Min(stats.fuelMax, stats.fuel + vehicleFuelPerItem);
            return true;
        }

        /// <summary>消耗钢材维修基地车：恢复血量与全部件耐久（血量归零时重新发动）。</summary>
        public bool TryRepairVehicle()
        {
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : null;
            if (veh == null || player == null) return false;

            var stats = veh.GetComponent<VehicleStats>();
            if (stats == null || stats.hp >= stats.hpMax) return false;
            if (!player.ConsumeResource("steel", RepairSteelCost)) return false;

            stats.hp = Mathf.Min(stats.hpMax, stats.hp + repairHpRestore);
            for (int i = 0; i < stats.parts.Count; i++)
                stats.parts[i].durability = Mathf.Min(stats.parts[i].durabilityMax, stats.parts[i].durability + repairPartRestore);
            return true;
        }

        // ---- 调试/演示 ----
        public void DebugSet(float hunger, float thirst)
        {
            Hunger = Mathf.Clamp(hunger, 0f, 100f);
            Thirst = Mathf.Clamp(thirst, 0f, 100f);
        }

        /// <summary>读档用：直接设置饥饿/口渴。</summary>
        public void Set(float hunger, float thirst)
        {
            Hunger = Mathf.Clamp(hunger, 0f, 100f);
            Thirst = Mathf.Clamp(thirst, 0f, 100f);
        }
    }
}
