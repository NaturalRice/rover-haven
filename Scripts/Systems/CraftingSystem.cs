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

        public bool CanCraft(int index)
        {
            if (player == null) return false;
            var recipes = GameConfig.Economy.recipes;
            if (index < 0 || index >= recipes.Count) return false;

            var r = recipes[index];
            for (int i = 0; i < r.costs.Length; i++)
            {
                if (r.costs[i].amount <= 0) continue;
                var item = player.FindBackpackItem(EconomyConfig.Key(r.costs[i].type));
                if (item == null || item.amount < r.costs[i].amount) return false;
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
                player.ConsumeResource(EconomyConfig.Key(r.costs[i].type), r.costs[i].amount);
            }
            player.AddResource(EconomyConfig.Key(r.result), r.resultAmount);
            return true;
        }

        public static string ResourceDisplayName(string key)
        {
            return EconomyConfig.DisplayName(EconomyConfig.TypeOf(key));
        }
    }
}
