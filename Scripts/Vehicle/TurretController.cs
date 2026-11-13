using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 基地车自动炮台：索敌最近怪物，炮塔旋转跟随，瞄准后发射投射物；车辆损毁时离线。
    /// 参数见 Resources/Configs/CombatConfig（GameConfig.Combat）。
    /// </summary>
    [DefaultExecutionOrder(15)]
    public class TurretController : MonoBehaviour
    {
        Transform turretBase;
        Transform turretBarrel;
        VehicleStats stats;
        VehicleController vehicleCtrl;
        float fireTimer;
        float flashTimer;
        GameObject muzzleFlash;
        float aimYaw, aimPitch;

        static Material projMat, flashMat;

        void Start()
        {
            stats = GetComponent<VehicleStats>();
            vehicleCtrl = GetComponent<VehicleController>();
            turretBase = transform.Find("TurretBase");
            turretBarrel = transform.Find("TurretBarrel");

            // 炮管挂到炮塔座下，随炮塔一起旋转（保持世界位置视觉不变）
            if (turretBarrel != null && turretBase != null && turretBarrel.parent != turretBase)
            {
                turretBarrel.SetParent(turretBase, true);
                turretBarrel.localPosition = new Vector3(0f, 0.07f, 1.4f);
                turretBarrel.localRotation = Quaternion.identity;
            }

            // 枪口火光
            if (turretBarrel != null)
            {
                muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(muzzleFlash.GetComponent<Collider>());
                muzzleFlash.name = "MuzzleFlash";
                muzzleFlash.transform.SetParent(turretBarrel, false);
                muzzleFlash.transform.localPosition = new Vector3(0f, 0f, 1.85f);
                muzzleFlash.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
                muzzleFlash.GetComponent<MeshRenderer>().sharedMaterial = FlashMat;
                muzzleFlash.SetActive(false);
            }
        }

        static Material ProjMat
        {
            get
            {
                if (projMat == null) projMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.62f, 0.12f) };
                return projMat;
            }
        }

        static Material FlashMat
        {
            get
            {
                if (flashMat == null) flashMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.92f, 0.5f) };
                return flashMat;
            }
        }

        void Update()
        {
            if (muzzleFlash != null && flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f) muzzleFlash.SetActive(false);
            }

            if (stats != null && stats.hp <= 0f) return;   // 车辆损毁，炮台离线

            var cfg = GameConfig.Combat;

            // 升级加成 + 部署基地时炮台功率提升
            bool deployed = vehicleCtrl != null && vehicleCtrl.IsDeployed;
            float effRange = cfg.turretRange + (stats != null ? stats.bonusTurretRange : 0f) + (deployed ? cfg.deployedRangeBonus : 0f);
            float effDamage = (cfg.turretDamage + (stats != null ? stats.bonusTurretDamage : 0f)) * (deployed ? cfg.deployedDamageMul : 1f);
            float effInterval = deployed ? cfg.turretFireInterval * cfg.deployedFireIntervalMul : cfg.turretFireInterval;

            Monster target = null;
            float bestD = effRange;
            var others = MonsterManager.Alive;
            for (int i = 0; i < others.Count; i++)
            {
                Monster m = others[i];
                if (m == null || m.IsDead) continue;
                float d = Vector3.Distance(m.transform.position, transform.position);
                if (d < bestD)
                {
                    bestD = d;
                    target = m;
                }
            }

            if (target == null || turretBase == null || turretBarrel == null) return;

            // 在车辆局部空间内瞄准（车体会随地形俯仰）
            Vector3 local = transform.InverseTransformPoint(target.transform.position + Vector3.up * 0.8f);
            float targetYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float horiz = new Vector2(local.x, local.z).magnitude;
            float targetPitch = Mathf.Clamp(Mathf.Atan2(local.y, horiz) * Mathf.Rad2Deg, cfg.turretPitchMin, cfg.turretPitchMax);

            aimYaw = Mathf.MoveTowardsAngle(aimYaw, targetYaw, cfg.turretYawSpeed * Time.deltaTime);
            aimPitch = Mathf.MoveTowards(aimPitch, targetPitch, cfg.turretPitchSpeed * Time.deltaTime);
            turretBase.localRotation = Quaternion.Euler(0f, aimYaw, 0f);
            turretBarrel.localRotation = Quaternion.Euler(-aimPitch, 0f, 0f);

            fireTimer -= Time.deltaTime;
            bool aimed = Mathf.Abs(Mathf.DeltaAngle(aimYaw, targetYaw)) < cfg.aimToleranceDeg;
            if (fireTimer <= 0f && aimed)
            {
                fireTimer = effInterval;
                Fire(target, effDamage);
            }
        }

        void Fire(Monster target, float damageAmount)
        {
            if (muzzleFlash != null)
            {
                muzzleFlash.SetActive(true);
                flashTimer = 0.06f;
            }

            Vector3 origin = turretBarrel.position + turretBarrel.forward * 0.95f;
            AudioManager.PlayTurretShot(origin);
            Vector3 aimPoint = target.transform.position + Vector3.up * 0.8f;
            Vector3 dir = (aimPoint - origin).normalized;

            var proj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(proj.GetComponent<Collider>());
            proj.name = "Projectile";
            proj.transform.position = origin;
            proj.transform.rotation = Quaternion.LookRotation(dir);
            proj.transform.localScale = new Vector3(0.14f, 0.14f, 0.35f);
            proj.GetComponent<MeshRenderer>().sharedMaterial = ProjMat;
            proj.AddComponent<Projectile>().Launch(dir, GameConfig.Combat.projectileSpeed, damageAmount);
        }
    }
}
