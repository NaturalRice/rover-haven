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

        /// <summary>背包内每种物品的数量上限（EconomyConfig.backpackItemCapacity）。</summary>
        public int BackpackCapacity => Mathf.Max(1, GameConfig.Economy.backpackItemCapacity);
        /// <summary>基地库存内每种物品的数量上限（EconomyConfig.baseItemCapacity）。</summary>
        public int BaseCapacity => Mathf.Max(1, GameConfig.Economy.baseItemCapacity);

        public ResourceItem FindBackpackItem(string key)
        {
            for (int i = 0; i < backpack.Count; i++)
                if (backpack[i].key == key) return backpack[i];
            return null;
        }

        public ResourceItem FindBaseItem(string key)
        {
            for (int i = 0; i < baseInventory.Count; i++)
                if (baseInventory[i].key == key) return baseInventory[i];
            return null;
        }

        /// <summary>背包 + 基地库存的该资源总量。</summary>
        public int TotalResource(string key)
        {
            var b = FindBackpackItem(key);
            var s = FindBaseItem(key);
            return (b != null ? b.amount : 0) + (s != null ? s.amount : 0);
        }

        /// <summary>采集/掉落等产出进入背包（受背包容量上限约束，不会超过上限）。</summary>
        public void AddResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item == null) return;
            int before = item.amount;
            item.amount = Mathf.Clamp(item.amount + count, 0, BackpackCapacity);
            int delta = item.amount - before;
            if (delta != 0) ResourceChanged?.Invoke(key, delta);
        }

        /// <summary>把资源加入基地库存（合成产出等），受基地库存容量上限约束。</summary>
        public void AddToBase(string key, int count)
        {
            var item = FindBaseItem(key);
            if (item == null) return;
            int before = item.amount;
            item.amount = Mathf.Clamp(item.amount + count, 0, BaseCapacity);
            int delta = item.amount - before;
            if (delta != 0) ResourceChanged?.Invoke(key, delta);
        }

        /// <summary>从背包扣除（原有逻辑，下车步行只能使用背包物品）。</summary>
        public bool ConsumeResource(string key, int count)
        {
            var item = FindBackpackItem(key);
            if (item == null || item.amount < count) return false;
            item.amount -= count;
            if (count != 0) ResourceChanged?.Invoke(key, -count);
            return true;
        }

        /// <summary>统一消耗：先扣背包、不足再扣基地库存（上车状态下的物品使用 / 合成耗材 / 升级费用）。</summary>
        public bool ConsumeResourceAnywhere(string key, int count)
        {
            if (count <= 0) return true;
            if (TotalResource(key) < count) return false;
            int fromBackpack = Mathf.Min(count, FindBackpackItem(key)?.amount ?? 0);
            if (fromBackpack > 0) ConsumeResource(key, fromBackpack);
            int rest = count - fromBackpack;
            if (rest > 0)
            {
                var b = FindBaseItem(key);
                if (b != null)
                {
                    b.amount -= rest;
                    ResourceChanged?.Invoke(key, -rest);
                }
            }
            return true;
        }

        // ---- 背包 ↔ 基地库存 转移（单次 1 个；校验数量与容量，不产生负数/不超过上限） ----

        /// <summary>背包 → 基地库存 转移 1 个。背包为空或基地该物品已满则失败。</summary>
        public bool TransferBackpackToBase(string key)
        {
            var src = FindBackpackItem(key);
            var dst = FindBaseItem(key);
            if (src == null || dst == null || src.amount <= 0) return false;
            if (dst.amount >= BaseCapacity) return false;
            src.amount -= 1;
            dst.amount += 1;
            return true;
        }

        /// <summary>基地库存 → 背包 转移 1 个。基地为空或背包该物品已满则失败。</summary>
        public bool TransferBaseToBackpack(string key)
        {
            var src = FindBaseItem(key);
            var dst = FindBackpackItem(key);
            if (src == null || dst == null || src.amount <= 0) return false;
            if (dst.amount >= BackpackCapacity) return false;
            src.amount -= 1;
            dst.amount += 1;
            return true;
        }
    }
}
