using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    [Serializable]
    public class ResourceItem
    {
        public string key;
        public string displayName;
        public int amount;
        public Color iconColor;

        public ResourceItem() { }

        public ResourceItem(string key, string displayName, int amount, Color iconColor)
        {
            this.key = key;
            this.displayName = displayName;
            this.amount = amount;
            this.iconColor = iconColor;
        }
    }

    /// <summary>玩家状态：生命、钱币与随身资源（采集产出进入背包，动作消耗从背包扣除）。</summary>
    public class PlayerStats : MonoBehaviour
    {
        public float hp = 100f;
        public float hpMax = 100f;
        public int coins = 1288;

        public List<ResourceItem> backpack = new List<ResourceItem>
        {
            new ResourceItem("water", "水", 12, new Color(0.22f, 0.55f, 0.9f)),
            new ResourceItem("food", "食物", 8, new Color(0.85f, 0.6f, 0.25f)),
            new ResourceItem("wood", "木材", 25, new Color(0.55f, 0.38f, 0.22f)),
            new ResourceItem("stone", "石材", 40, new Color(0.55f, 0.55f, 0.58f)),
            new ResourceItem("steel", "钢材", 15, new Color(0.38f, 0.42f, 0.52f)),
            new ResourceItem("fuel", "燃料", 10, new Color(0.9f, 0.45f, 0.1f)),
            new ResourceItem("medicine", "药品", 3, new Color(0.85f, 0.25f, 0.3f)),
        };

        public List<ResourceItem> baseInventory = new List<ResourceItem>
        {
            new ResourceItem("water", "水", 40, new Color(0.22f, 0.55f, 0.9f)),
            new ResourceItem("food", "食物", 20, new Color(0.85f, 0.6f, 0.25f)),
            new ResourceItem("wood", "木材", 120, new Color(0.55f, 0.38f, 0.22f)),
            new ResourceItem("stone", "石材", 200, new Color(0.55f, 0.55f, 0.58f)),
            new ResourceItem("steel", "钢材", 80, new Color(0.38f, 0.42f, 0.52f)),
            new ResourceItem("fuel", "燃料", 35, new Color(0.9f, 0.45f, 0.1f)),
            new ResourceItem("medicine", "药品", 6, new Color(0.85f, 0.25f, 0.3f)),
        };

        public ResourceItem FindBackpackItem(string key)
        {
            for (int i = 0; i < backpack.Count; i++)
                if (backpack[i].key == key) return backpack[i];
            return null;
        }

        public void AddResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item != null) item.amount += count;
        }

        public bool ConsumeResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item == null || item.amount < count) return false;
            item.amount -= count;
            return true;
        }
    }
}
