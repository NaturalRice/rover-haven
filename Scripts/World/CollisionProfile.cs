using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 物体碰撞规范组件（两套路线 + Gizmos 调试绘制）：
    /// - Static（静态环境物件：树/岩石/废墟/道具）：基础碰撞体（Box/Sphere/Capsule 组合）+ 可选专用低模碰撞 Mesh
    ///   （MeshCollider，convex = false 即可，静态环境不需要凸包）。
    /// - Dynamic（动态物体：载具/怪物）：以基础碰撞体为主；如使用碰撞 Mesh 必须 convex = true 且满足凸包限制（顶点数 ≤ 255）。
    /// 圆形推挤半径 radius 供 WorldObstacles / 载具/角色推挤使用（0 = 按基础碰撞体自动估算）。
    /// 默认不创建物理 Collider（不改变现有移动/推挤逻辑）；需要时勾选 buildColliders。
    /// </summary>
    public class CollisionProfile : MonoBehaviour
    {
        public enum Kind { Static, Dynamic }
        public const int ConvexVertexLimit = 255;   // Unity MeshCollider 凸包顶点数上限

        [Header("碰撞路线")]
        public Kind kind = Kind.Static;

        [Header("圆形推挤半径（米；0 = 按基础碰撞体估算）")]
        public float radius;

        [Header("组合基础碰撞体（可多选）")]
        public bool useBox;
        public Vector3 boxCenter = Vector3.zero;
        public Vector3 boxSize = Vector3.one;
        public bool useSphere;
        public Vector3 sphereCenter = Vector3.zero;
        public float sphereRadius = 0.5f;
        public bool useCapsule;
        public Vector3 capsuleCenter = Vector3.zero;
        public float capsuleRadius = 0.35f;
        public float capsuleHeight = 1.6f;

        [Header("专用低模碰撞 Mesh（可选）")]
        [Tooltip("静态：任意低模碰撞网格（convex=false）；动态：必须是凸包（convex=true，顶点数 ≤ 255）")]
        public Mesh collisionMesh;

        [Header("运行时")]
        [Tooltip("true = 在 Awake 生成物理 Collider（默认 false：不改变现有移动/推挤逻辑）")]
        public bool buildColliders;

        [Header("Gizmos 调试")]
        public bool drawGizmos = true;
        public bool drawWhenNotSelected;

        void Awake()
        {
            if (buildColliders) ApplyColliders();
        }

        void OnValidate()
        {
            if (!Validate(out string err)) Debug.LogWarning($"[CollisionProfile] {name}: {err}", this);
        }

        /// <summary>按字段创建物理 Collider（Box / Sphere / Capsule + MeshCollider）。</summary>
        public void ApplyColliders()
        {
            if (useBox)
            {
                var c = gameObject.AddComponent<BoxCollider>();
                c.center = boxCenter;
                c.size = boxSize;
            }
            if (useSphere)
            {
                var c = gameObject.AddComponent<SphereCollider>();
                c.center = sphereCenter;
                c.radius = sphereRadius;
            }
            if (useCapsule)
            {
                var c = gameObject.AddComponent<CapsuleCollider>();
                c.center = capsuleCenter;
                c.radius = capsuleRadius;
                c.height = Mathf.Max(capsuleRadius * 2f, capsuleHeight);
            }
            if (collisionMesh != null)
            {
                var mc = gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = collisionMesh;
                mc.convex = kind == Kind.Dynamic;   // 动态必须凸包；静态环境不需要凸包
            }
        }

        /// <summary>校验碰撞配置是否合规（动态 Mesh 必须满足凸包顶点限制；至少配置一种碰撞体）。</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (radius < 0f)
            {
                error = "radius 不能为负";
                return false;
            }
            if (kind == Kind.Dynamic && collisionMesh != null && collisionMesh.vertexCount > ConvexVertexLimit)
            {
                error = $"动态物体碰撞网格顶点数 {collisionMesh.vertexCount} 超过凸包上限 {ConvexVertexLimit}，请减面后使用（静态环境不受此限）";
                return false;
            }
            if (!useBox && !useSphere && !useCapsule && collisionMesh == null && radius <= 0f)
            {
                error = "未配置任何碰撞体（基础碰撞体 / 碰撞 Mesh / radius 全为空）";
                return false;
            }
            return true;
        }

        /// <summary>生效推挤半径：优先 radius 字段，其次按基础碰撞体估算，最后按渲染包围盒 XZ 半对角。</summary>
        public float ResolveRadius()
        {
            if (radius > 0f) return radius;
            float r = 0f;
            if (useBox) r = Mathf.Max(r, new Vector2(boxSize.x, boxSize.z).magnitude * 0.5f);
            if (useSphere) r = Mathf.Max(r, sphereRadius);
            if (useCapsule) r = Mathf.Max(r, capsuleRadius);
            if (r > 0f) return r;
            return CollisionFootprints.EstimateRadiusFromBounds(gameObject) * Mathf.Max(Mathf.Abs(transform.localScale.x), Mathf.Abs(transform.localScale.z));
        }

        void OnDrawGizmosSelected()
        {
            if (drawGizmos) DrawCollisionGizmos();
        }

        void OnDrawGizmos()
        {
            if (drawGizmos && drawWhenNotSelected) DrawCollisionGizmos();
        }

        void DrawCollisionGizmos()
        {
            Color c = kind == Kind.Static ? new Color(0.2f, 1f, 0.4f, 0.9f) : new Color(1f, 0.7f, 0.2f, 0.9f);
            Gizmos.color = c;

            float r = ResolveRadius();
            if (r > 0f) CollisionDebugGizmos.DrawCircle(transform.position, r, c);

            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            if (useBox) Gizmos.DrawWireCube(boxCenter, boxSize);
            if (useSphere) Gizmos.DrawWireSphere(sphereCenter, sphereRadius);
            if (useCapsule)
            {
                float h = Mathf.Max(capsuleRadius * 2f, capsuleHeight);
                Gizmos.DrawWireSphere(capsuleCenter + Vector3.up * (h * 0.5f - capsuleRadius), capsuleRadius);
                Gizmos.DrawWireSphere(capsuleCenter - Vector3.up * (h * 0.5f - capsuleRadius), capsuleRadius);
                Gizmos.DrawWireCube(capsuleCenter, new Vector3(capsuleRadius * 2f, Mathf.Max(0f, h - capsuleRadius * 2f), capsuleRadius * 2f));
            }
            if (collisionMesh != null) Gizmos.DrawWireMesh(collisionMesh);
            Gizmos.matrix = old;
        }
    }
}
