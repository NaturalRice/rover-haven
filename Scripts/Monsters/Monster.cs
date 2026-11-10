using UnityEngine;

namespace RoverHaven
{
    public enum MonsterType { Zombie, Beast, Insect }

    /// <summary>
    /// 灰盒怪物：丧尸（城市废墟）、变异野兽（草原）、巨型昆虫（沙漠/水岸）。
    /// 行为：游荡 → 发现基地车追击 → 近身攻击（伤害车辆血量与随机部件耐久）；
    /// 被炮台/撞击伤害会立刻仇恨；死亡掉落钱币与食物。车辆高速碾压造成撞击伤害。
    /// </summary>
    public class Monster : MonoBehaviour
    {
        public MonsterType type;
        public float hp = 30f;
        public float moveSpeed = 3.6f;
        public float damage = 4f;
        public float partDamage = 2f;
        public float attackRange = 3.2f;
        public float detectRange = 30f;
        public float attackInterval = 1.5f;
        public int coinMin = 8, coinMax = 14;
        public float foodLootChance = 0f;
        public int foodLootMin = 1, foodLootMax = 2;

        public bool IsDead { get; private set; }
        public const float BodyRadius = 0.85f;

        Vector3 home;
        Vector3 wanderTarget;
        float wanderTimer;
        float attackTimer;
        float deathTimer;
        float bobPhase;
        float growlTimer;
        bool aggro;
        Transform visualRoot;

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
            bobPhase = Random.value * 10f;
            wanderTarget = home;
        }

        /// <summary>由管理器生成时调用：按类型配置属性（hpScale/damageScale 用于难度与演示）。</summary>
        public void Init(MonsterType t, Vector3 spawnPos, float hpScale, float damageScale)
        {
            type = t;
            switch (t)
            {
                case MonsterType.Zombie:
                    hp = 30f; moveSpeed = 3.6f; damage = 4f; partDamage = 2f;
                    attackInterval = 1.5f; detectRange = 30f;
                    coinMin = 8; coinMax = 14; foodLootChance = 0f;
                    break;
                case MonsterType.Beast:
                    hp = 55f; moveSpeed = 7.5f; damage = 8f; partDamage = 4f;
                    attackInterval = 1.6f; detectRange = 34f;
                    coinMin = 18; coinMax = 30; foodLootChance = 0.5f;
                    foodLootMin = 1; foodLootMax = 2;
                    break;
                case MonsterType.Insect:
                    hp = 40f; moveSpeed = 5f; damage = 6f; partDamage = 3f;
                    attackInterval = 1.3f; detectRange = 28f;
                    coinMin = 12; coinMax = 22; foodLootChance = 0f;
                    break;
            }
            hp *= hpScale;
            damage *= damageScale;
            home = spawnPos;
        }

        public void SetVisualRoot(Transform root)
        {
            visualRoot = root;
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

            if (terrain == null || !terrain.IsReady || vehicle == null) return;

            // 步行时追击玩家；否则追击基地车
            var mode = PlayerModeController.Instance;
            bool playerOnFoot = mode != null && mode.OnFoot;
            Vector3 targetPos = playerOnFoot ? mode.ActivePosition : vehicle.transform.position;

            float dist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(targetPos.x, targetPos.z));

            // 车辆高速碾压：撞击伤害（对基地车判定）
            float vehDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(vehicle.transform.position.x, vehicle.transform.position.z));
            if (vehDist < BodyRadius + 2.6f && Mathf.Abs(vehicle.Speed) > 6f)
                TakeDamage(Mathf.Abs(vehicle.Speed) * 1.6f);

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
                        wanderTimer = Random.Range(3f, 7f);
                        wanderTarget = home + new Vector3(Random.Range(-16f, 16f), 0f, Random.Range(-16f, 16f));
                    }
                    bool arrived = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(wanderTarget.x, wanderTarget.z)) < 1.2f;
                    if (!arrived) MoveToward(wanderTarget, 0.45f);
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
            var others = MonsterManager.Alive;
            for (int i = 0; i < others.Count; i++)
            {
                Monster other = others[i];
                if (other == null || other == this || other.IsDead) continue;
                Vector2 d = new Vector2(transform.position.x - other.transform.position.x, transform.position.z - other.transform.position.z);
                float dd = d.magnitude;
                if (dd > 0.01f && dd < 1.4f)
                    dir += new Vector3(d.x / dd, 0f, d.y / dd) * ((1f - dd / 1.4f) * 0.8f);
            }

            Vector3 candidate = transform.position + dir.normalized * (moveSpeed * speedFrac * Time.deltaTime);
            WorldObstacles.PushOut(ref candidate, BodyRadius);
            candidate.x = Mathf.Clamp(candidate.x, 5f, terrain.WorldSize - 5f);
            candidate.z = Mathf.Clamp(candidate.z, 5f, terrain.WorldSize - 5f);

            // 不走入深水
            if (terrain.SampleHeight(candidate) < terrain.WaterLevelY - 0.4f)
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
            if (visualRoot == null) return;
            float bob = Mathf.Sin(Time.time * moveSpeed * 2.2f + bobPhase) * 0.08f;
            visualRoot.localPosition = new Vector3(0f, bob, 0f);
        }

        void LungeVisual()
        {
            if (visualRoot == null) return;
            visualRoot.localPosition = new Vector3(0f, 0.1f, 0.5f);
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
            hp -= amount;
            aggro = true;
            if (hp <= 0f) Die();
        }

        void Die()
        {
            IsDead = true;
            aggro = false;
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
