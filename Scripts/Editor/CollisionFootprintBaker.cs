using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using RoverHaven;

namespace RoverHaven.EditorTools
{
    /// <summary>
    /// 碰撞轮廓烘焙工具（菜单 Tools/末日基地车/碰撞体/）：
    /// - 读取模型的渲染网格，变换到模型根朝向的 XZ 平面（Y 上，自动抵消 (270,0,0) 等根旋转）
    /// - 过滤微小面片（投影面积 < 轮廓包围盒面积 × TinyTriangleAreaRatio 的三角形丢弃）
    /// - 顶点按 WeldEpsilon 焊接去重 → Andrew 单调链求 2D 凸包 → 最小外接圆（圆心 + 半径）
    /// - 结果存为 Resources/Collision/&lt;模型名&gt;.asset，运行时 TerrainGenerator 用它作为障碍圆半径（贴合轮廓四角）
    /// </summary>
    public static class CollisionFootprintBaker
    {
        public const float TinyTriangleAreaRatio = 0.0001f;   // 相对 XZ 包围盒面积的微小面片过滤阈值（过滤碎面/毛刺，保留细长腿等有效几何）
        public const float WeldEpsilon = 0.001f;              // 顶点焊接精度（米）

        const string OutputDir = "Assets/Resources/Collision";

        [MenuItem("Tools/末日基地车/碰撞体/烘焙选中模型碰撞轮廓")]
        static void BakeSelected()
        {
            var objs = Selection.objects;
            if (objs == null || objs.Length == 0) { Debug.LogWarning("[CollisionFootprintBaker] 请先在 Project 窗口选中模型（FBX/Prefab）"); return; }
            int n = 0;
            foreach (var o in objs)
            {
                var go = o as GameObject;
                if (go == null) continue;
                string path = AssetDatabase.GetAssetPath(go);
                if (string.IsNullOrEmpty(path)) continue;
                if (BakeAsset(go, out string report)) n++;
                Debug.Log("[CollisionFootprintBaker] " + Path.GetFileName(path) + " → " + report);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CollisionFootprintBaker] 完成：{n} 个模型");
        }

        [MenuItem("Tools/末日基地车/碰撞体/烘焙全部模型碰撞轮廓")]
        static void BakeAll()
        {
            var guids = AssetDatabase.FindAssets("", new[] { "Assets/Art/Models" });
            int n = 0, skip = 0;
            var sb = new StringBuilder();
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith(".fbx") && !path.EndsWith(".prefab")) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null || go.GetComponentInChildren<MeshFilter>(true) == null) { skip++; continue; }
                if (BakeAsset(go, out string report)) { n++; sb.AppendLine(Path.GetFileName(path) + " : " + report); }
                else skip++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CollisionFootprintBaker] 全部模型烘焙完成：成功 {n}，跳过 {skip}\n{sb}");
        }

        [MenuItem("Tools/末日基地车/碰撞体/校验场景碰撞配置（CollisionProfile）")]
        static void ValidateProfiles()
        {
            var profiles = UnityEngine.Object.FindObjectsOfType<CollisionProfile>(true);
            int bad = 0;
            foreach (var p in profiles)
            {
                if (!p.Validate(out string err))
                {
                    bad++;
                    Debug.LogWarning($"[CollisionProfile] {p.name}: {err}", p);
                }
            }
            Debug.Log($"[CollisionFootprintBaker] 校验完成：{profiles.Length} 个 CollisionProfile，{bad} 个不合规");
        }

        // ---- 烘焙核心 ----

        public static bool BakeAsset(GameObject modelAsset, out string report)
        {
            report = "";
            var filters = modelAsset.GetComponentsInChildren<MeshFilter>(true);
            if (filters == null || filters.Length == 0) { report = "无 MeshFilter/Mesh"; return false; }

            // 1) 先收集所有分件（多部件模型：怪物/载具/玩家/树等）的顶点，变换到模型根朝向空间（Y 上）
            var parts = new List<(Vector3[] world, int[] tris)>();
            int sourceTris = 0;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int totalVerts = 0;
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                var verts = mesh.vertices;
                var tris = mesh.triangles;
                if (tris.Length < 3) continue;

                // 顶点变换到模型根朝向空间：抵消根旋转（如 (270,0,0) 轴向转换）
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                var world = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    world[i] = m.MultiplyPoint3x4(verts[i]);
                    minX = Mathf.Min(minX, world[i].x); maxX = Mathf.Max(maxX, world[i].x);
                    minZ = Mathf.Min(minZ, world[i].z); maxZ = Mathf.Max(maxZ, world[i].z);
                }
                parts.Add((world, tris));
                sourceTris += tris.Length / 3;
                totalVerts += verts.Length;
            }
            if (parts.Count == 0 || sourceTris == 0 || totalVerts == 0) { report = "网格无三角形"; return false; }

            // 2) 过滤微小面片（投影面积 < 整体轮廓包围盒面积 × TinyTriangleAreaRatio，含退化三角形）
            float areaBounds = Mathf.Max(1e-4f, (maxX - minX) * (maxZ - minZ));
            float areaThreshold = areaBounds * TinyTriangleAreaRatio;

            var pts = new List<Vector2>();
            var seen = new HashSet<long>();
            int used = 0;
            foreach (var part in parts)
            {
                var world = part.world;
                var tris = part.tris;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = world[tris[t]], b = world[tris[t + 1]], c = world[tris[t + 2]];
                    float area = Mathf.Abs((b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z)) * 0.5f;
                    if (area < areaThreshold) continue;
                    used++;
                    AddClean(pts, seen, a);
                    AddClean(pts, seen, b);
                    AddClean(pts, seen, c);
                }
            }
            if (pts.Count < 3) { report = "过滤后轮廓点不足（<3）"; return false; }

            var hull = ConvexHull2D(pts);
            MinimalEnclosingCircle(hull, out Vector2 center, out float radius);

            string path = OutputDir + "/" + modelAsset.name + ".asset";
            Directory.CreateDirectory(OutputDir);
            var fp = AssetDatabase.LoadAssetAtPath<CollisionFootprint>(path);
            if (fp == null)
            {
                fp = ScriptableObject.CreateInstance<CollisionFootprint>();
                AssetDatabase.CreateAsset(fp, path);
            }
            fp.sourceModel = modelAsset.name;
            fp.sourceTriangles = sourceTris;
            fp.usedTriangles = used;
            fp.circleCenter = center;
            fp.circleRadius = radius;
            fp.hull = hull.ToArray();
            EditorUtility.SetDirty(fp);

            report = $"tris {sourceTris}→{used}（过滤微小面片 {sourceTris - used}）· 轮廓点 {pts.Count} → 凸包 {hull.Count} 顶点 · 圆心 ({center.x:F2},{center.y:F2}) 半径 {radius:F3}";
            return true;
        }

        static void AddClean(List<Vector2> pts, HashSet<long> seen, Vector3 w)
        {
            long kx = Mathf.RoundToInt(w.x / WeldEpsilon);
            long kz = Mathf.RoundToInt(w.z / WeldEpsilon);
            long key = (kx << 32) ^ (kz & 0xffffffffL);
            if (!seen.Add(key)) return;
            pts.Add(new Vector2(w.x, w.z));
        }

        // ---- 2D 凸包（Andrew monotone chain） ----

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        public static List<Vector2> ConvexHull2D(List<Vector2> input)
        {
            var pts = new List<Vector2>(input);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var p = new List<Vector2>();
            foreach (var q in pts)
                if (p.Count == 0 || (p[p.Count - 1] - q).sqrMagnitude > 1e-10f) p.Add(q);
            if (p.Count <= 2) return p;

            var hull = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[i];
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], q) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(q);
            }
            int lowerSize = hull.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--)
            {
                var q = p[i];
                while (hull.Count >= lowerSize && Cross(hull[hull.Count - 2], hull[hull.Count - 1], q) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(q);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        // ---- 最小外接圆（随机增量法，固定种子保证可复现） ----

        public static void MinimalEnclosingCircle(List<Vector2> pts, out Vector2 center, out float radius)
        {
            center = Vector2.zero;
            radius = 0f;
            if (pts == null || pts.Count == 0) return;

            var p = new List<Vector2>(pts);
            var rng = new System.Random(12345);
            for (int i = p.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var t = p[i]; p[i] = p[j]; p[j] = t;
            }

            Vector2 c = p[0];
            float r = 0f;
            for (int i = 1; i < p.Count; i++)
            {
                if ((p[i] - c).sqrMagnitude <= r * r + 1e-9f) continue;
                c = p[i]; r = 0f;
                for (int j = 0; j < i; j++)
                {
                    if ((p[j] - c).sqrMagnitude <= r * r + 1e-9f) continue;
                    c = (p[i] + p[j]) * 0.5f;
                    r = Vector2.Distance(p[i], p[j]) * 0.5f;
                    for (int k = 0; k < j; k++)
                    {
                        if ((p[k] - c).sqrMagnitude <= r * r + 1e-9f) continue;
                        Circumcircle(p[i], p[j], p[k], out c, out r);
                    }
                }
            }
            center = c;
            radius = r;
        }

        static void Circumcircle(Vector2 a, Vector2 b, Vector2 c, out Vector2 center, out float r)
        {
            float d = 2f * (a.x * (b.y - c.y) + b.x * (c.y - a.y) + c.x * (a.y - b.y));
            if (Mathf.Abs(d) < 1e-8f)
            {
                center = (a + b + c) / 3f;
                r = Mathf.Max(Vector2.Distance(a, b), Vector2.Distance(b, c)) * 0.5f;
                return;
            }
            float aa = a.x * a.x + a.y * a.y, bb = b.x * b.x + b.y * b.y, cc = c.x * c.x + c.y * c.y;
            float ux = (aa * (b.y - c.y) + bb * (c.y - a.y) + cc * (a.y - b.y)) / d;
            float uy = (aa * (c.x - b.x) + bb * (a.x - c.x) + cc * (b.x - a.x)) / d;
            center = new Vector2(ux, uy);
            r = Vector2.Distance(center, a);
        }
    }
}
