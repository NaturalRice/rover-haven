using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>资源定义：显示名、图标底色与背包/基地库存的初始数量（新游戏）。</summary>
    [Serializable]
    public class ResourceDef
    {
        public ResourceType type = ResourceType.Wood;
        public string displayName = "木材";
        public Color iconColor = Color.white;
        public int startBackpack = 0;
        public int startBase = 0;
    }

    /// <summary>一项资源成本（合成/升级用）。</summary>
    [Serializable]
    public class ResourceCost
    {
        public ResourceType type = ResourceType.Stone;
        public int amount = 1;
    }

    /// <summary>合成配方：产出与耗材。</summary>
    [Serializable]
    public class RecipeDef
    {
        public ResourceType result = ResourceType.Steel;
        public int resultAmount = 1;
        public ResourceCost[] costs = { new ResourceCost() };
    }

    /// <summary>经济配置：资源定义、采集参数与合成配方。资产：Resources/Configs/EconomyConfig。</summary>
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "末日基地车/经济配置")]
    public class EconomyConfig : ScriptableObject
    {
        [Header("资源定义（显示名/图标底色/初始数量）")]
        public List<ResourceDef> resources = new List<ResourceDef>
        {
            new ResourceDef { type = ResourceType.Water,    displayName = "水",   iconColor = new Color(0.22f, 0.55f, 0.9f),  startBackpack = 12,  startBase = 40 },
            new ResourceDef { type = ResourceType.Food,     displayName = "食物", iconColor = new Color(0.85f, 0.6f, 0.25f), startBackpack = 8,   startBase = 20 },
            new ResourceDef { type = ResourceType.Wood,     displayName = "木材", iconColor = new Color(0.55f, 0.38f, 0.22f), startBackpack = 25,  startBase = 120 },
            new ResourceDef { type = ResourceType.Stone,    displayName = "石材", iconColor = new Color(0.55f, 0.55f, 0.58f), startBackpack = 40,  startBase = 200 },
            new ResourceDef { type = ResourceType.Steel,    displayName = "钢材", iconColor = new Color(0.38f, 0.42f, 0.52f), startBackpack = 15,  startBase = 80 },
            new ResourceDef { type = ResourceType.Fuel,     displayName = "燃料", iconColor = new Color(0.9f, 0.45f, 0.1f),  startBackpack = 10,  startBase = 35 },
            new ResourceDef { type = ResourceType.Medicine, displayName = "药品", iconColor = new Color(0.85f, 0.25f, 0.3f), startBackpack = 3,   startBase = 6 },
        };

        [Header("库存容量（每种物品上限）")]
        [Tooltip("背包内每种物品数量上限（采集/转移到背包时不超过该值）")] public int backpackItemCapacity = 99;
        [Tooltip("基地库存内每种物品数量上限（合成产出/转移到基地时不超过该值）")] public int baseItemCapacity = 999;

        [Header("采集")]
        [Tooltip("采集判定半径（米）")] public float gatherRange = 7f;
        [Tooltip("采集通道时长（秒）")] public float channelSeconds = 1.5f;
        [Tooltip("每次采集产出数量")] public int yieldPerGather = 3;
        [Tooltip("从采集原点向8方向探测水体的距离")] public float waterProbeDistance = 9f;
        [Tooltip("水深判定余量")] public float waterDepthMargin = 0.5f;

        [Header("合成配方")]
        public List<RecipeDef> recipes = new List<RecipeDef>
        {
            new RecipeDef
            {
                result = ResourceType.Steel, resultAmount = 1,
                costs = new[] { new ResourceCost { type = ResourceType.Stone, amount = 2 }, new ResourceCost { type = ResourceType.Fuel, amount = 1 } },
            },
            new RecipeDef
            {
                result = ResourceType.Fuel, resultAmount = 1,
                costs = new[] { new ResourceCost { type = ResourceType.Wood, amount = 3 } },
            },
            new RecipeDef
            {
                result = ResourceType.Medicine, resultAmount = 1,
                costs = new[] { new ResourceCost { type = ResourceType.Food, amount = 2 }, new ResourceCost { type = ResourceType.Water, amount = 1 } },
            },
        };

        public ResourceDef GetDef(ResourceType t)
        {
            for (int i = 0; i < resources.Count; i++)
                if (resources[i].type == t) return resources[i];
            return null;
        }

        // ---- 静态查询辅助（全局唯一配置，直接经 GameConfig 读取） ----

        public static string Key(ResourceType t)
        {
            switch (t)
            {
                case ResourceType.Wood: return "wood";
                case ResourceType.Stone: return "stone";
                case ResourceType.Steel: return "steel";
                case ResourceType.Food: return "food";
                case ResourceType.Water: return "water";
                case ResourceType.Fuel: return "fuel";
                case ResourceType.Medicine: return "medicine";
                default: return "";
            }
        }

        public static ResourceType TypeOf(string key)
        {
            switch (key)
            {
                case "wood": return ResourceType.Wood;
                case "stone": return ResourceType.Stone;
                case "steel": return ResourceType.Steel;
                case "food": return ResourceType.Food;
                case "water": return ResourceType.Water;
                case "fuel": return ResourceType.Fuel;
                case "medicine": return ResourceType.Medicine;
                default: return ResourceType.None;
            }
        }

        public static string DisplayName(ResourceType t)
        {
            var def = GameConfig.Economy.GetDef(t);
            return def != null ? def.displayName : t.ToString();
        }

        public static Color IconColorOf(ResourceType t)
        {
            var def = GameConfig.Economy.GetDef(t);
            return def != null ? def.iconColor : Color.white;
        }
    }
}
