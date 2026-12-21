using UnityEngine;

namespace RoverHaven
{
    public enum MonsterType { Zombie, Beast, Insect }

    /// <summary>
    /// 灰盒怪物：丧尸（城市废墟）、变异野兽（草原）、巨型昆虫（沙漠/水岸）。
    /// 行为：游荡 → 发现基地车追击 → 近身攻击（伤害车辆血量与随机部件耐久）；
    /// 被炮台/撞击伤害会立刻仇恨；死亡掉落钱币与食物。车辆高速碾压造成撞击伤害。
    /// 属性见 Resources/Configs/MonsterConfig 与 CombatConfig。
    /// </summary>
    public class Monster : MonoBehaviour
    {
        public MonsterType type;
        public float Hp { get; private set; }
        public bool IsDead { get; private set; }

        float moveSpeed, damage, partDamage, attackRange, detectRange, attackInterval;
        int coinMin, coinMax;
        float foodLootChance;
        int foodLootMin, foodLootMax;

        Vector3 home;
        Vector3 wanderTarget;
        float wanderTimer;
        float attackTimer;
        float deathTimer;
        float bobPhase;
        float growlTimer;
        bool aggro;
        Transform visualRoot;
        MonsterModelRig rig;      // 美术模型的程序化动画（为空走灰盒）
        Vector3 lastPos;          // 上一帧位置，用于推算移动速度
        float locomotion;         // 0..1 移动强度（平滑）
        MonsterJump jump;         // 通用跳跃（扑击）组件（MonsterManager 生成时挂载）

        static VehicleController vehicle;
        static TerrainGenerator terrain;
        static PlayerStats player;

        void OnEnable() => MonsterManager.Register(this);
        void OnDisable() => MonsterManager.Unregister(this);

        void Start()
        {
            var gm = GameManager.Instance;
            if (vehicle == null) vehicle = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            if (terrain == null) terrain = gm != null ? gm.Terrain : FindObjectOfType<TerrainGenerator>();
            if (player == null) player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
            jump = GetComponent<MonsterJump>();
            bobPhase = Random.value * 10f;
            wanderTarget = home;
        }

        // ---- 供 MonsterJump（通用跳跃/扑击组件）读取/调用的公开接口 ----

        /// <summary>侦测范围（米）。</summary>
        public float DetectRange => detectRange;
        /// <summary>是否已仇恨（被攻击或碾压过）。</summary>
        public bool IsAggroed => aggro;

        /// <summary>当前目标位置：步行时追击玩家，否则追击基地车。</summary>
        public Vector3 GetTargetPosition()
        {
            var mode = PlayerModeController.Instance;
            if (mode != null && mode.OnFoot) return mode.ActivePosition;
            return vehicle != null ? vehicle.transform.position : transform.position;
        }

        /// <summary>播放攻击/扑击姿势（跳跃前摇、起跳时调用）。</summary>
        public void PlayAttackVisual() => LungeVisual();

        /// <summary>跳跃落地扑击：对当前目标（步行玩家/基地车）造成扑击伤害，复用原有攻击伤害路径。</summary>
        public void PounceAttack(float amount)
        {
            if (IsDead) return;
            var mode = PlayerModeController.Instance;
            bool playerOnFoot = mode != null && mode.OnFoot;
            if (playerOnFoot)
            {
                if (player == null) return;
                player.hp = Mathf.Max(0f, player.hp - amount);
                if (player.hp <= 0f && mode != null) mode.HandlePlayerDeath();
            }
            else
            {
                var stats = vehicle != null ? vehicle.GetComponent<VehicleStats>() : null;
                if (stats == null) return;
                stats.hp = Mathf.Max(0f, stats.hp - amount);
                if (stats.parts.Count > 0)
                {
                    var part = stats.parts[Random.Range(0, stats.parts.Count)];
                    part.durability = Mathf.Max(0f, part.durability - partDamage);
                }
            }
        }

        /// <summary>由管理器生成时调用：按类型从配置读取属性（hpScale/damageScale 用于难度与演示）。</summary>
        public void Init(MonsterType t, Vector3 spawnPos, float hpScale, float damageScale)
        {
            type = t;
            var def = GameConfig.Monsters.GetDef(t);
            Hp = def.hp * hpScale;
            moveSpeed = def.moveSpeed;
            damage = def.damage * damageScale;
            partDamage = def.partDamage;
            attackRange = def.attackRange;
            detectRange = def.detectRange;
            attackInterval = def.attackInterval;
            coinMin = def.coinMin;
            coinMax = def.coinMax;
            foodLootChance = def.foodLootChance;
            foodLootMin = def.foodLootMin;
            foodLootMax = def.foodLootMax;
            home = spawnPos;
        }

        public void SetVisualRoot(Transform root)
        {
            visualRoot = root;
            lastPos = transform.position;
        }

        /// <summary>绑定程序化动画（美术模型）；为 null 时走灰盒摆动。</summary>
        public void SetRig(MonsterModelRig r)
        {
            rig = r;
        }

        void Update()
        {
            if (IsDead)
            {
                deathTimer += Time.deltaTime;
                transform.position += Vector3.down * (Time.deltaTime * 0.8f);
                transform.Rotate(0f, 0f, Time.deltaTime * 90f, Space.Self);
                if (deathTimer > 1.1f) Destroy(gameObject);
                return;
            }

            if (rig != null) DriveRig();

            if (terrain == null || !terrain.IsReady || vehicle == null) return;

            // 步行时追击玩家；否则追击基地车
            var mode = PlayerModeController.Instance;
            bool playerOnFoot = mode != null && mode.OnFoot;
            Vector3 targetPos = playerOnFoot ? mode.ActivePosition : vehicle.transform.position;

            float dist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(targetPos.x, targetPos.z));

            // 车辆高速碾压：撞击伤害（对基地车判定）
            var combat = GameConfig.Combat;
            var monsters = GameConfig.Monsters;
            float vehDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(vehicle.transform.position.x, vehicle.transform.position.z));
            if (vehDist < monsters.monsterRadius + combat.crushRadius && Mathf.Abs(vehicle.Speed) > combat.crushSpeedThreshold)
                TakeDamage(Mathf.Abs(vehicle.Speed) * combat.crushDamageFactor);

            // 跳跃（扑击）前摇/空中：由 MonsterJump 驱动位移与落地，常规寻路/攻击与贴地暂停
            if (jump != null && jump.Busy) return;

            bool canDetect = dist < detectRange || aggro;

            if (dist > attackRange)
            {
                if (canDetect)
                {
                    MoveToward(targetPos, 1f);
                }
                else
                {
                    wanderTimer -= Time.deltaTime;
                    if (wanderTimer <= 0f)
                    {
                        wanderTimer = Random.Range(monsters.wanderIntervalMin, monsters.wanderIntervalMax);
                        wanderTarget = home + new Vector3(
                            Random.Range(-monsters.wanderRadius, monsters.wanderRadius), 0f,
                            Random.Range(-monsters.wanderRadius, monsters.wanderRadius));
                    }
                    bool arrived = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(wanderTarget.x, wanderTarget.z)) < 1.2f;
                    if (!arrived) MoveToward(wanderTarget, monsters.wanderSpeedFraction);
                    else ApplyGround();
                }
            }
            else if (canDetect)
            {
                FaceToward(targetPos);
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    attackTimer = attackInterval;
                    if (playerOnFoot) AttackPlayer();
                    else AttackVehicle();
                    LungeVisual();

                    // 偶发吼叫（带冷却）
                    growlTimer -= attackInterval;
                    if (growlTimer <= 0f)
                    {
                        growlTimer = Random.Range(2.5f, 5f);
                        AudioManager.PlayMonsterGrowl(transform.position);
                    }
                }
            }
        }

        void MoveToward(Vector3 target, float speedFrac)
        {
            Vector3 dir = new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z);
            if (dir.sqrMagnitude < 0.04f)
            {
                ApplyGround();
                return;
            }
            dir.Normalize();

            // 群体分离，避免堆叠
            var monsters = GameConfig.Monsters;
            var others = MonsterManager.Alive;
            for (int i = 0; i < others.Count; i++)
            {
                Monster other = others[i];
                if (other == null || other == this || other.IsDead) continue;
                Vector2 d = new Vector2(transform.position.x - other.transform.position.x, transform.position.z - other.transform.position.z);
                float dd = d.magnitude;
                if (dd > 0.01f && dd < monsters.separationRadius)
                    dir += new Vector3(d.x / dd, 0f, d.y / dd) * ((1f - dd / monsters.separationRadius) * monsters.separationStrength);
            }

            Vector3 candidate = transform.position + dir.normalized * (moveSpeed * speedFrac * Time.deltaTime);
            WorldObstacles.PushOut(ref candidate, monsters.monsterRadius);
            if (terrain.IsStreaming)
            {
                // 流式无限模式：不再用 worldSize 裁剪，改为软坐标上限
                float lim = terrain.SoftCoordinateLimit - 5f;
                candidate.x = Mathf.Clamp(candidate.x, -lim, lim);
                candidate.z = Mathf.Clamp(candidate.z, -lim, lim);
            }
            else
            {
                candidate.x = Mathf.Clamp(candidate.x, 5f, terrain.WorldSize - 5f);
                candidate.z = Mathf.Clamp(candidate.z, 5f, terrain.WorldSize - 5f);
            }

            // 不走入深水
            if (terrain.SampleHeight(candidate) < terrain.WaterLevelY - monsters.deepWaterMargin)
            {
                ApplyGround();
                return;
            }

            transform.position = candidate;
            FaceToward(candidate + dir);
            ApplyGround();
            BobVisual();
        }

        void ApplyGround()
        {
            Vector3 p = transform.position;
            p.y = terrain.SampleHeight(p);
            transform.position = p;
        }

        void FaceToward(Vector3 target)
        {
            Vector3 dir = new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z);
            if (dir.sqrMagnitude < 0.01f) return;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        void BobVisual()
        {
            if (rig != null) return;   // 美术模型走程序化动画
            if (visualRoot == null) return;
            float bob = Mathf.Sin(Time.time * moveSpeed * 2.2f + bobPhase) * 0.08f;
            visualRoot.localPosition = new Vector3(0f, bob, 0f);
        }

        void LungeVisual()
        {
            if (rig != null) { rig.PlayAttack(); return; }
            if (visualRoot == null) return;
            visualRoot.localPosition = new Vector3(0f, 0.1f, 0.5f);
        }

        /// <summary>按实际位移推算移动强度，驱动程序化行走动画。</summary>
        void DriveRig()
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            float spd = Vector3.Distance(transform.position, lastPos) / dt;
            lastPos = transform.position;
            float target = Mathf.Clamp01(spd / Mathf.Max(0.2f, moveSpeed));
            locomotion = Mathf.Lerp(locomotion, target, dt * 8f);
            rig.SetLocomotion(locomotion);
        }

        void AttackVehicle()
        {
            var stats = vehicle != null ? vehicle.GetComponent<VehicleStats>() : null;
            if (stats == null) return;

            stats.hp = Mathf.Max(0f, stats.hp - damage);

            // 随机部件耐久受损
            if (stats.parts.Count > 0)
            {
                var part = stats.parts[Random.Range(0, stats.parts.Count)];
                part.durability = Mathf.Max(0f, part.durability - partDamage);
            }
        }

        /// <summary>攻击下车步行的玩家。</summary>
        void AttackPlayer()
        {
            if (player == null) return;
            player.hp = Mathf.Max(0f, player.hp - damage);
            if (player.hp <= 0f)
            {
                var mode = PlayerModeController.Instance;
                if (mode != null) mode.HandlePlayerDeath();
            }
        }

        public void TakeDamage(float amount)
        {
            if (IsDead) return;
            Hp -= amount;
            aggro = true;
            if (Hp <= 0f) Die();
        }

        void Die()
        {
            IsDead = true;
            aggro = false;
            if (rig != null) rig.PlayDeath();
            AudioManager.PlayMonsterDeath(transform.position);
            if (player != null)
            {
                player.coins += Random.Range(coinMin, coinMax + 1);
                if (foodLootChance > 0f && Random.value < foodLootChance)
                    player.AddResource("food", Random.Range(foodLootMin, foodLootMax + 1));
            }
        }
    }
}
