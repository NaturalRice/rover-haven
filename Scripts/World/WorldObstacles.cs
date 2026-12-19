using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 世界障碍注册表（2D圆形推挤碰撞，供车辆与步行角色使用）。
    /// 障碍是"引用类型 + Enabled 开关"：资源采尽后可由资源节点把对应障碍关掉，
    /// 避免"物体已消失但仍阻挡玩家"的问题（Register 返回句柄，调用方持有并控制 Enabled）。
    /// </summary>
    public static class WorldObstacles
    {
        public class Obstacle
        {
            public Vector2 Pos;
            public float Radius;
            /// <summary>false = 不再参与推挤（物体已消失/被采尽）。</summary>
            public bool Enabled = true;
        }

        static readonly List<Obstacle> list = new List<Obstacle>();

        public static IReadOnlyList<Obstacle> All => list;

        public static void Clear() => list.Clear();

        /// <summary>注册障碍，返回句柄（可随时切换 Enabled 或交给资源节点管理）。</summary>
        public static Obstacle Register(Vector3 worldPos, float radius)
        {
            var o = new Obstacle { Pos = new Vector2(worldPos.x, worldPos.z), Radius = radius, Enabled = true };
            list.Add(o);
            return o;
        }

        /// <summary>注销障碍（区块卸载时调用，避免障碍表残留已销毁区块的碰撞）。</summary>
        public static void Unregister(Obstacle o)
        {
            if (o != null) list.Remove(o);
        }

        /// <summary>将世界位置推出障碍圆；返回是否发生碰撞。</summary>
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
    }
}
