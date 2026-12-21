using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 烘焙好的碰撞轮廓（模型 XZ 平面凸包 + 最小外接圆），由编辑器工具
    /// `Tools/末日基地车/碰撞体/`（CollisionFootprintBaker）生成，存放在 Resources/Collision/&lt;模型名&gt;.asset。
    /// 运行时 TerrainGenerator 优先用它作为障碍圆半径（比包围盒估算贴合：覆盖轮廓四角、过滤微小面片），
    /// 缺失时回退到按模型根旋转校正的包围盒估算。
    /// </summary>
    public class CollisionFootprint : ScriptableObject
    {
        public string sourceModel;
        public int sourceTriangles;   // 源网格三角形数
        public int usedTriangles;     // 过滤微小面片后参与轮廓计算的三角形数
        public Vector2 circleCenter;  // 最小外接圆圆心（模型本地 XZ，未缩放）
        public float circleRadius;    // 最小外接圆半径（模型本地，未缩放）
        public Vector2[] hull;        // XZ 平面凸包顶点（模型本地，未缩放；Gizmos 调试校验用）
    }

    /// <summary>碰撞轮廓注册表：按模型名从 Resources/Collision/ 加载并缓存。</summary>
    public static class CollisionFootprints
    {
        static readonly Dictionary<string, CollisionFootprint> cache = new Dictionary<string, CollisionFootprint>();
        static readonly HashSet<string> missing = new HashSet<string>();

        public static void ClearCache()
        {
            cache.Clear();
            missing.Clear();
        }

        /// <summary>按模型（FBX / Prefab 实例或资源）查找烘焙轮廓。</summary>
        public static bool TryGet(GameObject model, out CollisionFootprint fp)
        {
            fp = null;
            if (model == null) return false;
            string key = model.name;
            if (cache.TryGetValue(key, out fp) && fp != null) return true;
            if (missing.Contains(key)) return false;
            fp = Resources.Load<CollisionFootprint>("Collision/" + key);
            if (fp == null)
            {
                missing.Add(key);
                return false;
            }
            cache[key] = fp;
            return true;
        }

        /// <summary>
        /// 回退估算：把模型根旋转（如 (270,0,0) 等轴向转换）应用到网格包围盒，
        /// 取其在 XZ 平面上的半对角长（覆盖四角）。无轮廓资产时使用。
        /// </summary>
        public static float EstimateRadiusFromBounds(GameObject model)
        {
            if (model == null) return 0.5f;
            var mf = model.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return 0.5f;

            Bounds b = mf.sharedMesh.bounds;
            // 模型根 → 网格的变换（取模型根朝向：模型资源上 localToWorld 相对自身根）
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 w = m.MultiplyPoint3x4(c);
                min = Vector3.Min(min, w);
                max = Vector3.Max(max, w);
            }
            float hx = (max.x - min.x) * 0.5f;
            float hz = (max.z - min.z) * 0.5f;
            return Mathf.Max(0.05f, Mathf.Sqrt(hx * hx + hz * hz));
        }
    }
}
