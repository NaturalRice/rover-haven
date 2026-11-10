using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 世界障碍注册表（阶段1：2D圆形推挤碰撞，供车辆与后续步行阶段使用）。
    /// </summary>
    public static class WorldObstacles
    {
        public struct Obstacle
        {
            public Vector2 Pos;
            public float Radius;
        }

        static readonly List<Obstacle> list = new List<Obstacle>();

        public static IReadOnlyList<Obstacle> All => list;

        public static void Clear() => list.Clear();

        public static void Register(Vector3 worldPos, float radius)
        {
            list.Add(new Obstacle { Pos = new Vector2(worldPos.x, worldPos.z), Radius = radius });
        }

        /// <summary>将世界位置推出障碍圆；返回是否发生碰撞。</summary>
        public static bool PushOut(ref Vector3 pos, float selfRadius)
        {
            bool hit = false;
            Vector2 p = new Vector2(pos.x, pos.z);
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i];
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
