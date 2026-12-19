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

        [Header("分段视觉（可选，如树：树冠/树干/树墩）")]
        [Tooltip("首次采集后隐藏（如树冠）")] public GameObject canopyVisual;
        [Tooltip("采尽后隐藏（如树干），其下的树墩保留")] public GameObject trunkVisual;

        /// <summary>对应碰撞障碍句柄：采尽且视觉消失时自动禁用，避免"看不见还挡路"。</summary>
        [HideInInspector] public WorldObstacles.Obstacle obstacle;

        /// <summary>区块流式加载：节点稳定标识（区块坐标 + 区块内序号），用于玩家修改记录（已采集资源）。
        /// 同一世界种子 / 同一区块重新生成时保持一致；整图模式为空。</summary>
        [HideInInspector] public string recordId;

        int initialAmount = 8;
        float respawnTimerHours;
        bool visualsHidden;

        /// <summary>是否使用分段视觉（树）。分段时空采切到树干隐藏、树墩保留。</summary>
        bool Staged => canopyVisual != null || trunkVisual != null;

        public bool Available => amount > 0;

        public int InitialAmount => initialAmount;
        public float RespawnGameHours => respawnGameHours;
        public float RespawnTimerHours => respawnTimerHours;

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
                WorldModifications.OnNodeRespawned(this);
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
            else
            {
                ApplyStages();   // 还有剩余：第一次采集后砍掉树冠
            }
            WorldModifications.OnNodeChanged(this);
            return got;
        }

        /// <summary>区块重新加载后按玩家修改记录修正状态：
        /// restoredAmount &gt; 0 恢复剩余量（分段视觉按剩余量刷新）；== 0 恢复采尽状态并继续刷新倒计时。</summary>
        public void RestoreFromRecord(int restoredAmount, float elapsedRespawnHours)
        {
            amount = Mathf.Max(0, restoredAmount);
            if (amount > 0)
            {
                respawnTimerHours = 0f;
                SetVisualsHidden(false);
            }
            else
            {
                respawnTimerHours = Mathf.Max(0f, elapsedRespawnHours);
                if (hideWhenDepleted) SetVisualsHidden(true);
                else { ApplyStages(); RefreshObstacle(); }
            }
        }

        void SetVisualsHidden(bool hidden)
        {
            visualsHidden = hidden;

            if (Staged)
            {
                // 分段视觉（树）：不整体隐藏，按阶段处理，树墩保留
                ApplyStages();
                return;
            }

            var renderers = GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].enabled = !hidden;

            // 视觉消失后同步关闭碰撞，避免"看不见仍挡路"
            RefreshObstacle();
        }

        /// <summary>采尽后是否仍保留实体碰撞（岩石/建筑保留外观 → 保留碰撞）。</summary>
        bool SolidByAmount => Staged ? amount > 0 : (amount > 0 || !hideWhenDepleted);

        /// <summary>按当前状态刷新碰撞开关（采尽 / 被距离剔除时关闭）。</summary>
        void RefreshObstacle()
        {
            if (obstacle != null) obstacle.Enabled = gameObject.activeSelf && SolidByAmount;
        }

        /// <summary>距离剔除：远处整体隐藏（同时关闭碰撞，避免隐形墙）。</summary>
        public void SetCulled(bool culled)
        {
            if (gameObject.activeSelf == !culled) return;
            gameObject.SetActive(!culled);
            RefreshObstacle();
        }

        /// <summary>创建后调用一次：按初始数量刷新分段视觉（树默认满量显示树冠）。</summary>
        public void ApplyInitialStages()
        {
            if (Staged) ApplyStages();
        }

        /// <summary>按剩余量刷新分段视觉：满量显示树冠，非满量砍掉树冠，采尽砍掉树干；同步碰撞开关。</summary>
        void ApplyStages()
        {
            bool depleted = amount <= 0;

            if (canopyVisual != null) canopyVisual.SetActive(!depleted && amount >= initialAmount);
            if (trunkVisual != null) trunkVisual.SetActive(!depleted);

            // 树被采光后只剩矮树墩，不再阻挡通行（但仍需考虑是否被距离剔除）
            RefreshObstacle();
        }
    }
}
