using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 碰撞外形 Gizmos 调试绘制（挂在场景对象上，Scene 视图可见；仅编辑器可视化，不影响运行逻辑）：
    /// - 世界障碍圆（WorldObstacles：绿色 = 启用 / 灰色 = 已禁用）
    /// - 载具碰撞圆（VehicleConfig.vehicleRadius，青色）
    /// - 怪物碰撞圆（MonsterConfig.monsterRadius，橙色）
    /// - 投射物命中球（CombatConfig.projectileHitRadius，黄色）
    /// 用于校验碰撞外形贴合度；可在 Inspector 中逐项关闭。
    /// </summary>
    public class CollisionDebugGizmos : MonoBehaviour
    {
        [Header("绘制开关")]
        public bool drawObstacles = true;
        public bool drawVehicle = true;
        public bool drawMonsters = true;
        public bool drawProjectiles = true;
        [Tooltip("仅在选中本对象时绘制（避免场景视图过于拥挤）")]
        public bool onlyWhenSelected;

        [Header("颜色")]
        public Color obstacleColor = new Color(0.2f, 1f, 0.4f, 0.85f);
        public Color obstacleDisabledColor = new Color(0.6f, 0.6f, 0.6f, 0.35f);
        public Color vehicleColor = new Color(0.2f, 0.85f, 1f, 0.9f);
        public Color monsterColor = new Color(1f, 0.6f, 0.15f, 0.9f);
        public Color projectileColor = new Color(1f, 0.9f, 0.2f, 0.8f);

        /// <summary>在 XZ 平面画圆（世界坐标）。</summary>
        public static void DrawCircle(Vector3 center, float radius, Color color, int segments = 32)
        {
            Gizmos.color = color;
            Vector3 prev = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }

        void OnDrawGizmosSelected()
        {
            if (onlyWhenSelected) DrawAll();
        }

        void OnDrawGizmos()
        {
            if (!onlyWhenSelected) DrawAll();
        }

        void DrawAll()
        {
            if (drawObstacles)
            {
                var obs = WorldObstacles.All;
                for (int i = 0; i < obs.Count; i++)
                {
                    var o = obs[i];
                    if (o == null) continue;
                    var pos = new Vector3(o.Pos.x, 0f, o.Pos.y);
                    DrawCircle(pos, o.Radius, o.Enabled ? obstacleColor : obstacleDisabledColor);
                }
            }

            var gm = GameManager.Instance;
            if (drawVehicle && gm != null && gm.Vehicle != null)
            {
                DrawCircle(gm.Vehicle.transform.position, GameConfig.Vehicle.vehicleRadius, vehicleColor);
            }

            if (drawMonsters)
            {
                var monsters = MonsterManager.Alive;
                for (int i = 0; i < monsters.Count; i++)
                {
                    var m = monsters[i];
                    if (m == null || m.IsDead) continue;
                    DrawCircle(m.transform.position, GameConfig.Monsters.monsterRadius, monsterColor);
                }
            }

            if (drawProjectiles)
            {
                var projs = FindObjectsOfType<Projectile>();
                float hitR = GameConfig.Combat.projectileHitRadius;
                for (int i = 0; i < projs.Length; i++)
                {
                    if (projs[i] == null) continue;
                    DrawCircle(projs[i].transform.position, hitR, projectileColor);
                }
            }
        }
    }
}
