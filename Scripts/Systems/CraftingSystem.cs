using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 合成台：将基础资源按配方转化为紧缺资源。
    /// 配方见 Resources/Configs/EconomyConfig（GameConfig.Economy.recipes）。
    /// </summary>
    public class CraftingSystem : MonoBehaviour
    {
        public static CraftingSystem Instance { get; private set; }

        /// <summary>当前全部配方（来自经济配置）。</summary>
        public static IReadOnlyList<RecipeDef> Recipes => GameConfig.Economy.recipes;

        PlayerStats player;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
        }

        /// <summary>是否在车上（下车步行时禁止使用合成台）。</summary>
        static bool InVehicle
        {
            get
            {
                var mode = PlayerModeController.Instance;
                return mode == null || !mode.OnFoot;
            }
        }

        public bool CanCraft(int index)
        {
            if (player == null) return false;
            if (!InVehicle) return false;   // 只有上车状态才可以使用合成台
            var recipes = GameConfig.Economy.recipes;
            if (index < 0 || index >= recipes.Count) return false;

            var r = recipes[index];
            for (int i = 0; i < r.costs.Length; i++)
            {
                if (r.costs[i].amount <= 0) continue;
                // 耗材从背包 + 基地库存合并判断（上车状态统一使用逻辑）
                if (player.TotalResource(EconomyConfig.Key(r.costs[i].type)) < r.costs[i].amount) return false;
            }
            return true;
        }

        public bool TryCraft(int index)
        {
            if (!CanCraft(index)) return false;

            var r = GameConfig.Economy.recipes[index];
            for (int i = 0; i < r.costs.Length; i++)
            {
                if (r.costs[i].amount <= 0) continue;
                player.ConsumeResourceAnywhere(EconomyConfig.Key(r.costs[i].type), r.costs[i].amount);
            }
            // 合成产出直接存入基地库存
            player.AddToBase(EconomyConfig.Key(r.result), r.resultAmount);
            return true;
        }

        public static string ResourceDisplayName(string key)
        {
            return EconomyConfig.DisplayName(EconomyConfig.TypeOf(key));
        }
    }
}
