using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    public enum ResourceType { None, Wood, Stone, Steel, Food, Water, Fuel, Medicine }

    /// <summary>
    /// 可采集资源节点：挂在树木/岩石/废墟建筑/浆果丛/燃料桶/医疗箱等灰盒物上。
    /// 采尽后按设定隐藏视觉，经过若干游戏小时后按规则刷新（对应"每处场景按规律刷新资源"）。
    /// </summary>
    public class ResourceNode : MonoBehaviour
    {
        static readonly List<ResourceNode> all = new List<ResourceNode>();
        public static IReadOnlyList<ResourceNode> All => all;

        public ResourceType type = ResourceType.Wood;
        public int amount = 8;
        public float respawnGameHours = 6f;   // 采尽后刷新所需游戏小时
        public bool hideWhenDepleted = true;  // 树/丛/桶采尽后隐藏；岩石/建筑保留但不再产出直到刷新
        public float extraGatherRange = 0f;  // 大型障碍（如废墟建筑）需在障碍半径外仍可采集

        int initialAmount = 8;
        float respawnTimerHours;
        bool visualsHidden;

        public bool Available => amount > 0;

        public string ResourceKey
        {
            get
            {
                switch (type)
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
        }

        public string TypeDisplayName
        {
            get
            {
                switch (type)
                {
                    case ResourceType.Wood: return "木材";
                    case ResourceType.Stone: return "石材";
                    case ResourceType.Steel: return "钢材";
                    case ResourceType.Food: return "食物";
                    case ResourceType.Water: return "水";
                    case ResourceType.Fuel: return "燃料";
                    case ResourceType.Medicine: return "药品";
                    default: return "资源";
                }
            }
        }

        void OnEnable() => all.Add(this);

        void OnDisable() => all.Remove(this);

        /// <summary>由地形生成器在创建后调用，初始化类型/数量/刷新参数。</summary>
        public void Init(ResourceType nodeType, int nodeAmount, float respawnHours, bool hideWhenEmpty, float extraRange = 0f)
        {
            type = nodeType;
            amount = nodeAmount;
            initialAmount = nodeAmount;
            respawnGameHours = respawnHours;
            hideWhenDepleted = hideWhenEmpty;
            extraGatherRange = extraRange;
        }

        void Update()
        {
            if (amount > 0 || respawnGameHours <= 0f) return;

            var clock = TimeSystem.Instance;
            if (clock == null) return;

            respawnTimerHours += Time.deltaTime * (TimeSystem.GameMinutesPerRealSecond / 60f) * clock.DebugTimeScale;
            if (respawnTimerHours >= respawnGameHours)
            {
                respawnTimerHours = 0f;
                amount = initialAmount;
                SetVisualsHidden(false);
            }
        }

        /// <summary>尝试采集，返回实际采到的数量。</summary>
        public int TryGather(int request)
        {
            int got = Mathf.Min(request, amount);
            amount -= got;
            if (amount <= 0)
            {
                respawnTimerHours = 0f;
                if (hideWhenDepleted) SetVisualsHidden(true);
            }
            return got;
        }

        void SetVisualsHidden(bool hidden)
        {
            visualsHidden = hidden;
            var renderers = GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].enabled = !hidden;
        }
    }
}
