using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 怪物管理：按区域规律生成——丧尸出没于废墟城市周边、变异野兽栖于草原、巨型昆虫盘踞沙漠与水岸；
    /// 夜晚数量与刷新提升，难度随生存天数增长；远离玩家的怪物自动消亡。
    /// 参数见 Resources/Configs/MonsterConfig（GameConfig.Monsters）。
    /// </summary>
    public class MonsterManager : MonoBehaviour
    {
        /// <summary>单个怪物的美术配置（暂无模型时留空走灰盒）。</summary>
        [System.Serializable]
        public class MonsterVisualConfig
        {
            public MonsterType type;
            [Tooltip("PC 高模（FBX / Prefab，节点须为契约名）")]
            public GameObject highModel;
            [Tooltip("WebGL 低模（可空：为空时回退高模）")]
            public GameObject lowModel;
            [Tooltip("节点 → 共用材质（高低模共用）")]
            public List<MonsterPartMaterial> partMaterials = new List<MonsterPartMaterial>();
        }

        public static MonsterManager Instance { get; private set; }

        [Header("美术模型（按怪物类型配置，缺省灰盒）")]
        public List<MonsterVisualConfig> visuals = new List<MonsterVisualConfig>();

        [Header("测试")]
        [Tooltip("仅测试用：强制使用低模（验证 WebGL 低模路径），发布前须置 false")]
        public bool debugForceLowModel;

        static readonly List<Monster> alive = new List<Monster>();
        public static IReadOnlyList<Monster> Alive => alive;

        float spawnTimer;
        static int zombieCount, beastCount, insectCount;

        static Material zombieMat, zombieHeadMat, beastMat, beastHeadMat, insectMat, insectAccentMat;

        void Awake()
        {
            Instance = this;
            EnsureMaterials();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Register(Monster m)
        {
            if (m != null && !alive.Contains(m)) alive.Add(m);
            Recount();
        }

        public static void Unregister(Monster m)
        {
            if (alive.Remove(m)) Recount();
        }

        static void Recount()
        {
            zombieCount = beastCount = insectCount = 0;
            for (int i = 0; i < alive.Count; i++)
            {
                Monster m = alive[i];
                if (m == null) continue;
                if (m.type == MonsterType.Zombie) zombieCount++;
                else if (m.type == MonsterType.Beast) beastCount++;
                else if (m.type == MonsterType.Insect) insectCount++;
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Vehicle == null || gm.Terrain == null || !gm.Terrain.IsReady) return;

            var cfg = GameConfig.Monsters;

            spawnTimer += Time.deltaTime;
            bool night = gm.Clock != null && gm.Clock.IsNight;
            float interval = cfg.spawnInterval * (night ? cfg.nightSpawnIntervalMul : 1f);
            if (spawnTimer >= interval)
            {
                spawnTimer = 0f;
                TrySpawn(gm, night);
            }

            // 远离玩家的怪物消亡
            Vector3 vp = gm.Vehicle.transform.position;
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                Monster m = alive[i];
                if (m == null) { alive.RemoveAt(i); continue; }
                if (!m.IsDead && Vector3.Distance(m.transform.position, vp) > cfg.despawnDist)
                    Destroy(m.gameObject);
            }
        }

        void TrySpawn(GameManager gm, bool night)
        {
            var cfg = GameConfig.Monsters;
            float capMul = night ? cfg.nightCapMul : 1f;

            var candidates = new List<MonsterType>();
            if (zombieCount < Mathf.RoundToInt(cfg.capZombie * capMul)) candidates.Add(MonsterType.Zombie);
            if (beastCount < Mathf.RoundToInt(cfg.capBeast * capMul)) candidates.Add(MonsterType.Beast);
            if (insectCount < Mathf.RoundToInt(cfg.capInsect * capMul)) candidates.Add(MonsterType.Insect);
            if (candidates.Count == 0) return;

            MonsterType t = candidates[Random.Range(0, candidates.Count)];

            Vector3 vp = gm.Vehicle.transform.position;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 ring = Random.insideUnitCircle;
                if (ring.sqrMagnitude < 0.001f) ring = Vector2.right;
                ring = ring.normalized * Random.Range(cfg.minSpawnDist, cfg.maxSpawnDist);
                Vector3 p = vp + new Vector3(ring.x, 0f, ring.y);
                float m = cfg.spawnEdgeMargin;
                if (!gm.Terrain.IsStreaming && (p.x < m || p.z < m || p.x > gm.Terrain.WorldSize - m || p.z > gm.Terrain.WorldSize - m)) continue;

                float h = gm.Terrain.SampleHeight(p);
                if (h < gm.Terrain.WaterLevelY + cfg.spawnAboveWater) continue;
                if (!RegionOk(gm.Terrain, t, p, h)) continue;

                SpawnMonster(t, p, DifficultyScale(gm), 1f);
                return;
            }
        }

        bool RegionOk(TerrainGenerator terrain, MonsterType t, Vector3 p, float h)
        {
            var cfg = GameConfig.Monsters;
            switch (t)
            {
                case MonsterType.Zombie:
                    return NearestSteelDist(p) < cfg.zombieNearSteelRadius;   // 城市废墟周边
                case MonsterType.Beast:
                    return !terrain.IsDesertAt(p) && !terrain.IsSnowAt(p, h) && h < cfg.beastMaxHeight;   // 草原
                case MonsterType.Insect:
                    return terrain.IsDesertAt(p) || IsNearWater(terrain, p);   // 沙漠/水岸
            }
            return false;
        }

        static float NearestSteelDist(Vector3 p)
        {
            float best = float.MaxValue;
            var nodes = ResourceNode.All;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].type != ResourceType.Steel) continue;
                Vector3 np = nodes[i].transform.position;
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(np.x, np.z));
                if (d < best) best = d;
            }
            return best;
        }

        static bool IsNearWater(TerrainGenerator terrain, Vector3 p)
        {
            float r = GameConfig.Monsters.insectWaterCheckRadius;
            for (int d = 0; d < 8; d++)
            {
                float ang = d * 45f * Mathf.Deg2Rad;
                Vector3 q = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                if (q.x < 0f || q.z < 0f || q.x > terrain.WorldSize || q.z > terrain.WorldSize) continue;
                if (terrain.SampleHeight(q) < terrain.WaterLevelY - 0.5f) return true;
            }
            return false;
        }

        float DifficultyScale(GameManager gm)
        {
            int day = gm.Clock != null ? gm.Clock.SurvivalDay : 1;
            return 1f + Mathf.Max(0, day - 1) * GameConfig.Monsters.difficultyPerDay;
        }

        public Monster SpawnMonster(MonsterType t, Vector3 pos, float hpScale, float damageScale)
        {
            var go = new GameObject("Monster_" + t);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            var m = go.AddComponent<Monster>();
            m.Init(t, pos, hpScale, damageScale);
            go.AddComponent<MonsterJump>();   // 通用跳跃（扑击）组件：所有怪物共用

            // 优先使用美术模型（高低模按平台切换），无配置时回退灰盒
            var cfg = FindVisual(t);
            bool useLow = AssetQuality.LowPoly || debugForceLowModel;
            var model = cfg != null ? (useLow ? cfg.lowModel : cfg.highModel) : null;
            if (model == null && cfg != null) model = cfg.highModel;   // 低模缺失时回退高模
            if (model != null)
            {
                var inst = Instantiate(model, go.transform);
                inst.name = "Visual";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one;
                var rig = MonsterModelRig.Build(inst, cfg.partMaterials);
                m.SetVisualRoot(inst.transform);
                m.SetRig(rig);
            }
            else
            {
                m.SetVisualRoot(BuildVisual(t, go.transform));
            }

            Recount();
            return m;
        }

        /// <summary>查找指定类型的美术模型配置（无则返回 null，走灰盒）。</summary>
        public MonsterVisualConfig FindVisual(MonsterType t)
        {
            for (int i = 0; i < visuals.Count; i++)
                if (visuals[i] != null && visuals[i].type == t) return visuals[i];
            return null;
        }

        /// <summary>演示/测试用：在指定位置生成怪物。</summary>
        public Monster DebugSpawn(MonsterType t, Vector3 pos, float hpScale = 1f, float damageScale = 1f)
        {
            return SpawnMonster(t, pos, hpScale, damageScale);
        }

        // ---- 灰盒视觉 ----

        static Transform BuildVisual(MonsterType t, Transform parent)
        {
            var root = new GameObject("Visual").transform;
            root.SetParent(parent, false);
            root.localPosition = Vector3.zero;

            switch (t)
            {
                case MonsterType.Zombie: BuildZombie(root); break;
                case MonsterType.Beast: BuildBeast(root); break;
                case MonsterType.Insect: BuildInsect(root); break;
            }
            return root;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void BuildZombie(Transform root)
        {
            Box("Body", root, new Vector3(0f, 0.95f, 0f), new Vector3(0.55f, 0.95f, 0.32f), zombieMat);
            Box("Head", root, new Vector3(0f, 1.55f, 0.03f), new Vector3(0.34f, 0.34f, 0.34f), zombieHeadMat);
            Box("ArmL", root, new Vector3(0.38f, 1.05f, 0.28f), new Vector3(0.16f, 0.16f, 0.62f), zombieMat);
            Box("ArmR", root, new Vector3(-0.38f, 1.05f, 0.28f), new Vector3(0.16f, 0.16f, 0.62f), zombieMat);
            Box("LegL", root, new Vector3(0.15f, 0.28f, 0f), new Vector3(0.2f, 0.55f, 0.2f), zombieMat);
            Box("LegR", root, new Vector3(-0.15f, 0.28f, 0f), new Vector3(0.2f, 0.55f, 0.2f), zombieMat);
        }

        static void BuildBeast(Transform root)
        {
            Box("Body", root, new Vector3(0f, 0.75f, 0f), new Vector3(0.7f, 0.6f, 1.5f), beastMat);
            Box("Head", root, new Vector3(0f, 0.85f, 0.95f), new Vector3(0.45f, 0.42f, 0.5f), beastHeadMat);
            Box("Horn", root, new Vector3(0f, 1.12f, 1.05f), new Vector3(0.1f, 0.3f, 0.1f), beastHeadMat);
            Box("Tail", root, new Vector3(0f, 0.85f, -0.9f), new Vector3(0.15f, 0.15f, 0.6f), beastMat);
            Box("LegFL", root, new Vector3(0.28f, 0.22f, 0.55f), new Vector3(0.18f, 0.45f, 0.18f), beastMat);
            Box("LegFR", root, new Vector3(-0.28f, 0.22f, 0.55f), new Vector3(0.18f, 0.45f, 0.18f), beastMat);
            Box("LegBL", root, new Vector3(0.28f, 0.22f, -0.55f), new Vector3(0.18f, 0.45f, 0.18f), beastMat);
            Box("LegBR", root, new Vector3(-0.28f, 0.22f, -0.55f), new Vector3(0.18f, 0.45f, 0.18f), beastMat);
        }

        static void BuildInsect(Transform root)
        {
            Box("SegA", root, new Vector3(0f, 0.7f, 0.5f), new Vector3(0.55f, 0.45f, 0.6f), insectMat);
            Box("SegB", root, new Vector3(0f, 0.75f, 0f), new Vector3(0.65f, 0.5f, 0.7f), insectMat);
            Box("SegC", root, new Vector3(0f, 0.68f, -0.65f), new Vector3(0.5f, 0.42f, 0.7f), insectMat);
            Box("Eyes", root, new Vector3(0f, 0.82f, 0.92f), new Vector3(0.3f, 0.14f, 0.14f), insectAccentMat);
            Box("AntL", root, new Vector3(0.14f, 1.0f, 0.85f), new Vector3(0.05f, 0.05f, 0.5f), insectAccentMat);
            Box("AntR", root, new Vector3(-0.14f, 1.0f, 0.85f), new Vector3(0.05f, 0.05f, 0.5f), insectAccentMat);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.55f - i * 0.6f;
                Box("LegL" + i, root, new Vector3(0.42f, 0.3f, z), new Vector3(0.5f, 0.08f, 0.1f), insectMat);
                Box("LegR" + i, root, new Vector3(-0.42f, 0.3f, z), new Vector3(0.5f, 0.08f, 0.1f), insectMat);
            }
        }

        static void EnsureMaterials()
        {
            if (zombieMat != null) return;
            zombieMat = new Material(Shader.Find("Standard")) { color = new Color(0.42f, 0.50f, 0.36f) };
            zombieHeadMat = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.60f, 0.45f) };
            beastMat = new Material(Shader.Find("Standard")) { color = new Color(0.38f, 0.20f, 0.16f) };
            beastHeadMat = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.28f, 0.18f) };
            insectMat = new Material(Shader.Find("Standard")) { color = new Color(0.15f, 0.26f, 0.12f) };
            insectAccentMat = new Material(Shader.Find("Standard")) { color = new Color(0.85f, 0.65f, 0.10f) };
        }
    }
}
