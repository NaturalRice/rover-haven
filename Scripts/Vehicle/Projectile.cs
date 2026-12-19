using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 炮台投射物：直线飞行，命中最近怪物造成伤害与命中闪光，超时/落地回收（对象池复用）。
    /// 参数见 Resources/Configs/CombatConfig（GameConfig.Combat）。
    /// 光效（子弹自发光 / 命中闪光）由 CombatVfx 统一处理；本类只负责飞行与伤害/命中判定。
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        [Tooltip("子弹发光子物体（由 CombatVfx 创建子弹时挂入，可复用预制体）")]
        public GameObject glowVisual;

        Vector3 dir;
        float speed;
        float damage;
        float life;

        static TerrainGenerator terrain;

        public void Launch(Vector3 direction, float projSpeed, float dmg)
        {
            dir = direction;
            speed = projSpeed;
            damage = dmg;
            life = GameConfig.Combat.projectileLife;
            if (glowVisual != null) glowVisual.SetActive(GameConfig.Combat.vfxBulletGlow);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 prev = transform.position;
            Vector3 next = prev + dir * (speed * dt);
            transform.position = next;
            life -= dt;
            if (life <= 0f)
            {
                CombatVfx.ReleaseProjectile(this);
                return;
            }

            // 线段-球体命中检测：高速投射物在低帧率下单帧位移可达数米，
            // 只检测终点会"隧穿"目标，改为检测本帧移动线段到怪物中心的最近距离
            float hitR = GameConfig.Combat.projectileHitRadius;
            var others = MonsterManager.Alive;
            for (int i = 0; i < others.Count; i++)
            {
                Monster m = others[i];
                if (m == null || m.IsDead) continue;
                Vector3 mc = m.transform.position + Vector3.up * 0.8f;
                Vector3 closest = ClosestPointOnSegment(prev, next, mc);
                if ((closest - mc).sqrMagnitude < hitR * hitR)
                {
                    m.TakeDamage(damage);
                    CombatVfx.SpawnHitFlash(transform.position);
                    CombatVfx.ReleaseProjectile(this);
                    return;
                }
            }

            // 地面命中：仅视觉表现（命中闪光 + 小爆炸亮光），不改变怪物伤害/命中判定
            var t = Terrain;
            if (t != null && t.IsReady)
            {
                float groundY = t.SampleHeight(next);
                if (next.y <= groundY)
                {
                    CombatVfx.SpawnHitFlash(new Vector3(next.x, groundY + 0.05f, next.z));
                    CombatVfx.ReleaseProjectile(this);
                    return;
                }
            }
        }

        static TerrainGenerator Terrain
        {
            get
            {
                if (terrain == null)
                {
                    var gm = GameManager.Instance;
                    terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
                }
                return terrain;
            }
        }

        static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float sqr = ab.sqrMagnitude;
            if (sqr < 1e-6f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / sqr);
            return a + ab * t;
        }
    }
}
