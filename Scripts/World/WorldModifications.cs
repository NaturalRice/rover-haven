using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>已采集资源的持久记录：节点稳定 id → 剩余储量 / 采尽时刻。</summary>
    [Serializable]
    public class HarvestRecord
    {
        public string id;             // 节点稳定标识（区块坐标 + 区块内序号）
        public int amount;            // 剩余储量（<=0 表示已采尽）
        public float depletedAtHour;  // 采尽时的累计游戏小时（区块重新加载后继续算刷新倒计时）
    }

    /// <summary>玩家手动放置物体的持久记录。</summary>
    [Serializable]
    public class PlacedObjectRecord
    {
        public string kind;           // 类型标识（由放置系统约定）
        public float x, y, z;
        public float yaw;
        public float scale = 1f;
    }

    /// <summary>
    /// 世界修改记录（单独保存，不随区块卸载丢失）：
    /// - 已采集资源：区块加载生成节点后按记录修正（剩余量 / 采尽隐藏 / 刷新倒计时），避免刚采完回头又刷新；
    /// - 玩家手动放置物体：区块加载时经 placedSpawner 重新实例化。
    /// 由 SaveSystem 写入存档（harvest / placed 两个列表）；TerrainGenerator.Generate 生成新世界时清空。
    /// </summary>
    public static class WorldModifications
    {
        static readonly Dictionary<string, HarvestRecord> harvest = new Dictionary<string, HarvestRecord>();
        static readonly List<PlacedObjectRecord> placed = new List<PlacedObjectRecord>();

        /// <summary>玩家放置物体的实例化回调：区块加载时对落在该区块内的记录调用；未注册时不生成物体。</summary>
        public static Func<PlacedObjectRecord, GameObject> placedSpawner;

        public static int HarvestCount => harvest.Count;
        public static int PlacedCount => placed.Count;
        public static IReadOnlyList<PlacedObjectRecord> Placed => placed;

        public static void Clear()
        {
            harvest.Clear();
            placed.Clear();
        }

        static float NowHours => TimeSystem.Instance != null ? TimeSystem.Instance.TotalGameHours : 0f;

        /// <summary>资源节点储量变化（采集/采尽）后调用：写入或更新记录。</summary>
        public static void OnNodeChanged(ResourceNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.recordId)) return;
            if (node.amount >= node.InitialAmount && node.amount > 0)
            {
                harvest.Remove(node.recordId);   // 满量：无需记录
                return;
            }
            harvest[node.recordId] = new HarvestRecord
            {
                id = node.recordId,
                amount = node.amount,
                depletedAtHour = node.amount <= 0 ? NowHours : 0f,
            };
        }

        /// <summary>资源节点按游戏时间刷新回满量后调用：清除记录。</summary>
        public static void OnNodeRespawned(ResourceNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.recordId)) return;
            harvest.Remove(node.recordId);
        }

        /// <summary>区块加载生成节点后调用：按记录修正节点状态（剩余量 / 采尽 / 刷新倒计时）。</summary>
        public static void ApplyToNode(ResourceNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.recordId)) return;
            if (!harvest.TryGetValue(node.recordId, out var rec)) return;

            if (rec.amount <= 0)
            {
                float elapsed = Mathf.Max(0f, NowHours - rec.depletedAtHour);
                if (node.RespawnGameHours > 0f && elapsed >= node.RespawnGameHours)
                {
                    harvest.Remove(node.recordId);   // 已到刷新时间：按全新生成
                    return;
                }
                node.RestoreFromRecord(0, elapsed);
            }
            else
            {
                node.RestoreFromRecord(rec.amount, 0f);
            }
        }

        /// <summary>记录一个玩家手动放置的物体。</summary>
        public static PlacedObjectRecord AddPlaced(string kind, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var rec = new PlacedObjectRecord { kind = kind, x = pos.x, y = pos.y, z = pos.z, yaw = yaw, scale = scale };
            placed.Add(rec);
            return rec;
        }

        public static bool RemovePlaced(PlacedObjectRecord rec)
        {
            return rec != null && placed.Remove(rec);
        }

        /// <summary>对落在指定世界矩形内的放置记录执行回调（区块加载用）。</summary>
        public static void ForEachPlacedInRect(float x0, float z0, float x1, float z1, Action<PlacedObjectRecord> action)
        {
            if (action == null) return;
            for (int i = 0; i < placed.Count; i++)
            {
                var r = placed[i];
                if (r.x >= x0 && r.x < x1 && r.z >= z0 && r.z < z1) action(r);
            }
        }

        // ---- 存档读写 ----

        public static List<HarvestRecord> ExportHarvest() => new List<HarvestRecord>(harvest.Values);

        public static List<PlacedObjectRecord> ExportPlaced() => new List<PlacedObjectRecord>(placed);

        public static void Import(List<HarvestRecord> h, List<PlacedObjectRecord> p)
        {
            harvest.Clear();
            if (h != null)
                foreach (var r in h)
                    if (r != null && !string.IsNullOrEmpty(r.id)) harvest[r.id] = r;
            placed.Clear();
            if (p != null)
                foreach (var r in p)
                    if (r != null) placed.Add(r);
        }
    }
}
