using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 炮台投射物：直线飞行，命中最近怪物造成伤害与命中闪光，超时自毁。
    /// 参数见 Resources/Configs/CombatConfig（GameConfig.Combat）。
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        Vector3 dir;
        float speed;
        float damage;
        float life;

        static Material hitMat;

        public void Launch(Vector3 direction, float projSpeed, float dmg)
        {
            dir = direction;
            speed = projSpeed;
            damage = dmg;
            life = GameConfig.Combat.projectileLife;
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
                Destroy(gameObject);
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
                    SpawnHitFlash();
                    Destroy(gameObject);
                    return;
                }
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

        static Material HitMat
        {
            get
            {
                if (hitMat == null) hitMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.85f, 0.3f) };
                return hitMat;
            }
        }

        void SpawnHitFlash()
        {
            var flash = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(flash.GetComponent<Collider>());
            flash.name = "HitFlash";
            flash.transform.position = transform.position;
            flash.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            flash.GetComponent<MeshRenderer>().sharedMaterial = HitMat;
            flash.AddComponent<HitFlashEffect>();
        }
    }

    /// <summary>命中/枪口闪光：短暂缩小后自毁。</summary>
    public class HitFlashEffect : MonoBehaviour
    {
        float t;

        void Update()
        {
            t += Time.deltaTime;
            float s = Mathf.Lerp(1.4f, 0.1f, t / 0.18f);
            transform.localScale = new Vector3(s, s, s);
            if (t >= 0.18f) Destroy(gameObject);
        }
    }
}
