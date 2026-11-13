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
            transform.position += dir * (speed * dt);
            life -= dt;
            if (life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            float hitR = GameConfig.Combat.projectileHitRadius;
            var others = MonsterManager.Alive;
            for (int i = 0; i < others.Count; i++)
            {
                Monster m = others[i];
                if (m == null || m.IsDead) continue;
                Vector3 toM = m.transform.position + Vector3.up * 0.8f - transform.position;
                if (toM.sqrMagnitude < hitR * hitR)
                {
                    m.TakeDamage(damage);
                    SpawnHitFlash();
                    Destroy(gameObject);
                    return;
                }
            }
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
