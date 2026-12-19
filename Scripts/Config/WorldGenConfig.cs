using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>一类资源节点的生成参数：单点储量与刷新时长。</summary>
    [Serializable]
    public class NodeTypeDef
    {
        public ResourceType type = ResourceType.Wood;
        [Tooltip("单点储量下限")] public int amountMin = 6;
        [Tooltip("单点储量上限")] public int amountMax = 9;
        [Tooltip("采尽后刷新所需游戏小时")] public float respawnGameHours = 6f;
        [Tooltip("采尽后是否隐藏视觉")] public bool hideWhenDepleted = true;
    }

    /// <summary>世界生成配置：地形尺寸、装饰密度与资源节点参数。资产：Resources/Configs/WorldGenConfig。
    /// 注意：改动地形尺寸/密度后需重新开始（新种子）才能完整生效。</summary>
    [CreateAssetMenu(fileName = "WorldGenConfig", menuName = "末日基地车/世界生成配置")]
    public class WorldGenConfig : ScriptableObject
    {
        [Header("地形尺寸")]
        [Tooltip("世界边长（米）")] public int worldSize = 1000;
        [Tooltip("高度图分辨率")] public int heightmapResolution = 257;
        [Tooltip("生态贴图分辨率")] public int alphamapResolution = 256;
        [Tooltip("地形最大高度")] public float maxTerrainHeight = 90f;
        [Tooltip("水面高度")] public float waterLevel = 9f;

        [Header("区块流式加载")]
        [Tooltip("开启：按区块流式加载/卸载（以基地车为中心，无限世界：不受 worldSize 边界限制）；关闭：整张世界一次性生成（全量模式，保留 worldSize 边界）")]
        public bool chunkStreaming = true;
        [Tooltip("流式无限模式软坐标上限（米）：基地车坐标绝对值超过该值时限制位置并输出警告日志（防浮点精度抖动，不卡死游戏）")]
        public float streamingSoftLimit = 20000f;
        [Tooltip("区块边长（米）")] public float chunkSize = 128f;
        [Tooltip("加载半径（区块数）：以基地车所在区块为中心，横纵距离 ≤ 该值的区块保持加载")]
        public int loadRadius = 2;
        [Tooltip("每次流式更新最多加载的区块数（防止一次性加载过多造成卡顿）")] public int maxChunkLoadsPerUpdate = 2;
        [Tooltip("流式更新间隔（秒）")] public float chunkUpdateInterval = 0.25f;
        [Tooltip("区块高度图分辨率（2^n+1；与 chunkSize 配合决定采样间距，同时作为高度采样网格）")]
        public int chunkHeightmapResolution = 33;
        [Tooltip("区块生态贴图分辨率（2 的幂）")] public int chunkAlphamapResolution = 32;

        [Header("生成密度")]
        [Tooltip("树/岩石投放尝试次数")] public int decorAttempts = 2600;
        [Tooltip("树数量上限")] public int maxTrees = 520;
        [Tooltip("岩石数量上限")] public int maxRocks = 190;
        [Tooltip("废墟建筑数量上限")] public int maxBuildings = 60;
        [Tooltip("浆果丛/燃料桶投放尝试次数")] public int propAttempts = 2000;
        [Tooltip("浆果丛数量上限")] public int maxBerryBushes = 130;
        [Tooltip("燃料桶数量上限")] public int maxFuelBarrels = 90;

        [Header("资源节点参数")]
        public List<NodeTypeDef> nodeTypes = new List<NodeTypeDef>
        {
            new NodeTypeDef { type = ResourceType.Wood,     amountMin = 6,  amountMax = 9,  respawnGameHours = 6f,  hideWhenDepleted = true },
            new NodeTypeDef { type = ResourceType.Stone,    amountMin = 4,  amountMax = 7,  respawnGameHours = 8f,  hideWhenDepleted = false },
            new NodeTypeDef { type = ResourceType.Steel,    amountMin = 10, amountMax = 17, respawnGameHours = 12f, hideWhenDepleted = false },
            new NodeTypeDef { type = ResourceType.Food,     amountMin = 2,  amountMax = 4,  respawnGameHours = 4f,  hideWhenDepleted = true },
            new NodeTypeDef { type = ResourceType.Fuel,     amountMin = 3,  amountMax = 5,  respawnGameHours = 8f,  hideWhenDepleted = true },
            new NodeTypeDef { type = ResourceType.Medicine, amountMin = 2,  amountMax = 3,  respawnGameHours = 10f, hideWhenDepleted = true },
        };

        public NodeTypeDef GetNodeDef(ResourceType t)
        {
            for (int i = 0; i < nodeTypes.Count; i++)
                if (nodeTypes[i].type == t) return nodeTypes[i];
            return null;
        }
    }
}
