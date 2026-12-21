using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 世界障碍注册表（2D圆形推挤碰撞，供车辆与步行角色使用）。
    /// 障碍是"引用类型 + Enabled 开关"：资源采尽后可由资源节点把对应障碍关掉，
    /// 避免"物体已消失但仍阻挡玩家"的问题（Register 返回句柄，调用方持有并控制 Enabled）。
    /// 每个障碍带高度信息与"低矮可越过"标记（环境静态小物件：低矮石块/小杂物）：
    /// - 车辆越野探测：LowObstacle 且 Height ≤ maxStepHeight 的障碍可碾过，其余为实体阻挡；
    /// - 步行：玩家脚部达到/高于低矮障碍顶面（跳上去）时不再横向阻挡，可站立其顶面。
    /// </summary>
    public static class WorldObstacles
    {
        public class Obstacle
        {
            public Vector2 Pos;
            public float Radius;
            /// <summary>false = 不再参与推挤（物体已消失/被采尽）。</summary>
            public bool Enabled = true;
            /// <summary>障碍物高度（米，相对底面）；≤0 视为未知（按高障碍处理）。</summary>
            public float Height;
            /// <summary>低矮环境静态小物件标记：车辆越野探测可识别（Height ≤ maxStepHeight 时可碾过）。</summary>
            public bool LowObstacle;
            /// <summary>障碍物顶面世界高度（底面高度 + Height），用于玩家跳上/站立低矮石块。</summary>
            public float TopY;
        }

        static readonly List<Obstacle> list = new List<Obstacle>();

        public static IReadOnlyList<Obstacle> All => list;

        public static void Clear() => list.Clear();

        /// <summary>注册障碍，返回句柄（可随时切换 Enabled 或交给资源节点管理）。
        /// worldPos.y 传障碍底面世界高度（地面高度）；height 为障碍高度（米）；lowObstacle 标记为低矮环境小物件。</summary>
        public static Obstacle Register(Vector3 worldPos, float radius, float height = 0f, bool lowObstacle = false)
        {
            var o = new Obstacle
            {
                Pos = new Vector2(worldPos.x, worldPos.z),
                Radius = radius,
                Enabled = true,
                Height = height,
                LowObstacle = lowObstacle,
                TopY = worldPos.y + Mathf.Max(0f, height),
            };
            list.Add(o);
            return o;
        }

        /// <summary>注销障碍（区块卸载时调用，避免障碍表残留已销毁区块的碰撞）。</summary>
        public static void Unregister(Obstacle o)
        {
            if (o != null) list.Remove(o);
        }

        /// <summary>将世界位置推出障碍圆；返回是否发生碰撞（原行为：全部障碍都阻挡，供怪物等使用）。</summary>
        public static bool PushOut(ref Vector3 pos, float selfRadius)
        {
            bool hit = false;
            Vector2 p = new Vector2(pos.x, pos.z);
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
                if (!o.Enabled) continue;          // 已消失的物体不再阻挡
                Vector2 d = p - o.Pos;
                float r = o.Radius + selfRadius;
                float d2 = d.sqrMagnitude;
                if (d2 < r * r)
                {
                    if (d2 > 1e-6f)
                    {
                        float dist = Mathf.Sqrt(d2);
                        p = o.Pos + d * (r / dist);
                    }
                    else
                    {
                        p = o.Pos + Vector2.right * r;
                    }
                    hit = true;
                }
            }
            pos.x = p.x;
            pos.z = p.y;
            return hit;
        }

        /// <summary>车辆越野推挤：低矮障碍（LowObstacle 且 Height ≤ maxStepHeight）视为可碾过、不阻挡；
        /// 其余为实体障碍照常推出。返回 true 表示被实体障碍阻挡（应原地刹停）。</summary>
        public static bool PushOutVehicle(ref Vector3 pos, float selfRadius, float maxStepHeight)
        {
            bool hit = false;
            Vector2 p = new Vector2(pos.x, pos.z);
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
                if (!o.Enabled) continue;
                if (o.LowObstacle && o.Height > 0f && o.Height <= maxStepHeight) continue;   // 低矮障碍：可碾过
                Vector2 d = p - o.Pos;
                float r = o.Radius + selfRadius;
                float d2 = d.sqrMagnitude;
                if (d2 < r * r)
                {
                    if (d2 > 1e-6f)
                    {
                        float dist = Mathf.Sqrt(d2);
                        p = o.Pos + d * (r / dist);
                    }
                    else
                    {
                        p = o.Pos + Vector2.right * r;
                    }
                    hit = true;
                }
            }
            pos.x = p.x;
            pos.z = p.y;
            return hit;
        }

        /// <summary>步行推挤：低矮障碍当玩家脚部高度达到/高于其顶面（站上/跳上）时不再横向阻挡。</summary>
        public static bool PushOutOnFoot(ref Vector3 pos, float selfRadius, float feetY)
        {
            bool hit = false;
            Vector2 p = new Vector2(pos.x, pos.z);
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
                if (!o.Enabled) continue;
                if (o.LowObstacle && o.TopY > 0f && feetY >= o.TopY - 0.05f) continue;   // 已站上顶面：不横向阻挡
                Vector2 d = p - o.Pos;
                float r = o.Radius + selfRadius;
                float d2 = d.sqrMagnitude;
                if (d2 < r * r)
                {
                    if (d2 > 1e-6f)
                    {
                        float dist = Mathf.Sqrt(d2);
                        p = o.Pos + d * (r / dist);
                    }
                    else
                    {
                        p = o.Pos + Vector2.right * r;
                    }
                    hit = true;
                }
            }
            pos.x = p.x;
            pos.z = p.y;
            return hit;
        }

        /// <summary>车辆姿态/抬高探针：查询 (x,z) 处可通行低矮障碍（LowObstacle 且 0 &lt; Height ≤ maxStepHeight）的顶面高度；
        /// 无则返回 -Infinity。用于车头/车尾姿态探针与跨越低矮障碍时的抬高。</summary>
        public static float PassableLowObstacleTopAt(float x, float z, float maxStepHeight, float margin = 0.15f)
        {
            float top = float.NegativeInfinity;
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
                if (o == null || !o.Enabled || !o.LowObstacle) continue;
                if (o.Height <= 0f || o.Height > maxStepHeight) continue;
                float dx = x - o.Pos.x, dz = z - o.Pos.y;
                float r = o.Radius + margin;
                if (dx * dx + dz * dz > r * r) continue;
                if (o.TopY > top) top = o.TopY;
            }
            return top;
        }

        /// <summary>查询 (x,z) 处可站立的低矮障碍顶面高度（脚部高度 feetY 需不低于顶面 - stepUpTolerance）；无则返回 -Infinity。</summary>
        public static float LowObstacleTopAt(float x, float z, float feetY, float margin = 0.25f, float stepUpTolerance = 0.2f)
        {
            float top = float.NegativeInfinity;
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
                if (o == null || !o.Enabled || !o.LowObstacle || o.TopY <= 0f) continue;
                float dx = x - o.Pos.x, dz = z - o.Pos.y;
                float r = o.Radius + margin;
                if (dx * dx + dz * dz > r * r) continue;
                if (feetY >= o.TopY - stepUpTolerance && o.TopY > top) top = o.TopY;
            }
            return top;
        }
    }
}
