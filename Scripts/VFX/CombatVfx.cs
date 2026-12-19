using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 战斗光效统一入口（可单独开关、可复用预制体 + 对象池复用）：
    /// - 子弹飞行自发光（拖尾/光点）  → Resources/VFX/BulletGlow.prefab
    /// - 开火枪口闪光（点光源+面片）  → Resources/VFX/MuzzleFlash.prefab
    /// - 命中闪光+小爆炸亮光          → Resources/VFX/HitFlash.prefab
    /// 只负责视觉表现：不改动子弹飞行、伤害、命中判定逻辑。
    /// 开关与时长/强度见 CombatConfig（vfxBulletGlow / vfxMuzzleFlash / vfxHitFlash 等）。
    /// </summary>
    public static class CombatVfx
    {
        const string BulletGlowPath = "VFX/BulletGlow";
        const string MuzzleFlashPath = "VFX/MuzzleFlash";
        const string HitFlashPath = "VFX/HitFlash";

        static GameObject bulletGlowPrefab, muzzlePrefab, hitPrefab;
        static bool prefabsLoaded;

        static readonly List<Projectile> projPool = new List<Projectile>();
        static readonly List<VfxFlash> muzzlePool = new List<VfxFlash>();
        static readonly List<VfxFlash> hitPool = new List<VfxFlash>();

        static Material bodyMat;

        static void EnsurePrefabs()
        {
            if (prefabsLoaded) return;
            prefabsLoaded = true;
            bulletGlowPrefab = Resources.Load<GameObject>(BulletGlowPath);
            muzzlePrefab = Resources.Load<GameObject>(MuzzleFlashPath);
            hitPrefab = Resources.Load<GameObject>(HitFlashPath);
        }

        // ---- 子弹（对象池复用） ----

        /// <summary>取一枚子弹（池中复用或新建），设置位置/朝向并发射。</summary>
        public static Projectile SpawnProjectile(Vector3 pos, Vector3 dir, float speed, float damage)
        {
            EnsurePrefabs();
            Projectile proj = null;
            for (int i = projPool.Count - 1; i >= 0; i--)
            {
                var p = projPool[i];
                projPool.RemoveAt(i);
                if (p != null) { proj = p; break; }
            }
            if (proj == null) proj = CreateProjectile();

            proj.transform.position = pos;
            proj.transform.rotation = Quaternion.LookRotation(dir);
            proj.gameObject.SetActive(true);
            proj.Launch(dir, speed, damage);
            return proj;
        }

        /// <summary>回收子弹到对象池（命中 / 超时 / 落地时调用）。</summary>
        public static void ReleaseProjectile(Projectile proj)
        {
            if (proj == null) return;
            proj.gameObject.SetActive(false);
            projPool.Add(proj);
        }

        static Projectile CreateProjectile()
        {
            var root = new GameObject("Projectile");
            root.transform.localScale = Vector3.one;

            // 弹体（沿用原外观：0.14×0.14×0.35 橙色自发光弹）
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(body.GetComponent<Collider>());
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.14f, 0.14f, 0.35f);
            body.GetComponent<MeshRenderer>().sharedMaterial = BodyMat;

            // 可复用发光预制体（拖尾 + 光点）；开关关闭时隐藏
            GameObject glow = null;
            if (bulletGlowPrefab != null)
            {
                glow = Object.Instantiate(bulletGlowPrefab, root.transform);
                glow.name = "BulletGlow";
                glow.transform.localPosition = Vector3.zero;
                glow.transform.localRotation = Quaternion.identity;
                glow.transform.localScale = Vector3.one;
            }

            var proj = root.AddComponent<Projectile>();
            proj.glowVisual = glow;
            return proj;
        }

        static Material BodyMat
        {
            get
            {
                if (bodyMat == null)
                {
                    bodyMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.62f, 0.12f) };
                    bodyMat.EnableKeyword("_EMISSION");
                    bodyMat.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.15f) * 1.2f);
                }
                return bodyMat;
            }
        }

        // ---- 枪口闪光 / 命中闪光（对象池复用） ----

        /// <summary>开火瞬间的枪口闪光（点光源 + 闪光面片，短时自动回收）。</summary>
        public static void SpawnMuzzleFlash(Vector3 pos, Vector3 dir)
        {
            var cfg = GameConfig.Combat;
            if (!cfg.vfxMuzzleFlash) return;
            EnsurePrefabs();
            VfxFlash flash = GetFlash(muzzlePool, muzzlePrefab, VfxFlash.Kind.Muzzle);
            if (flash == null) return;
            flash.transform.position = pos;
            flash.transform.rotation = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            flash.Play(cfg.muzzleFlashDuration, cfg.muzzleFlashScale, cfg.muzzleFlashLightIntensity, cfg.muzzleFlashLightRange);
        }

        /// <summary>命中闪光 + 小爆炸亮光（命中怪物 / 地面时调用，短时自动回收）。</summary>
        public static void SpawnHitFlash(Vector3 pos)
        {
            var cfg = GameConfig.Combat;
            if (!cfg.vfxHitFlash) return;
            EnsurePrefabs();
            VfxFlash flash = GetFlash(hitPool, hitPrefab, VfxFlash.Kind.Hit);
            if (flash == null) return;
            flash.transform.position = pos;
            flash.transform.rotation = Quaternion.identity;
            flash.Play(cfg.hitFlashDuration, cfg.hitFlashScale, cfg.hitFlashLightIntensity, cfg.hitFlashLightRange);
        }

        static VfxFlash GetFlash(List<VfxFlash> pool, GameObject prefab, VfxFlash.Kind kind)
        {
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                var f = pool[i];
                pool.RemoveAt(i);
                if (f != null) return f;
            }
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab);
            go.name = kind + "Flash";
            var comp = go.GetComponent<VfxFlash>();
            if (comp == null) comp = go.AddComponent<VfxFlash>();
            comp.kind = kind;
            go.SetActive(false);
            return comp;
        }

        /// <summary>闪光播完后由 VfxFlash 回调：关闭并回收到对应对象池。</summary>
        public static void ReleaseFlash(VfxFlash flash)
        {
            if (flash == null) return;
            flash.gameObject.SetActive(false);
            if (flash.kind == VfxFlash.Kind.Muzzle) muzzlePool.Add(flash);
            else hitPool.Add(flash);
        }

        // ---- 调试/测试统计 ----

        public static int PooledProjectiles => projPool.Count;
        public static int PooledMuzzleFlashes => muzzlePool.Count;
        public static int PooledHitFlashes => hitPool.Count;
    }
}
