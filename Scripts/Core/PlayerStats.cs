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

    /// <summary>玩家状态：生命、钱币与随身资源（采集产出进入背包，动作消耗从背包扣除）。
    /// 初始值由 Resources/Configs/SurvivalConfig 与 EconomyConfig 提供，继续游戏时由 SaveSystem 覆盖。</summary>
    public class PlayerStats : MonoBehaviour
    {
        public float hp;
        public float hpMax;
        public int coins;

        public List<ResourceItem> backpack = new List<ResourceItem>();
        public List<ResourceItem> baseInventory = new List<ResourceItem>();

        void Awake()
        {
            var survival = GameConfig.Survival;
            var economy = GameConfig.Economy;
            hpMax = survival.playerHpMax;
            hp = hpMax;
            coins = survival.playerStartCoins;

            backpack = BuildInitial(economy, true);
            baseInventory = BuildInitial(economy, false);
        }

        static List<ResourceItem> BuildInitial(EconomyConfig economy, bool backpackMode)
        {
            var list = new List<ResourceItem>();
            for (int i = 0; i < economy.resources.Count; i++)
            {
                var def = economy.resources[i];
                int amount = backpackMode ? def.startBackpack : def.startBase;
                list.Add(new ResourceItem(EconomyConfig.Key(def.type), def.displayName, amount, def.iconColor));
            }
            return list;
        }

        /// <summary>资源变更事件：参数为资源 key 与变化量（正=获得，负=消耗）。
        /// 仅通知表现层（如资源飘字），不参与任何数值逻辑。</summary>
        public event Action<string, int> ResourceChanged;

        public ResourceItem FindBackpackItem(string key)
        {
            for (int i = 0; i < backpack.Count; i++)
                if (backpack[i].key == key) return backpack[i];
            return null;
        }

        public void AddResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item == null) return;
            item.amount += count;
            if (count != 0) ResourceChanged?.Invoke(key, count);
        }

        public bool ConsumeResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item == null || item.amount < count) return false;
            item.amount -= count;
            if (count != 0) ResourceChanged?.Invoke(key, -count);
            return true;
        }
    }
}
