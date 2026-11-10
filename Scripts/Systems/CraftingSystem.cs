using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 合成台：将基础资源按配方转化为紧缺资源。
    /// </summary>
    public class CraftingSystem : MonoBehaviour
    {
        public static CraftingSystem Instance { get; private set; }

        public class Recipe
        {
            public string resultKey;
            public int resultAmount = 1;
            public string[] costKeys;
            public int[] costAmounts;
        }

        public static readonly List<Recipe> Recipes = new List<Recipe>
        {
            new Recipe
            {
                resultKey = "steel", resultAmount = 1,
                costKeys = new[] { "stone", "fuel" },
                costAmounts = new[] { 2, 1 },
            },
            new Recipe
            {
                resultKey = "fuel", resultAmount = 1,
                costKeys = new[] { "wood" },
                costAmounts = new[] { 3 },
            },
            new Recipe
            {
                resultKey = "medicine", resultAmount = 1,
                costKeys = new[] { "food", "water" },
                costAmounts = new[] { 2, 1 },
            },
        };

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
            if (index < 0 || index >= Recipes.Count) return false;

            var r = Recipes[index];
            for (int i = 0; i < r.costKeys.Length; i++)
            {
                var item = player.FindBackpackItem(r.costKeys[i]);
                if (item == null || item.amount < r.costAmounts[i]) return false;
            }
            return true;
        }

        public bool TryCraft(int index)
        {
            if (!CanCraft(index)) return false;

            var r = Recipes[index];
            for (int i = 0; i < r.costKeys.Length; i++)
                player.ConsumeResource(r.costKeys[i], r.costAmounts[i]);
            player.AddResource(r.resultKey, r.resultAmount);
            return true;
        }

        public static string ResourceDisplayName(string key)
        {
            switch (key)
            {
                case "water": return "水";
                case "food": return "食物";
                case "wood": return "木材";
                case "stone": return "石材";
                case "steel": return "钢材";
                case "fuel": return "燃料";
                case "medicine": return "药品";
                default: return key;
            }
        }
    }
}
