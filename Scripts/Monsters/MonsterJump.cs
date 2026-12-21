using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 通用怪物跳跃（扑击）组件：所有怪物（丧尸/变异野兽/巨型昆虫）共用，由 MonsterManager 生成怪物时挂载。
    /// 规则：
    /// - 地面检测（地形高度探针）：只有在地面才可以起跳；空中不能连续跳（无二段跳）；
    /// - 触发条件：目标（步行玩家/基地车）在 [jumpMinDist, jumpMaxDist] 水平距离内，且目标高度差在
    ///   [-jumpTargetHeightDown, +jumpTargetHeightUp] 允许范围内才跳（目标太高/太低不跳）；
    /// - 流程：前摇（蓄力）→ 起跳（竖直初速度受 jumpVelocity / jumpMaxHeight 限制）→ 空中水平扑击
    ///   （保留障碍碰撞与边界限制，不穿地形）→ 落地瞬间对范围内目标造成扑击伤害 → 冷却；
    /// - 跳跃时机带随机性（首次延迟 + 冷却抖动），避免所有怪物同步一起跳；
    /// - 参数全部在 MonsterConfig（jump* 字段）。
    /// 跳跃期间 Monster 的常规寻路/攻击暂停（Monster.Update 检查 Busy），落地后恢复。
    /// </summary>
    public class MonsterJump : MonoBehaviour
    {
        enum Phase { Idle, Windup, Airborne }

        Monster monster;
        TerrainGenerator terrain;
        VehicleController vehicle;
        Phase phase = Phase.Idle;
        float timer;          // 冷却 / 前摇计时
        float verticalVel;
        Vector3 airDir;
        float airSpeed;

        /// <summary>是否处于跳跃流程中（前摇或空中）。Monster 据此暂停常规寻路/攻击与贴地。</summary>
        public bool Busy => phase != Phase.Idle;
        public bool IsAirborne => phase == Phase.Airborne;

        void Start()
        {
            monster = GetComponent<Monster>();
            var gm = GameManager.Instance;
            terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
            vehicle = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            // 随机首次延迟：错开各怪物首次起跳时机
            timer = Random.Range(0f, Mathf.Max(0.01f, GameConfig.Monsters.jumpStartDelayRandom));
        }

        void Update()
        {
            var cfg = GameConfig.Monsters;
            if (!cfg.jumpEnabled || monster == null || monster.IsDead)
            {
                if (phase == Phase.Airborne) Land();
                else phase = Phase.Idle;
                return;
            }
            if (terrain == null || !terrain.IsReady) return;

            float dt = Time.deltaTime;

            if (phase == Phase.Windup)
            {
                timer -= dt;
                if (timer <= 0f) Launch();
                return;
            }

            if (phase == Phase.Airborne)
            {
                UpdateAir(dt);
                return;
            }

            // Idle：冷却计时 → 满足条件则进入前摇
            timer -= dt;
            if (timer > 0f) return;
            if (!CanJump(cfg)) return;
            phase = Phase.Windup;
            timer = Mathf.Max(0f, cfg.jumpWindup);
            monster.PlayAttackVisual();   // 前摇扑击姿势
        }

        bool CanJump(MonsterConfig cfg)
        {
            if (terrain == null) return false;

            // 地面检测：必须在地面（空中不能连续跳）
            float groundY = terrain.SampleHeight(transform.position);
            if (transform.position.y - groundY > 0.15f) return false;

            Vector3 target = monster.GetTargetPosition();
            // 只在追击状态（仇恨或目标在侦测范围内）触发
            float dist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(target.x, target.z));
            if (!monster.IsAggroed && dist > monster.DetectRange) return false;
            if (dist < cfg.jumpMinDist || dist > cfg.jumpMaxDist) return false;

            // 目标高度差阈值：太高 / 太低不跳
            float diff = target.y - groundY;
            if (diff > cfg.jumpTargetHeightUp) return false;
            if (-diff > cfg.jumpTargetHeightDown) return false;
            return true;
        }

        void Launch()
        {
            var cfg = GameConfig.Monsters;
            Vector3 target = monster.GetTargetPosition();
            Vector3 to = target - transform.position;
            to.y = 0f;
            airDir = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
            airSpeed = cfg.jumpHorizontalSpeed;

            // 竖直初速度：受 jumpVelocity 与最大跳跃高度 jumpMaxHeight 限制
            float vMaxByHeight = Mathf.Sqrt(2f * Mathf.Max(0.01f, cfg.jumpGravity) * Mathf.Max(0.05f, cfg.jumpMaxHeight));
            verticalVel = Mathf.Min(cfg.jumpVelocity, vMaxByHeight);
            phase = Phase.Airborne;
            monster.PlayAttackVisual();   // 起跳扑击姿势
        }

        void UpdateAir(float dt)
        {
            var cfg = GameConfig.Monsters;
            Vector3 p = transform.position;
            Vector3 next = p + airDir * (airSpeed * dt) + Vector3.up * (verticalVel * dt);
            verticalVel -= cfg.jumpGravity * dt;

            // 空中保留碰撞（障碍推挤）与边界限制，不穿障碍/不穿地形
            WorldObstacles.PushOut(ref next, cfg.monsterRadius);
            if (terrain.IsStreaming)
            {
                float lim = terrain.SoftCoordinateLimit - 5f;
                next.x = Mathf.Clamp(next.x, -lim, lim);
                next.z = Mathf.Clamp(next.z, -lim, lim);
            }
            else
            {
                next.x = Mathf.Clamp(next.x, 5f, terrain.WorldSize - 5f);
                next.z = Mathf.Clamp(next.z, 5f, terrain.WorldSize - 5f);
            }

            float groundY = terrain.SampleHeight(next);
            if (next.y <= groundY && verticalVel <= 0f)
            {
                next.y = groundY;
                transform.position = next;
                Land();
                return;
            }
            transform.position = next;
            if (airDir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(airDir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
        }

        void Land()
        {
            var cfg = GameConfig.Monsters;
            // 落地瞬间扑击判定：目标在扑击半径内 → 造成扑击伤害
            if (monster != null && !monster.IsDead && cfg.jumpPounceDamage > 0f)
            {
                Vector3 target = monster.GetTargetPosition();
                float d = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(target.x, target.z));
                if (d <= cfg.jumpPounceRadius)
                    monster.PounceAttack(cfg.jumpPounceDamage);
            }
            phase = Phase.Idle;
            verticalVel = 0f;
            // 冷却 + 随机抖动：避免所有怪物同步起跳
            timer = cfg.jumpCooldown + Random.Range(0f, Mathf.Max(0f, cfg.jumpCooldownRandom));
        }
    }
}
