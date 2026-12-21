using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 程序化世界生成（灰盒阶段）：
    /// - fBm 高度图：平原 / 山脉区块 / 河流（脊谷窄带）/ 湖泊
    /// - 湿度×温度双噪声生态：草原、沙漠、雪原、山地岩壁、雪山顶、岸滩
    /// - 灰盒装饰：树木、岩石、废墟城市建筑（注册为圆形障碍并静态合批）
    /// - 资源节点：树木=木材、岩石=石材、废墟=钢材、浆果丛=食物、燃料桶=燃料、医疗箱=药品
    /// - 区块流式加载（WorldGenConfig.chunkStreaming）：以基地车为中心按区块加载/卸载地形与装饰；
    ///   区块离开范围不保存，再次进入用同一世界种子 + 区块种子重新生成；玩家修改记录（WorldModifications）
    ///   单独保存并在区块加载时修正生成结果。关闭 chunkStreaming 则回到整张世界一次性生成的全量模式。
    /// 尺寸/密度/节点参数见 Resources/Configs/WorldGenConfig（GameConfig.World）。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class TerrainGenerator : MonoBehaviour
    {
        public bool IsReady { get; private set; }
        public float WaterLevelY => waterLevel;
        public int WorldSize => worldSize;

        [Header("美术：树木（三段：树墩/树干/树冠）")]
        public GameObject treeHighModel;
        public GameObject treeLowModel;
        public Material treeStumpMat;
        public Material treeTrunkMat;
        public Material treeCanopyMat;

        [Header("美术：岩石 / 废墟建筑（多变体，随机选一）")]
        public ModelVariantSet rockSet = new ModelVariantSet();
        public ModelVariantSet buildingSet = new ModelVariantSet();

        [Header("美术：道具（单变体）")]
        public ModelVariantSet fuelBarrelSet = new ModelVariantSet();
        public ModelVariantSet berryBushSet = new ModelVariantSet();
        public ModelVariantSet medCrateSet = new ModelVariantSet();

        /// <summary>装饰物距离剔除器（首次生成树木时创建）。</summary>
        DecorCuller decorCuller;

        // ---- 区块流式加载 ----

        class ChunkInfo
        {
            public int cx, cz;
            public GameObject root;
            public Terrain terrain;
            public TerrainData data;
            public List<WorldObstacles.Obstacle> obstacles = new List<WorldObstacles.Obstacle>();
            public List<ResourceNode> nodes = new List<ResourceNode>();
        }

        class ChunkTerrainPoolItem
        {
            public Terrain terrain;
            public TerrainData data;
        }

        readonly Dictionary<long, ChunkInfo> chunks = new Dictionary<long, ChunkInfo>();
        // 区块地形对象池：TerrainData 的 alphamap 内部纹理（SplatAlpha）在 Destroy(TerrainData) 后不会释放，
        // 因此卸载时复用 Terrain + TerrainData，而不是反复新建/销毁（否则纹理会随往返次数持续增长）。
        readonly Stack<ChunkTerrainPoolItem> terrainPool = new Stack<ChunkTerrainPoolItem>();
        bool streaming;                 // 当前运行模式：true=区块流式（无限世界），false=整图全量（worldSize 边界）
        int worldSeed;
        int chunkCountX, chunkCountZ;   // 仅整图模式/调试用；流式无限模式为 0（表示无边界）
        float streamTimer;
        float lastSoftLimitWarnTime;
        Transform waterTransform;
        Vector3 cachedSpawnPoint;
        bool hasNoiseCity;
        Vector3 fallbackCityCenter;
        TerrainLayer[] cachedTerrainLayers;
        List<Vector3> activeFootprints;   // PlaceBuilding 当前写入的占地图（整图模式=cityFootprints，区块模式=当前区块）
        Material gmTrunkMat, gmCanopyMat, gmRockMat, gmBuildingMat, gmBuildingDarkMat, gmBushMat, gmBerryMat, gmBarrelMat, gmMedCrateMat, gmMedStripeMat;

        /// <summary>当前已加载区块数（调试/性能测试用）。</summary>
        public int LoadedChunkCount => chunks.Count;
        public int TotalChunkLoads { get; private set; }
        public int TotalChunkUnloads { get; private set; }
        /// <summary>最近一次区块生成耗时（毫秒，性能测试用）。</summary>
        public float LastChunkGenerateMs { get; private set; }
        public bool IsStreaming => streaming;
        public int ChunkCountX => chunkCountX;
        public int ChunkCountZ => chunkCountZ;

        /// <summary>流式无限模式软坐标上限（米）；整图模式为 0（不使用软上限，沿用 worldSize 边界）。</summary>
        public float SoftCoordinateLimit => streaming ? Mathf.Max(1000f, GameConfig.World.streamingSoftLimit) : 0f;

        /// <summary>区块流式统计（性能测试清单用）：区块/节点/障碍/剔除器计数。</summary>
        public string DebugStreamingStats()
        {
            int chunkNodes = 0;
            foreach (var c in chunks.Values) chunkNodes += c.nodes.Count;
            int enabledObs = 0;
            var obs = WorldObstacles.All;
            for (int i = 0; i < obs.Count; i++) if (obs[i].Enabled) enabledObs++;
            string chunkText = streaming ? $"{chunks.Count}(inf)" : $"{chunks.Count}/{chunkCountX * chunkCountZ}";
            return $"streaming={streaming} chunks={chunkText} loads={TotalChunkLoads} unloads={TotalChunkUnloads} " +
                   $"chunkNodes={chunkNodes} resourceNodes={ResourceNode.All.Count} obstacles={obs.Count}(enabled {enabledObs}) " +
                   $"cullerItems={(decorCuller != null ? decorCuller.TotalCount : 0)} harvestRecords={WorldModifications.HarvestCount} placedRecords={WorldModifications.PlacedCount}";
        }

        // 配置便捷读取（沿用原字段名）：尺寸/密度见 Resources/Configs/WorldGenConfig
        int worldSize => GameConfig.World.worldSize;
        float waterLevel => GameConfig.World.waterLevel;
        float maxTerrainHeight => GameConfig.World.maxTerrainHeight;

        Terrain terrain;
        TerrainData data;
        System.Random rng;

        Vector2 offElev, offMtn, offRiver, offLake, offMoist, offTemp, offCity, offDetail;

        static readonly Color GrassColor = new Color(0.30f, 0.46f, 0.22f);
        static readonly Color Grass2Color = new Color(0.24f, 0.40f, 0.19f);
        static readonly Color SandColor = new Color(0.80f, 0.70f, 0.44f);
        static readonly Color RockColor = new Color(0.42f, 0.43f, 0.46f);
        static readonly Color SnowColor = new Color(0.88f, 0.91f, 0.93f);
        static readonly Color DirtColor = new Color(0.42f, 0.33f, 0.23f);

        void Start()
        {
            int seed = GameManager.Instance != null ? GameManager.Instance.WorldSeed : Random.Range(1, int.MaxValue);
            Generate(seed);
        }

        void Update()
        {
            if (!IsReady || !streaming) return;
            CheckSoftCoordinateLimit();   // 浮点精度防护：超出软上限则限位 + 警告（限频）
            var cfg = GameConfig.World;
            streamTimer += Time.unscaledDeltaTime;
            if (streamTimer < Mathf.Max(0.05f, cfg.chunkUpdateInterval)) return;
            streamTimer = 0f;
            UpdateStreaming(StreamCenter(), false);
        }

        /// <summary>浮点精度防护：流式无限模式下基地车坐标超过软上限（±streamingSoftLimit）时，
        /// 把车钳回边界内并输出警告日志（限频 3 秒），防止坐标无限增长导致位移/碰撞抖动；不直接卡死游戏。</summary>
        void CheckSoftCoordinateLimit()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Vehicle == null) return;
            float limit = SoftCoordinateLimit;
            if (limit <= 0f) return;
            Vector3 p = gm.Vehicle.transform.position;
            if (Mathf.Abs(p.x) <= limit && Mathf.Abs(p.z) <= limit) return;

            p.x = Mathf.Clamp(p.x, -limit, limit);
            p.z = Mathf.Clamp(p.z, -limit, limit);
            gm.Vehicle.transform.position = p;

            if (Time.unscaledTime - lastSoftLimitWarnTime >= 3f)
            {
                lastSoftLimitWarnTime = Time.unscaledTime;
                Debug.LogWarning($"[TerrainGenerator] 基地车坐标超过流式软上限 ±{limit:F0} m（x={p.x:F0}, z={p.z:F0}）：已限制位置，避免浮点精度导致的位移/碰撞抖动。可在 WorldGenConfig.streamingSoftLimit 调整。");
            }
        }

        /// <summary>流式加载中心：玩家基地车（步行时仍以基地车为中心，符合"以基地车为中心"的流式加载）。</summary>
        Vector3 StreamCenter()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Vehicle != null) return gm.Vehicle.transform.position;
            var mode = PlayerModeController.Instance;
            if (mode != null) return mode.ActivePosition;
            return cachedSpawnPoint;
        }

        public void Generate(int seed)
        {
            IsReady = false;
            worldSeed = seed;
            rng = new System.Random(seed);
            offElev = RandomOffset();
            offMtn = RandomOffset();
            offRiver = RandomOffset();
            offLake = RandomOffset();
            offMoist = RandomOffset();
            offTemp = RandomOffset();
            offCity = RandomOffset();
            offDetail = RandomOffset();

            CleanupWorldObjects();
            WorldObstacles.Clear();
            cityFootprints.Clear();
            WorldModifications.Clear();
            streamTimer = 0f;

            var wcfg = GameConfig.World;
            streaming = wcfg.chunkStreaming;

            if (streaming)
            {
                // 流式无限模式：不设世界边界（chunkCountX/Z = 0 表示无边界），可在任意方向无限生成区块
                chunkCountX = 0;
                chunkCountZ = 0;
                EnsureSharedMaterials();
                ComputeCityFallback();
                ComputeChunkSpawnPoint();
                BuildWater();
                UpdateStreaming(cachedSpawnPoint, true);   // 初始加载出生点周围区块（一次性）
                // 出生点若落在障碍（树/岩石）内，推出到空地
                var sp = cachedSpawnPoint;
                WorldObstacles.PushOut(ref sp, 4f);
                sp.y = SampleHeight(sp);
                cachedSpawnPoint = sp;
                IsReady = true;
            }
            else
            {
                BuildHeightmap();
                BuildAlphamap();
                BuildWater();
                ScatterDecor();
                BuildCity();
                PaintCityConcrete();   // 按实际建筑位置铺水泥地（噪声蒙版不足以覆盖兜底建城）
                ScatterProps();
                IsReady = true;
            }
        }

        /// <summary>已放置建筑的占地（x, z, 半径），供水泥地铺装使用。</summary>
        readonly List<Vector3> cityFootprints = new List<Vector3>();

        /// <summary>在废墟建筑周边把地形混权重改为水泥地（边缘平滑淡出）。</summary>
        void PaintCityConcrete()
        {
            if (cityFootprints.Count == 0 || data == null) return;
            int res = data.alphamapResolution;
            var maps = data.GetAlphamaps(0, 0, res, res);
            int layers = data.alphamapLayers;
            if (layers < 6) return;

            foreach (var fp in cityFootprints)
            {
                float radius = Mathf.Max(4f, fp.z);
                int cx = Mathf.RoundToInt(fp.x / worldSize * (res - 1));
                int cz = Mathf.RoundToInt(fp.y / worldSize * (res - 1));
                int r = Mathf.Max(1, Mathf.CeilToInt(radius / worldSize * (res - 1)));

                for (int dz = -r; dz <= r; dz++)
                {
                    int z = cz + dz;
                    if (z < 0 || z >= res) continue;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = cx + dx;
                        if (x < 0 || x >= res) continue;
                        float d = Mathf.Sqrt(dx * dx + dz * dz) / r;
                        if (d > 1f) continue;
                        float w = Smooth01((1f - d) / 0.4f);
                        if (w <= 0f) continue;

                        float others = 0f;
                        for (int i = 0; i < 5; i++) others += maps[z, x, i];
                        if (others > 0.0001f)
                        {
                            float scale = (1f - w) / others;
                            for (int i = 0; i < 5; i++) maps[z, x, i] *= scale;
                        }
                        maps[z, x, 5] = w;
                    }
                }
            }
            data.SetAlphamaps(0, 0, maps);
        }

        Vector2 RandomOffset()
        {
            return new Vector2((float)rng.NextDouble() * 4096f, (float)rng.NextDouble() * 4096f);
        }

        // ---- 噪声 ----

        /// <summary>0..1 分形（fBm）噪声。</summary>
        float Fbm01(float nx, float nz, Vector2 off, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            float x = nx + off.x, z = nz + off.y;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x, z) * amp;
                norm += amp;
                amp *= gain;
                x *= lacunarity;
                z *= lacunarity;
            }
            return sum / norm;
        }

        static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>计算归一化坐标 (nx,nz ∈ 0..1) 处的世界高度（米）。</summary>
        float HeightAt(float nx, float nz)
        {
            var cfg = GameConfig.World;
            float e = Fbm01(nx * 3.0f, nz * 3.0f, offElev, 5);
            float mtn = Smooth01((Fbm01(nx * 1.15f, nz * 1.15f, offMtn, 3) - 0.52f) / 0.20f);
            float h = cfg.waterLevel + 2f + e * 9f + Mathf.Pow(e, 1.6f) * mtn * 68f;

            // 河流：脊形噪声的窄带，穿山形成峡谷水道
            float riv = 1f - Mathf.Abs(2f * Fbm01(nx * 2.3f, nz * 2.3f, offRiver, 3) - 1f);
            float riverMask = Smooth01((riv - 0.87f) / 0.08f);
            // 湖泊：低频区块
            float lakeMask = Smooth01((Fbm01(nx * 1.35f, nz * 1.35f, offLake, 2) - 0.75f) / 0.05f);

            h = Mathf.Lerp(h, cfg.waterLevel - 4.5f, Mathf.Max(riverMask * 0.92f, lakeMask * 0.85f));
            return Mathf.Clamp(h, 0f, cfg.maxTerrainHeight);
        }

        // ---- 高度图 ----

        void BuildHeightmap()
        {
            var cfg = GameConfig.World;
            int res = cfg.heightmapResolution;
            float[,] heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                float nz = z / (float)(res - 1);
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1);
                    heights[z, x] = HeightAt(nx, nz) / cfg.maxTerrainHeight;
                }
            }

            if (data == null) data = new TerrainData();
            data.heightmapResolution = res;
            data.size = new Vector3(cfg.worldSize, cfg.maxTerrainHeight, cfg.worldSize);
            data.SetHeights(0, 0, heights);

            if (terrain == null)
            {
                var terrainGO = Terrain.CreateTerrainGameObject(data);
                terrainGO.name = "GeneratedTerrain";
                terrainGO.transform.SetParent(transform, false);
                terrainGO.transform.localPosition = Vector3.zero;
                terrain = terrainGO.GetComponent<Terrain>();
            }
            else
            {
                terrain.terrainData = data;
            }
        }

        // ---- 生态贴图 ----

        void BuildAlphamap()
        {
            var cfg = GameConfig.World;
            int res = cfg.alphamapResolution;
            data.terrainLayers = GetTerrainLayers();

            float[,,] alphas = new float[res, res, 6];
            for (int z = 0; z < res; z++)
            {
                float nz = z / (float)(res - 1);
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1);
                    float h = HeightAt(nx, nz);
                    ComputeEcoWeights(nx, nz, h, out float wGrass, out float wDesert, out float wRock, out float wSnow, out float wDirt, out float wConcrete);
                    alphas[z, x, 0] = wGrass;
                    alphas[z, x, 1] = wDesert;
                    alphas[z, x, 2] = wRock;
                    alphas[z, x, 3] = wSnow;
                    alphas[z, x, 4] = wDirt;
                    alphas[z, x, 5] = wConcrete;
                }
            }
            data.SetAlphamaps(0, 0, alphas);
        }

        /// <summary>六层地形层（美术 PBR TerrainLayer 优先，缺失时回退程序化纯色层）。缓存复用。</summary>
        TerrainLayer[] GetTerrainLayers()
        {
            if (cachedTerrainLayers != null) return cachedTerrainLayers;

            // 地形层优先用美术 PBR 资产（Resources/TerrainLayers，含 albedo/normal/mask）；
            // 缺失时回退程序化纯色层，保证永远可运行。
            // 注意：Unity 地形不使用普通材质，必须用 TerrainLayer。
            string[] names = { "grass", "desert", "rock", "snow", "dirt", "concrete" };
            // 平铺尺寸取 chunkSize(128) 的约数，保证区块之间纹理平铺连续（无接缝）
            float[] tiles = { 16f, 32f, 16f, 32f, 16f, 16f };
            Color[] fa = { GrassColor, SandColor, RockColor, SnowColor, DirtColor, new Color(0.45f, 0.45f, 0.46f) };
            Color[] fb = { Grass2Color, SandColor * 0.92f, RockColor * 0.9f, SnowColor * 0.96f, DirtColor * 0.9f, new Color(0.40f, 0.40f, 0.41f) };
            var layers = new TerrainLayer[6];
            for (int i = 0; i < layers.Length; i++)
            {
                var art = Resources.Load<TerrainLayer>("TerrainLayers/layer_terrain_" + names[i]);
                if (art != null) { layers[i] = art; continue; }
                var l = new TerrainLayer();
                l.diffuseTexture = MakeSplatTexture(fa[i], fb[i], i + 1);
                l.tileSize = new Vector2(tiles[i], tiles[i]);
                layers[i] = l;
            }
            cachedTerrainLayers = layers;
            return layers;
        }

        /// <summary>按归一化坐标 (nx,nz) 与高度 h 计算六层生态权重（整图/区块生态贴图共用）。</summary>
        void ComputeEcoWeights(float nx, float nz, float h, out float wGrass, out float wDesert, out float wRock, out float wSnow, out float wDirt, out float wConcrete)
        {
            var cfg = GameConfig.World;
            float moist = Fbm01(nx * 2.8f, nz * 2.8f, offMoist, 3);
            float temp = Fbm01(nx * 1.9f, nz * 1.9f, offTemp, 3);

            // 废墟城市水泥地：与 BuildCity 使用同一城市噪声场，地面铺装与建筑分布一致
            float city = Fbm01(nx * 1.3f, nz * 1.3f, offCity, 3);
            wConcrete = Smooth01((city - 0.66f) / 0.08f)
                * Smooth01((34f - h) / 6f)
                * Smooth01((h - (cfg.waterLevel + 3f)) / 3f);

            // 沙漠：干且热
            wDesert = Smooth01((0.40f - moist) / 0.10f) * Smooth01((temp - 0.42f) / 0.12f);
            // 寒地雪原 / 高海拔雪顶
            wSnow = Mathf.Max(Smooth01((0.34f - temp) / 0.10f), Smooth01((h - 58f) / 10f));
            wConcrete *= 1f - wSnow;
            // 山地岩壁
            wRock = Smooth01((h - 40f) / 12f) * (1f - wSnow) * (1f - wConcrete);
            // 岸滩沙
            float wShore = Smooth01((cfg.waterLevel + 2.4f - h) / 1.7f) * (1f - wSnow) * (1f - wConcrete);
            // 草原裸土斑
            wDirt = Smooth01((Fbm01(nx * 9f, nz * 9f, offDetail, 2) - 0.60f) / 0.14f)
                * (1f - wDesert) * (1f - wSnow) * (1f - wRock) * (1f - wConcrete);

            wGrass = 1f - wDesert - wSnow - wRock - wShore - wDirt - wConcrete;
            if (wGrass < 0f) wGrass = 0f;

            wDesert = Mathf.Clamp01(wDesert + wShore * 0.9f);
        }

        Texture2D MakeSplatTexture(Color a, Color b, int seedVariant)
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var trng = new System.Random((int)offElev.x * 31 + seedVariant);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float t = (float)trng.NextDouble();
                px[i] = Color.Lerp(a, b, t * 0.6f);
            }
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        // ---- 水体 ----

        void BuildWater()
        {
            var cfg = GameConfig.World;
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            Object.Destroy(water.GetComponent<MeshCollider>());
            water.transform.SetParent(transform, false);
            waterTransform = water.transform;
            if (streaming)
            {
                // 流式无限模式：水面跟随基地车（在 UpdateStreaming 中更新位置），跨度 2×worldSize 覆盖加载半径外可见范围
                water.transform.localPosition = new Vector3(cachedSpawnPoint.x, cfg.waterLevel, cachedSpawnPoint.z);
                water.transform.localScale = new Vector3(cfg.worldSize / 5f, 1f, cfg.worldSize / 5f);
            }
            else
            {
                water.transform.localPosition = new Vector3(cfg.worldSize * 0.5f, cfg.waterLevel, cfg.worldSize * 0.5f);
                water.transform.localScale = new Vector3(cfg.worldSize / 10f, 1f, cfg.worldSize / 10f);
            }

            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.18f, 0.38f, 0.55f, 0.62f);
            SetTransparent(mat);
            water.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void SetTransparent(Material mat)
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
        }

        // ---- 灰盒装饰 ----

        void ScatterDecor()
        {
            var decorRoot = new GameObject("Decor");
            decorRoot.transform.SetParent(transform, false);

            EnsureSharedMaterials();
            Material trunkMat = gmTrunkMat;
            Material canopyMat = gmCanopyMat;
            Material rockMat = gmRockMat;

            var wcfg = GameConfig.World;
            int trees = 0, rocks = 0;
            for (int i = 0; i < wcfg.decorAttempts && (trees < wcfg.maxTrees || rocks < wcfg.maxRocks); i++)
            {
                Vector3 p = new Vector3(
                    (float)rng.NextDouble() * wcfg.worldSize, 0f,
                    (float)rng.NextDouble() * wcfg.worldSize);
                float h = SampleHeight(p);
                if (h <= wcfg.waterLevel + 2.6f) continue;

                bool desert = IsDesertAt(p);
                bool snow = IsSnowAt(p, h);

                // 平缓处才放置
                float h2 = SampleHeight(p + Vector3.right * 3f);
                if (Mathf.Abs(h2 - h) > 2.8f) continue;

                if (!desert && !snow && h < 42f)
                {
                    if (trees >= wcfg.maxTrees) continue;
                    SpawnTree(p, h, decorRoot.transform, trunkMat, canopyMat);
                    trees++;
                }
                else
                {
                    if (rocks >= wcfg.maxRocks) continue;
                    SpawnRock(p, h, decorRoot.transform, rockMat);
                    rocks++;
                }
            }

            // 注意：decorRoot（树木/岩石）不做 StaticBatchingUtility.Combine——
            // 真实树木模型会被烘成数万面的巨型合并网格，内存暴涨；
            // 改为依赖 视锥剔除 + DecorCuller 距离剔除 + 材质 GPU Instancing。
        }

        /// <summary>湿度/温度判定：是否为沙漠区（供怪物生成等系统查询）。</summary>
        public bool IsDesertAt(Vector3 p)
        {
            float nx = p.x / worldSize, nz = p.z / worldSize;
            float moist = Fbm01(nx * 2.8f, nz * 2.8f, offMoist, 3);
            float temp = Fbm01(nx * 1.9f, nz * 1.9f, offTemp, 3);
            return moist < 0.40f && temp > 0.42f;
        }

        /// <summary>是否为雪原/高海拔雪区（供怪物生成等系统查询）。</summary>
        public bool IsSnowAt(Vector3 p, float h)
        {
            float nx = p.x / worldSize, nz = p.z / worldSize;
            float temp = Fbm01(nx * 1.9f, nz * 1.9f, offTemp, 3);
            return temp < 0.34f || h > 58f;
        }

        void SpawnTree(Vector3 p, float h, Transform parent, Material trunkMat, Material canopyMat)
        {
            float scale = 0.8f + (float)rng.NextDouble() * 0.9f;
            var def = GameConfig.World.GetNodeDef(ResourceType.Wood);
            int amt = def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1));
            float yaw = (float)rng.NextDouble() * 360f;

            // 优先使用美术树木模型（Canopy / Trunk / Stump 三节点），支持分段破坏
            var model = (AssetQuality.LowPoly && treeLowModel != null) ? treeLowModel : treeHighModel;
            if (model != null)
            {
                // 用容器承载位置/朝向/缩放：模型实例必须保留自身根旋转（FBX 的轴向转换），
                // 直接改模型根的 localRotation 会让树躺倒。
                var container = new GameObject("Tree");
                container.transform.SetParent(parent, false);
                container.transform.localPosition = new Vector3(p.x, h, p.z);
                container.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                container.transform.localScale = Vector3.one * scale;

                var tree = Instantiate(model, container.transform);
                tree.name = "Model";
                tree.transform.localPosition = Vector3.zero;
                tree.transform.localScale = Vector3.one;   // 保留 FBX 根旋转

                AssignPartMaterial(tree.transform, "Stump", treeStumpMat);
                AssignPartMaterial(tree.transform, "Trunk", treeTrunkMat);
                AssignPartMaterial(tree.transform, "Canopy", treeCanopyMat);

                var obstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), 0.45f * scale, 4.5f * scale, false);

                var node = container.AddComponent<ResourceNode>();
                node.Init(ResourceType.Wood, amt, def.respawnGameHours, true);
                var canopyT = FindDeep(tree.transform, "Canopy");
                var trunkT = FindDeep(tree.transform, "Trunk");
                node.canopyVisual = canopyT != null ? canopyT.gameObject : null;
                node.trunkVisual = trunkT != null ? trunkT.gameObject : null;
                node.obstacle = obstacle;
                node.ApplyInitialStages();

                // 距离剔除注册（远处隐藏，降低绘制开销）
                if (decorCuller == null)
                {
                    decorCuller = gameObject.GetComponent<DecorCuller>();
                    if (decorCuller == null) decorCuller = gameObject.AddComponent<DecorCuller>();
                }
                decorCuller.Register(container, node);
                return;
            }

            // ---- 灰盒回退 ----
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk.name = "Tree";
            trunk.transform.SetParent(parent, false);
            trunk.transform.localPosition = new Vector3(p.x, h + 1.5f * scale, p.z);
            trunk.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            trunk.transform.localScale = new Vector3(0.55f * scale, 3f * scale, 0.55f * scale);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
            trunk.isStatic = true;
            Object.Destroy(trunk.GetComponent<Collider>());

            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.name = "TreeCanopy";
            canopy.transform.SetParent(trunk.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 1.55f * scale, 0f);
            canopy.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 40f, 0f);
            canopy.transform.localScale = new Vector3(2.3f * scale, 2.4f * scale, 2.3f * scale);
            canopy.GetComponent<MeshRenderer>().sharedMaterial = canopyMat;
            canopy.isStatic = true;
            Object.Destroy(canopy.GetComponent<Collider>());

            var grayObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), 0.7f * scale, 3f * scale, false);

            // 资源节点：木材
            var grayNode = trunk.AddComponent<ResourceNode>();
            grayNode.Init(ResourceType.Wood, amt, def.respawnGameHours, def.hideWhenDepleted);
            grayNode.obstacle = grayObstacle;
        }

        /// <summary>给模型子节点指定材质（按契约名找 MeshRenderer）。</summary>
        static void AssignPartMaterial(Transform root, string nodeName, Material mat)
        {
            if (mat == null) return;
            var t = FindDeep(root, nodeName);
            if (t == null) return;
            var r = t.GetComponentInChildren<MeshRenderer>();
            if (r == null) return;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            // 树木为静态装饰：标记静态以便合批
            t.gameObject.isStatic = true;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        DecorCuller EnsureCuller()
        {
            if (decorCuller == null)
            {
                decorCuller = gameObject.GetComponent<DecorCuller>();
                if (decorCuller == null) decorCuller = gameObject.AddComponent<DecorCuller>();
            }
            return decorCuller;
        }

        /// <summary>
        /// 从变体集合随机实例化一个模型（容器承载位置/朝向/缩放，模型保留自身根旋转）。
        /// 返回容器（失败返回 null）；radius 为模型占地半径（米，已含缩放）。
        /// </summary>
        GameObject SpawnVariantModel(ModelVariantSet set, Vector3 pos, float yaw, float scale, Transform parent, string objName, out float radius, out float height)
        {
            radius = 0.5f;
            height = 0.5f;
            if (set == null || !set.HasModels) return null;

            int idx = set.Count == 1 ? 0 : rng.Next(0, set.Count);
            var low = (set.lowModels != null && idx < set.lowModels.Length) ? set.lowModels[idx] : null;
            var model = (AssetQuality.LowPoly && low != null) ? low : set.highModels[idx];
            if (model == null) return null;

            var container = new GameObject(objName);
            container.transform.SetParent(parent, false);
            container.transform.localPosition = pos;
            container.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            container.transform.localScale = Vector3.one * scale;

            var inst = Instantiate(model, container.transform);
            inst.name = "Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localScale = Vector3.one;   // 保留 FBX 根旋转

            var mat = (set.materials != null && idx < set.materials.Length) ? set.materials[idx] : null;
            if (mat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }

            // 碰撞半径：优先使用烘焙的碰撞轮廓（CollisionFootprint：清理后的 XZ 凸包最小外接圆，贴合轮廓四角）；
            // 缺少烘焙资产时回退到按模型根旋转校正的包围盒 XZ 半对角估算（不再直接用未校正轴向的 bounds.size）
            float modelRadius;
            if (CollisionFootprints.TryGet(model, out var footprint) && footprint.circleRadius > 0f)
                modelRadius = footprint.circleRadius;
            else
                modelRadius = CollisionFootprints.EstimateRadiusFromBounds(model);
            radius = modelRadius * scale;

            // 高度（已含容器缩放）：取渲染包围盒 Y 尺寸，供障碍高度/低矮障碍判定使用
            var rend = inst.GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                float bh = rend.bounds.size.y;
                if (bh > 0.01f) height = bh;
            }
            return container;
        }

        void SpawnRock(Vector3 p, float h, Transform parent, Material mat)
        {
            var def = GameConfig.World.GetNodeDef(ResourceType.Stone);
            int amt = def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1));

            // 优先使用美术模型（3 变体随机选一）
            if (rockSet != null && rockSet.HasModels)
            {
                float mscale = 0.85f + (float)rng.NextDouble() * 0.4f;
                float yaw = (float)rng.NextDouble() * 360f;
                var rockGo = SpawnVariantModel(rockSet, new Vector3(p.x, h, p.z), yaw, mscale, parent, "Rock", out float radius, out float rockH);
                if (rockGo != null)
                {
                    // 岩石属于环境静态小物件（低矮障碍候选）：带高度与 LowObstacle 标记，车辆越野探测按高度判定可否碾过
                    var rockObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), radius * 0.9f, rockH, true);
                    // 资源节点：石材（岩石本体保留，采尽后等待刷新）
                    var node = rockGo.AddComponent<ResourceNode>();
                    node.Init(ResourceType.Stone, amt, def.respawnGameHours, def.hideWhenDepleted);
                    node.obstacle = rockObstacle;
                    EnsureCuller().Register(rockGo, node);
                    return;
                }
            }

            // ---- 灰盒回退 ----
            {
                float scale = 0.7f + (float)rng.NextDouble() * 1.6f;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "Rock";
                rock.transform.SetParent(parent, false);
                rock.transform.localPosition = new Vector3(p.x, h + scale * 0.35f, p.z);
                rock.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 25f);
                rock.transform.localScale = new Vector3(scale, scale * 0.8f, scale);
                rock.GetComponent<MeshRenderer>().sharedMaterial = mat;
                rock.isStatic = true;
                Object.Destroy(rock.GetComponent<Collider>());

                var rockObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), 0.75f * scale, scale * 0.8f, true);

                var node = rock.AddComponent<ResourceNode>();
                node.Init(ResourceType.Stone, amt, def.respawnGameHours, def.hideWhenDepleted);
                node.obstacle = rockObstacle;
            }
        }

        void BuildCity()
        {
            var cityRoot = new GameObject("RuinedCity");
            cityRoot.transform.SetParent(transform, false);

            EnsureSharedMaterials();
            Material buildingMat = gmBuildingMat;
            Material buildingDarkMat = gmBuildingDarkMat;
            activeFootprints = cityFootprints;

            int built = 0;
            var wcfg = GameConfig.World;
            int wsize = wcfg.worldSize;
            int maxBuildings = wcfg.maxBuildings;
            const int cell = 26;
            const float cityThreshold = 0.70f;

            // 记录"城市噪声最高且地形合格"的候选点，用于兜底
            Vector3 bestPos = new Vector3(-1f, 0f, -1f);
            float bestNoise = -1f;

            for (int cx = cell; cx < wsize - cell && built < maxBuildings; cx += cell)
            {
                for (int cz = cell; cz < wsize - cell && built < maxBuildings; cz += cell)
                {
                    Vector3 p = new Vector3(
                        cx + (float)rng.NextDouble() * 14f, 0f,
                        cz + (float)rng.NextDouble() * 14f);
                    float city = Fbm01(p.x / wsize * 1.3f, p.z / wsize * 1.3f, offCity, 3);
                    float h = SampleHeight(p);
                    bool terrainOk = CityTerrainOk(p, h);

                    if (terrainOk && city > bestNoise)
                    {
                        bestNoise = city;
                        bestPos = p;
                    }

                    if (!terrainOk || city < cityThreshold) continue;
                    PlaceBuilding(p, h, cityRoot.transform, buildingMat, buildingDarkMat);
                    built++;
                }
            }

            // 兜底：本世界噪声峰值未达阈值时，围绕最佳候选点强制生成一座小城
            if (built == 0)
            {
                if (bestNoise < 0f)
                {
                    // 极端情况：任何候选都不合格，则全图找一个平坦高地
                    for (int cx = cell; cx < worldSize - cell && bestNoise < 0f; cx += cell * 2)
                    {
                        for (int cz = cell; cz < worldSize - cell && bestNoise < 0f; cz += cell * 2)
                        {
                            Vector3 p = new Vector3(cx, 0f, cz);
                            float h = SampleHeight(p);
                            if (CityTerrainOk(p, h)) { bestPos = p; bestNoise = 0f; }
                        }
                    }
                }

                for (int dx = -2; dx <= 2 && built < 10; dx++)
                {
                    for (int dz = -2; dz <= 2 && built < 10; dz++)
                    {
                        Vector3 p = new Vector3(
                            bestPos.x + dx * 20f + (float)rng.NextDouble() * 6f, 0f,
                            bestPos.z + dz * 20f + (float)rng.NextDouble() * 6f);
                        if (p.x < 20f || p.z < 20f || p.x > worldSize - 20f || p.z > worldSize - 20f) continue;
                        float h = SampleHeight(p);
                        if (!CityTerrainOk(p, h)) continue;
                        PlaceBuilding(p, h, cityRoot.transform, buildingMat, buildingDarkMat);
                        built++;
                    }
                }
            }

            // 注意：cityRoot 不做 StaticBatchingUtility.Combine——真实建筑模型（约2万面/栋）会被烘成巨型合并网格；
            // 改为依赖视锥剔除 + DecorCuller 距离剔除 + 材质 GPU Instancing。
        }

        bool CityTerrainOk(Vector3 p, float h)
        {
            if (h < waterLevel + 3f || h > 34f) return false;
            if (Mathf.Abs(SampleHeight(p + Vector3.right * 8f) - h) > 1.6f) return false;
            if (Mathf.Abs(SampleHeight(p + Vector3.forward * 8f) - h) > 1.6f) return false;
            return true;
        }

        void PlaceBuilding(Vector3 p, float h, Transform parent, Material buildingMat, Material buildingDarkMat)
        {
            var def = GameConfig.World.GetNodeDef(ResourceType.Steel);
            int amt = def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1));

            // 优先使用美术模型（3 变体随机选一）
            if (buildingSet != null && buildingSet.HasModels)
            {
                float mscale = 0.9f + (float)rng.NextDouble() * 0.25f;
                float yaw = (float)rng.NextDouble() * 360f;
                var bGo = SpawnVariantModel(buildingSet, new Vector3(p.x, h, p.z), yaw, mscale, parent, "RuinedBuilding", out float radius, out float bH);
                if (bGo != null)
                {
                    // 建筑为实体障碍（非低矮）：低矮标记 false，任何高度都阻挡
                    var buildingObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), radius, bH, false);
                    // 记录占地：建筑半径 + 6m 铺水泥地（整图模式写 cityFootprints，区块模式写当前区块占地图）
                    if (activeFootprints != null) activeFootprints.Add(new Vector3(p.x, p.z, radius + 6f));

                    // 资源节点：废墟钢材（建筑保留，采尽后等待刷新）；采集距离按障碍半径扩展
                    var node = bGo.AddComponent<ResourceNode>();
                    node.Init(ResourceType.Steel, amt, def.respawnGameHours, def.hideWhenDepleted, radius);
                    node.obstacle = buildingObstacle;
                    EnsureCuller().Register(bGo, node);

                    // 医疗箱：部分废墟旁（放在建筑体积之外）
                    if (rng.NextDouble() < 0.3) SpawnMedCrate(p, h, parent, radius * 2f);
                    return;
                }
            }

            // ---- 灰盒回退 ----
            {
                float sx = 5f + (float)rng.NextDouble() * 6f;
                float sz = 5f + (float)rng.NextDouble() * 6f;
                float sy = 3.5f + (float)rng.NextDouble() * 6.5f;
                if ((float)rng.NextDouble() < 0.25f) sy *= 0.35f;   // 部分倒塌的矮楼

                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "RuinedBuilding";
                b.transform.SetParent(parent, false);
                b.transform.localPosition = new Vector3(p.x, h + sy * 0.5f - 0.3f, p.z);
                b.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                b.transform.localScale = new Vector3(sx, sy, sz);
                b.GetComponent<MeshRenderer>().sharedMaterial = (float)rng.NextDouble() < 0.5f ? buildingMat : buildingDarkMat;
                b.isStatic = true;
                Object.Destroy(b.GetComponent<Collider>());

                var buildingObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), Mathf.Max(sx, sz) * 0.62f, sy, false);
                if (activeFootprints != null) activeFootprints.Add(new Vector3(p.x, p.z, Mathf.Max(sx, sz) * 0.62f + 6f));

                var node = b.AddComponent<ResourceNode>();
                node.Init(ResourceType.Steel, amt, def.respawnGameHours, def.hideWhenDepleted, Mathf.Max(sx, sz) * 0.62f);
                node.obstacle = buildingObstacle;

                if (rng.NextDouble() < 0.3) SpawnMedCrate(p, h, parent, sx);
            }
        }

        void SpawnMedCrate(Vector3 p, float h, Transform parent, float buildingHalfWidth)
        {
            EnsureSharedMaterials();
            // 放在建筑外围（体积之外8米），避免被建筑节点的扩展采集距离遮蔽
            float offset = buildingHalfWidth * 0.5f + 8f;
            Vector3 cp = new Vector3(p.x + offset, h, p.z + (float)rng.NextDouble() * 8f - 4f);
            var def = GameConfig.World.GetNodeDef(ResourceType.Medicine);
            int amt = def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1));

            // 优先使用美术模型
            if (medCrateSet != null && medCrateSet.HasModels)
            {
                float yaw = (float)rng.NextDouble() * 360f;
                var crateGo = SpawnVariantModel(medCrateSet, cp, yaw, 1f, parent, "MedCrate", out float radius, out float cH);
                if (crateGo != null)
                {
                    var crateObstacle = WorldObstacles.Register(new Vector3(cp.x, h, cp.z), radius, cH, true);
                    var node = crateGo.AddComponent<ResourceNode>();
                    node.Init(ResourceType.Medicine, amt, def.respawnGameHours, def.hideWhenDepleted);
                    node.obstacle = crateObstacle;
                    EnsureCuller().Register(crateGo, node);
                    return;
                }
            }

            // ---- 灰盒回退 ----
            {
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "MedCrate";
                crate.transform.SetParent(parent, false);
                crate.transform.localPosition = cp;
                crate.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                crate.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
                crate.GetComponent<MeshRenderer>().sharedMaterial = gmMedCrateMat;
                crate.isStatic = true;
                Object.Destroy(crate.GetComponent<Collider>());

                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "MedStripe";
                stripe.transform.SetParent(crate.transform, false);
                stripe.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                stripe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                stripe.transform.localScale = new Vector3(1.02f, 0.22f, 1.02f);
                stripe.GetComponent<MeshRenderer>().sharedMaterial = gmMedStripeMat;
                stripe.isStatic = true;
                Object.Destroy(stripe.GetComponent<Collider>());

                var crateObstacle = WorldObstacles.Register(new Vector3(cp.x, h, cp.z), 0.5f, 0.7f, true);

                var node = crate.AddComponent<ResourceNode>();
                node.Init(ResourceType.Medicine, amt, def.respawnGameHours, def.hideWhenDepleted);
                node.obstacle = crateObstacle;
            }
        }

        // ---- 灰盒采集道具 ----

        void ScatterProps()
        {
            var propsRoot = new GameObject("Props");
            propsRoot.transform.SetParent(transform, false);

            EnsureSharedMaterials();
            Material bushMat = gmBushMat;
            Material berryMat = gmBerryMat;
            Material barrelMat = gmBarrelMat;

            var pcfg = GameConfig.World;
            int bushes = 0, barrels = 0;
            for (int i = 0; i < pcfg.propAttempts && (bushes < pcfg.maxBerryBushes || barrels < pcfg.maxFuelBarrels); i++)
            {
                Vector3 p = new Vector3(
                    (float)rng.NextDouble() * worldSize, 0f,
                    (float)rng.NextDouble() * worldSize);
                float h = SampleHeight(p);
                if (h <= waterLevel + 2.6f) continue;

                float h2 = SampleHeight(p + Vector3.right * 3f);
                if (Mathf.Abs(h2 - h) > 2.5f) continue;

                bool grassArea = !IsDesertAt(p) && !IsSnowAt(p, h) && h < 42f;
                if (grassArea && bushes < pcfg.maxBerryBushes)
                {
                    var foodDef = GameConfig.World.GetNodeDef(ResourceType.Food);
                    int foodAmt = foodDef.amountMin + (int)(rng.NextDouble() * (foodDef.amountMax - foodDef.amountMin + 1));

                    // 优先使用美术模型（浆果丛无碰撞，与灰盒版一致）
                    if (berryBushSet != null && berryBushSet.HasModels)
                    {
                        float yaw = (float)rng.NextDouble() * 360f;
                        var bushGo = SpawnVariantModel(berryBushSet, new Vector3(p.x, h, p.z), yaw, 1f, propsRoot.transform, "BerryBush", out float radius, out float _);
                        if (bushGo != null)
                        {
                            var node = bushGo.AddComponent<ResourceNode>();
                            node.Init(ResourceType.Food, foodAmt, foodDef.respawnGameHours, foodDef.hideWhenDepleted);
                            EnsureCuller().Register(bushGo, node);
                            bushes++;
                            continue;
                        }
                    }

                    // ---- 灰盒回退：灌木 + 红色浆果块 ----
                    var bush = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bush.name = "BerryBush";
                    bush.transform.SetParent(propsRoot.transform, false);
                    bush.transform.localPosition = new Vector3(p.x, h + 0.5f, p.z);
                    bush.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    bush.transform.localScale = new Vector3(1.3f, 1.0f, 1.3f);
                    bush.GetComponent<MeshRenderer>().sharedMaterial = bushMat;
                    bush.isStatic = true;
                    Object.Destroy(bush.GetComponent<Collider>());

                    var berry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    berry.name = "Berries";
                    berry.transform.SetParent(bush.transform, false);
                    berry.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                    berry.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 60f, 0f);
                    berry.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);
                    berry.GetComponent<MeshRenderer>().sharedMaterial = berryMat;
                    berry.isStatic = true;
                    Object.Destroy(berry.GetComponent<Collider>());

                    var node2 = bush.AddComponent<ResourceNode>();
                    node2.Init(ResourceType.Food, foodAmt, foodDef.respawnGameHours, foodDef.hideWhenDepleted);
                    bushes++;
                }
                else if (barrels < pcfg.maxFuelBarrels)
                {
                    var fuelDef = GameConfig.World.GetNodeDef(ResourceType.Fuel);
                    int fuelAmt = fuelDef.amountMin + (int)(rng.NextDouble() * (fuelDef.amountMax - fuelDef.amountMin + 1));

                    // 优先使用美术模型
                    if (fuelBarrelSet != null && fuelBarrelSet.HasModels)
                    {
                        float yaw = (float)rng.NextDouble() * 360f;
                        var barrelGo = SpawnVariantModel(fuelBarrelSet, new Vector3(p.x, h, p.z), yaw, 1f, propsRoot.transform, "FuelBarrel", out float radius, out float barrelH);
                        if (barrelGo != null)
                        {
                            var barrelObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), radius * 0.9f, barrelH, true);
                            var node = barrelGo.AddComponent<ResourceNode>();
                            node.Init(ResourceType.Fuel, fuelAmt, fuelDef.respawnGameHours, fuelDef.hideWhenDepleted);
                            node.obstacle = barrelObstacle;
                            EnsureCuller().Register(barrelGo, node);
                            barrels++;
                            continue;
                        }
                    }

                    // ---- 灰盒回退：燃料桶 ----
                    var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    barrel.name = "FuelBarrel";
                    barrel.transform.SetParent(propsRoot.transform, false);
                    barrel.transform.localPosition = new Vector3(p.x, h + 0.45f, p.z);
                    barrel.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    barrel.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
                    barrel.GetComponent<MeshRenderer>().sharedMaterial = barrelMat;
                    barrel.isStatic = true;
                    Object.Destroy(barrel.GetComponent<Collider>());

                    var barrelObstacle2 = WorldObstacles.Register(new Vector3(p.x, h, p.z), 0.55f, 0.9f, true);

                    var node3 = barrel.AddComponent<ResourceNode>();
                    node3.Init(ResourceType.Fuel, fuelAmt, fuelDef.respawnGameHours, fuelDef.hideWhenDepleted);
                    node3.obstacle = barrelObstacle2;
                    barrels++;
                }
            }

            // 注意：propsRoot 不做 StaticBatchingUtility.Combine——真实模型会被烘成巨型合并网格；
            // 改为依赖视锥剔除 + DecorCuller 距离剔除 + 材质 GPU Instancing。
        }

        Material MakeMat(Color c)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            return m;
        }

        // ================= 区块流式加载 =================

        static long ChunkKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>区块种子：世界种子 + 区块坐标 → 同一区块每次重新生成结果完全一致。</summary>
        int ChunkSeed(int cx, int cz)
        {
            unchecked
            {
                int h = worldSeed;
                h = h * 73856093 ^ cx * 19349663 ^ cz * 83492791;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }

        Material EnsureMat(ref Material field, Color c)
        {
            if (field == null)
            {
                field = new Material(Shader.Find("Standard"));
                field.color = c;
            }
            return field;
        }

        /// <summary>共享材质（整图/区块模式共用，避免每个区块重复创建材质造成泄漏）。</summary>
        void EnsureSharedMaterials()
        {
            EnsureMat(ref gmTrunkMat, new Color(0.36f, 0.27f, 0.18f));
            EnsureMat(ref gmCanopyMat, new Color(0.16f, 0.34f, 0.15f));
            EnsureMat(ref gmRockMat, new Color(0.44f, 0.45f, 0.48f));
            EnsureMat(ref gmBuildingMat, new Color(0.40f, 0.41f, 0.44f));
            EnsureMat(ref gmBuildingDarkMat, new Color(0.30f, 0.31f, 0.34f));
            EnsureMat(ref gmBushMat, new Color(0.13f, 0.30f, 0.13f));
            EnsureMat(ref gmBerryMat, new Color(0.75f, 0.18f, 0.20f));
            EnsureMat(ref gmBarrelMat, new Color(0.80f, 0.35f, 0.10f));
            EnsureMat(ref gmMedCrateMat, new Color(0.92f, 0.92f, 0.94f));
            EnsureMat(ref gmMedStripeMat, new Color(0.85f, 0.15f, 0.2f));
        }

        /// <summary>预先扫描全局 26m 格点：判断噪声城市是否存在；不存在时记录确定性最佳兜底城市中心。</summary>
        void ComputeCityFallback()
        {
            const int cell = 26;
            float best = -1f;
            Vector3 bestPos = new Vector3(worldSize * 0.5f, 0f, worldSize * 0.5f);
            for (int cx = cell; cx < worldSize - cell; cx += cell)
            {
                for (int cz = cell; cz < worldSize - cell; cz += cell)
                {
                    float x = cx + cell * 0.5f, z = cz + cell * 0.5f;
                    float city = Fbm01(x / worldSize * 1.3f, z / worldSize * 1.3f, offCity, 3);
                    if (city > best) { best = city; bestPos = new Vector3(x, 0f, z); }
                }
            }
            fallbackCityCenter = bestPos;
            hasNoiseCity = best >= 0.70f;
        }

        /// <summary>区块模式出生点：与整图模式相同的选址规则（解析高度/法线，不依赖地形数据是否已加载）。</summary>
        void ComputeChunkSpawnPoint()
        {
            Vector3 c = new Vector3(worldSize * 0.5f, 0f, worldSize * 0.5f);
            for (int r = 0; r < worldSize / 2; r += 12)
            {
                int steps = Mathf.Max(1, r / 2);
                for (int a = 0; a < steps; a++)
                {
                    float angle = a * 360f / steps * Mathf.Deg2Rad;
                    Vector3 p = c + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                    if (p.x < 30f || p.z < 30f || p.x > worldSize - 30f || p.z > worldSize - 30f) continue;
                    float h = SampleHeight(p);
                    if (h < waterLevel + 3.5f || h > 30f) continue;
                    if (SampleNormal(p).y < 0.955f) continue;
                    cachedSpawnPoint = new Vector3(p.x, h, p.z);
                    return;
                }
            }
            cachedSpawnPoint = new Vector3(c.x, SampleHeight(c) + 2f, c.z);
        }

        void BuildChunkTerrain(ChunkInfo info, float x0, float z0)
        {
            var cfg = GameConfig.World;
            float cs = cfg.chunkSize;
            int res = Mathf.Clamp(cfg.chunkHeightmapResolution, 2, 129);
            float step = cs / (res - 1);

            // 从池中复用 Terrain + TerrainData（分辨率不变时 SetHeights/SetAlphamaps 原地更新，不新建内部纹理）
            ChunkTerrainPoolItem pooled = terrainPool.Count > 0 ? terrainPool.Pop() : null;
            TerrainData td;
            Terrain terrain;
            if (pooled != null)
            {
                td = pooled.data;
                terrain = pooled.terrain;
            }
            else
            {
                td = new TerrainData();
                var go = Terrain.CreateTerrainGameObject(td);
                go.name = "ChunkTerrain";
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one;
                terrain = go.GetComponent<Terrain>();
                terrain.drawInstanced = false;
            }

            td.heightmapResolution = res;
            td.size = new Vector3(cs, maxTerrainHeight, cs);
            float[,] heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                float wz = z0 + z * step;
                float nz = wz / worldSize;
                for (int x = 0; x < res; x++)
                {
                    float wx = x0 + x * step;
                    heights[z, x] = HeightAt(wx / worldSize, nz) / maxTerrainHeight;
                }
            }
            td.SetHeights(0, 0, heights);
            td.terrainLayers = GetTerrainLayers();

            terrain.transform.localPosition = new Vector3(x0, 0f, z0);
            // 禁用 basemap（低分辨率远景贴图）：区块地形对象池复用/新建后 basemap 需异步重建，
            // 期间远景会闪现棋盘格抖动；直接走 splat 渲染即可（区块加载半径有限，开销可控）。
            terrain.basemapDistance = 0f;
            terrain.gameObject.SetActive(true);

            info.data = td;
            info.terrain = terrain;
        }

        void BuildChunkAlphamap(ChunkInfo info, float x0, float z0, List<Vector3> footprints)
        {
            var cfg = GameConfig.World;
            float cs = cfg.chunkSize;
            int res = Mathf.Clamp(cfg.chunkAlphamapResolution, 16, 256);
            float texel = cs / res;   // 按 Unity 生态贴图纹素中心采样：wx = x0 + (x + 0.5) * texel

            float[,,] alphas = new float[res, res, 6];
            for (int z = 0; z < res; z++)
            {
                float wz = z0 + (z + 0.5f) * texel;
                float nz = wz / worldSize;
                for (int x = 0; x < res; x++)
                {
                    float wx = x0 + (x + 0.5f) * texel;
                    float nx = wx / worldSize;
                    float h = HeightAt(nx, nz);
                    ComputeEcoWeights(nx, nz, h, out float wGrass, out float wDesert, out float wRock, out float wSnow, out float wDirt, out float wConcrete);
                    alphas[z, x, 0] = wGrass;
                    alphas[z, x, 1] = wDesert;
                    alphas[z, x, 2] = wRock;
                    alphas[z, x, 3] = wSnow;
                    alphas[z, x, 4] = wDirt;
                    alphas[z, x, 5] = wConcrete;
                }
            }

            // 按建筑实际占地铺水泥地（同整图模式 PaintCityConcrete，只是限定在本区块纹素范围）
            if (footprints != null && footprints.Count > 0)
            {
                for (int f = 0; f < footprints.Count; f++)
                {
                    Vector3 fp = footprints[f];
                    float radius = Mathf.Max(4f, fp.z);
                    int tx0 = Mathf.Max(0, Mathf.FloorToInt((fp.x - radius - x0) / texel - 0.5f));
                    int tx1 = Mathf.Min(res - 1, Mathf.CeilToInt((fp.x + radius - x0) / texel - 0.5f));
                    int tz0 = Mathf.Max(0, Mathf.FloorToInt((fp.y - radius - z0) / texel - 0.5f));
                    int tz1 = Mathf.Min(res - 1, Mathf.CeilToInt((fp.y + radius - z0) / texel - 0.5f));
                    for (int z = tz0; z <= tz1; z++)
                    {
                        float wz = z0 + (z + 0.5f) * texel;
                        for (int x = tx0; x <= tx1; x++)
                        {
                            float wx = x0 + (x + 0.5f) * texel;
                            float dx = wx - fp.x, dz = wz - fp.y;
                            float d = Mathf.Sqrt(dx * dx + dz * dz) / radius;
                            if (d > 1f) continue;
                            float w = Smooth01((1f - d) / 0.4f);
                            if (w <= 0f) continue;

                            float others = 0f;
                            for (int i = 0; i < 5; i++) others += alphas[z, x, i];
                            if (others > 0.0001f)
                            {
                                float scale = (1f - w) / others;
                                for (int i = 0; i < 5; i++) alphas[z, x, i] *= scale;
                            }
                            alphas[z, x, 5] = w;
                        }
                    }
                }
            }

            info.data.alphamapResolution = res;
            info.data.SetAlphamaps(0, 0, alphas);
        }

        /// <summary>区块内建筑：全局 26m 格点网格中落在本区块的格（与整图模式同阈值/同规则）+ 确定性兜底小城。</summary>
        void GenerateChunkBuildings(ChunkInfo info, Transform parent, float x0, float z0)
        {
            var wcfg = GameConfig.World;
            float cs = wcfg.chunkSize;
            float x1 = x0 + cs, z1 = z0 + cs;
            const int cell = 26;
            const float cityThreshold = 0.70f;
            int placed = 0;

            int cellStartX = Mathf.CeilToInt(x0 / cell) * cell;
            int cellStartZ = Mathf.CeilToInt(z0 / cell) * cell;
            for (int cx = cellStartX; cx < x1; cx += cell)
            {
                for (int cz = cellStartZ; cz < z1; cz += cell)
                {
                    // 流式无限模式：不做 worldSize 边界裁剪，任何方向都可按同一城市噪声规则生成废墟
                    Vector3 p = new Vector3(cx + (float)rng.NextDouble() * 14f, 0f, cz + (float)rng.NextDouble() * 14f);
                    float city = Fbm01(p.x / worldSize * 1.3f, p.z / worldSize * 1.3f, offCity, 3);
                    float h = SampleHeight(p);
                    if (city < cityThreshold || !CityTerrainOk(p, h)) continue;
                    PlaceBuilding(p, h, parent, gmBuildingMat, gmBuildingDarkMat);
                    placed++;
                    if (placed >= wcfg.maxBuildings) return;
                }
            }

            // 兜底小城：全局城市噪声峰值未达阈值时，在确定性最佳点附近生成（与原版一致：取前 10 个候选点）
            if (!hasNoiseCity)
            {
                int idx = 0;
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        Vector3 p = new Vector3(fallbackCityCenter.x + dx * 20f + (float)rng.NextDouble() * 6f, 0f,
                                                fallbackCityCenter.z + dz * 20f + (float)rng.NextDouble() * 6f);
                        idx++;
                        if (idx > 10) break;
                        if (p.x < x0 || p.x >= x1 || p.z < z0 || p.z >= z1) continue;   // 只由包含该点的区块生成
                        float h = SampleHeight(p);
                        if (!CityTerrainOk(p, h)) continue;
                        PlaceBuilding(p, h, parent, gmBuildingMat, gmBuildingDarkMat);
                    }
                }
            }
        }

        void ScatterChunkDecor(ChunkInfo info, Transform parent, float x0, float z0)
        {
            var wcfg = GameConfig.World;
            float cs = wcfg.chunkSize;
            float areaRatio = (cs * cs) / ((float)worldSize * worldSize);
            int attempts = Mathf.Max(1, Mathf.RoundToInt(wcfg.decorAttempts * areaRatio));
            int maxTrees = Mathf.Max(1, Mathf.RoundToInt(wcfg.maxTrees * areaRatio));
            int maxRocks = Mathf.Max(1, Mathf.RoundToInt(wcfg.maxRocks * areaRatio));
            int trees = 0, rocks = 0;

            for (int i = 0; i < attempts && (trees < maxTrees || rocks < maxRocks); i++)
            {
                Vector3 p = new Vector3(x0 + (float)rng.NextDouble() * cs, 0f, z0 + (float)rng.NextDouble() * cs);
                float h = SampleHeight(p);
                if (h <= wcfg.waterLevel + 2.6f) continue;

                bool desert = IsDesertAt(p);
                bool snow = IsSnowAt(p, h);
                float h2 = SampleHeight(p + Vector3.right * 3f);
                if (Mathf.Abs(h2 - h) > 2.8f) continue;

                if (!desert && !snow && h < 42f)
                {
                    if (trees >= maxTrees) continue;
                    SpawnTree(p, h, parent, gmTrunkMat, gmCanopyMat);
                    trees++;
                }
                else
                {
                    if (rocks >= maxRocks) continue;
                    SpawnRock(p, h, parent, gmRockMat);
                    rocks++;
                }
            }
        }

        void ScatterChunkProps(ChunkInfo info, Transform parent, float x0, float z0)
        {
            var wcfg = GameConfig.World;
            float cs = wcfg.chunkSize;
            float areaRatio = (cs * cs) / ((float)worldSize * worldSize);
            int attempts = Mathf.Max(1, Mathf.RoundToInt(wcfg.propAttempts * areaRatio));
            int maxBushes = Mathf.Max(1, Mathf.RoundToInt(wcfg.maxBerryBushes * areaRatio));
            int maxBarrels = Mathf.Max(1, Mathf.RoundToInt(wcfg.maxFuelBarrels * areaRatio));
            int bushes = 0, barrels = 0;

            for (int i = 0; i < attempts && (bushes < maxBushes || barrels < maxBarrels); i++)
            {
                Vector3 p = new Vector3(x0 + (float)rng.NextDouble() * cs, 0f, z0 + (float)rng.NextDouble() * cs);
                float h = SampleHeight(p);
                if (h <= wcfg.waterLevel + 2.6f) continue;

                float h2 = SampleHeight(p + Vector3.right * 3f);
                if (Mathf.Abs(h2 - h) > 2.5f) continue;

                bool grassArea = !IsDesertAt(p) && !IsSnowAt(p, h) && h < 42f;
                if (grassArea && bushes < maxBushes)
                {
                    var foodDef = wcfg.GetNodeDef(ResourceType.Food);
                    int foodAmt = foodDef.amountMin + (int)(rng.NextDouble() * (foodDef.amountMax - foodDef.amountMin + 1));

                    if (berryBushSet != null && berryBushSet.HasModels)
                    {
                        float yaw = (float)rng.NextDouble() * 360f;
                        var bushGo = SpawnVariantModel(berryBushSet, new Vector3(p.x, h, p.z), yaw, 1f, parent, "BerryBush", out float radius, out float _);
                        if (bushGo != null)
                        {
                            var node = bushGo.AddComponent<ResourceNode>();
                            node.Init(ResourceType.Food, foodAmt, foodDef.respawnGameHours, foodDef.hideWhenDepleted);
                            EnsureCuller().Register(bushGo, node);
                            bushes++;
                            continue;
                        }
                    }

                    // 灰盒回退：灌木 + 红色浆果块
                    var bush = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bush.name = "BerryBush";
                    bush.transform.SetParent(parent, false);
                    bush.transform.localPosition = new Vector3(p.x, h + 0.5f, p.z);
                    bush.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    bush.transform.localScale = new Vector3(1.3f, 1.0f, 1.3f);
                    bush.GetComponent<MeshRenderer>().sharedMaterial = gmBushMat;
                    bush.isStatic = true;
                    Object.Destroy(bush.GetComponent<Collider>());

                    var berry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    berry.name = "Berries";
                    berry.transform.SetParent(bush.transform, false);
                    berry.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                    berry.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 60f, 0f);
                    berry.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);
                    berry.GetComponent<MeshRenderer>().sharedMaterial = gmBerryMat;
                    berry.isStatic = true;
                    Object.Destroy(berry.GetComponent<Collider>());

                    var node2 = bush.AddComponent<ResourceNode>();
                    node2.Init(ResourceType.Food, foodAmt, foodDef.respawnGameHours, foodDef.hideWhenDepleted);
                    bushes++;
                }
                else if (barrels < maxBarrels)
                {
                    var fuelDef = wcfg.GetNodeDef(ResourceType.Fuel);
                    int fuelAmt = fuelDef.amountMin + (int)(rng.NextDouble() * (fuelDef.amountMax - fuelDef.amountMin + 1));

                    if (fuelBarrelSet != null && fuelBarrelSet.HasModels)
                    {
                        float yaw = (float)rng.NextDouble() * 360f;
                        var barrelGo = SpawnVariantModel(fuelBarrelSet, new Vector3(p.x, h, p.z), yaw, 1f, parent, "FuelBarrel", out float radius, out float barrelH);
                        if (barrelGo != null)
                        {
                            var barrelObstacle = WorldObstacles.Register(new Vector3(p.x, h, p.z), radius * 0.9f, barrelH, true);
                            var node = barrelGo.AddComponent<ResourceNode>();
                            node.Init(ResourceType.Fuel, fuelAmt, fuelDef.respawnGameHours, fuelDef.hideWhenDepleted);
                            node.obstacle = barrelObstacle;
                            EnsureCuller().Register(barrelGo, node);
                            barrels++;
                            continue;
                        }
                    }

                    // 灰盒回退：燃料桶
                    var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    barrel.name = "FuelBarrel";
                    barrel.transform.SetParent(parent, false);
                    barrel.transform.localPosition = new Vector3(p.x, h + 0.45f, p.z);
                    barrel.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    barrel.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
                    barrel.GetComponent<MeshRenderer>().sharedMaterial = gmBarrelMat;
                    barrel.isStatic = true;
                    Object.Destroy(barrel.GetComponent<Collider>());

                    var barrelObstacle2 = WorldObstacles.Register(new Vector3(p.x, h, p.z), 0.55f, 0.9f, true);
                    var node3 = barrel.AddComponent<ResourceNode>();
                    node3.Init(ResourceType.Fuel, fuelAmt, fuelDef.respawnGameHours, fuelDef.hideWhenDepleted);
                    node3.obstacle = barrelObstacle2;
                    barrels++;
                }
            }
        }

        void RestorePlacedInChunk(ChunkInfo info, float x0, float z0, float cs)
        {
            if (WorldModifications.PlacedCount == 0) return;
            Transform placedRoot = null;
            WorldModifications.ForEachPlacedInRect(x0, z0, x0 + cs, z0 + cs, rec =>
            {
                var spawner = WorldModifications.placedSpawner;
                if (spawner == null) return;
                var go = spawner(rec);
                if (go == null) return;
                if (placedRoot == null)
                {
                    var pr = new GameObject("Placed");
                    pr.transform.SetParent(info.root.transform, false);
                    placedRoot = pr.transform;
                }
                go.transform.SetParent(placedRoot, false);
            });
        }

        /// <summary>生成一个区块：地形 + 建筑 + 生态贴图 + 装饰 + 道具；随后应用玩家修改记录（已采集资源/放置物体）。</summary>
        void GenerateChunk(int cx, int cz)
        {
            var wcfg = GameConfig.World;
            float cs = wcfg.chunkSize;
            float x0 = cx * cs, z0 = cz * cs;
            long key = ChunkKey(cx, cz);
            if (chunks.ContainsKey(key)) return;
            float t0 = Time.realtimeSinceStartup;

            var info = new ChunkInfo { cx = cx, cz = cz };
            info.root = new GameObject($"Chunk_{cx}_{cz}");
            info.root.transform.SetParent(transform, false);
            info.root.transform.localPosition = Vector3.zero;

            rng = new System.Random(ChunkSeed(cx, cz));

            // 1) 地形高度（TerrainData + Terrain）
            BuildChunkTerrain(info, x0, z0);

            // 2) 建筑（先于生态贴图，便于按实际占地铺水泥地）
            var cityRoot = new GameObject("RuinedCity");
            cityRoot.transform.SetParent(info.root.transform, false);
            var footprints = new List<Vector3>();
            activeFootprints = footprints;
            int obsBefore = WorldObstacles.All.Count;
            GenerateChunkBuildings(info, cityRoot.transform, x0, z0);
            activeFootprints = null;

            // 3) 生态贴图（含建筑水泥地）
            BuildChunkAlphamap(info, x0, z0, footprints);

            // 4) 自然装饰与采集道具（复用现有生成逻辑）
            var decorRoot = new GameObject("Decor");
            decorRoot.transform.SetParent(info.root.transform, false);
            ScatterChunkDecor(info, decorRoot.transform, x0, z0);

            var propsRoot = new GameObject("Props");
            propsRoot.transform.SetParent(info.root.transform, false);
            ScatterChunkProps(info, propsRoot.transform, x0, z0);

            // 5) 障碍归属（卸载时注销）
            for (int i = obsBefore; i < WorldObstacles.All.Count; i++) info.obstacles.Add(WorldObstacles.All[i]);

            // 6) 节点稳定 id + 应用玩家修改记录（避免刚采完回头又刷新）
            int seq = 0;
            foreach (var node in info.root.GetComponentsInChildren<ResourceNode>(true))
            {
                node.recordId = cx + "_" + cz + ":" + (seq++);
                info.nodes.Add(node);
                WorldModifications.ApplyToNode(node);
            }

            // 7) 玩家手动放置物体（按记录重新实例化，挂在区块下随区块卸载）
            RestorePlacedInChunk(info, x0, z0, cs);

            chunks[key] = info;
            TotalChunkLoads++;
            LastChunkGenerateMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        void UnloadChunk(ChunkInfo info)
        {
            if (info == null) return;
            if (decorCuller != null && info.root != null) decorCuller.UnregisterChunk(info.root.transform);
            for (int i = 0; i < info.obstacles.Count; i++) WorldObstacles.Unregister(info.obstacles[i]);
            info.obstacles.Clear();
            info.nodes.Clear();
            if (info.root != null) Destroy(info.root);
            if (info.terrain != null)
            {
                // 地形对象回池复用（不销毁 TerrainData：其内部 SplatAlpha 纹理不会随 Destroy 释放）
                info.terrain.SetNeighbors(null, null, null, null);
                info.terrain.gameObject.SetActive(false);
                terrainPool.Push(new ChunkTerrainPoolItem { terrain = info.terrain, data = info.data });
            }
            else if (info.data != null)
            {
                Destroy(info.data);
            }
            info.root = null;
            info.data = null;
            info.terrain = null;
            TotalChunkUnloads++;
        }

        void UnloadAllChunks()
        {
            if (chunks.Count == 0) return;
            foreach (var c in chunks.Values) UnloadChunk(c);
            chunks.Clear();
        }

        /// <summary>清掉上一次生成留下的世界对象（区块 / 整图地形 / 水体 / 装饰 / 道具 / 剔除注册），
        /// 使同一场景内重新 Generate（例如切换整图↔区块模式）不残留旧对象、不产生重复生成。</summary>
        void CleanupWorldObjects()
        {
            UnloadAllChunks();
            while (terrainPool.Count > 0)
            {
                var it = terrainPool.Pop();
                if (it.terrain != null) DestroyImmediate(it.terrain.gameObject);
                if (it.data != null) DestroyImmediate(it.data);
            }
            if (decorCuller != null) decorCuller.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var ch = transform.GetChild(i);
                string n = ch.name;
                if (n == "GeneratedTerrain" || n == "Water" || n == "Decor" || n == "RuinedCity" || n == "Props" || n == "ChunkTerrain" || n.StartsWith("Chunk_"))
                {
                    ch.SetParent(null, false);
                    // 立即销毁：避免旧地形（整图 257 分辨率）与新区块地形（33 分辨率）同帧相邻触发 Unity 邻居警告
                    DestroyImmediate(ch.gameObject);
                }
            }
            if (data != null) { Destroy(data); data = null; }
            terrain = null;
        }

        /// <summary>按基地车位置更新区块：先卸载超出半径的，再按距离由近到远加载缺失的（受每次加载上限约束）。
        /// 流式无限模式：区块坐标为任意整数（可为负），不做 worldSize 边界裁剪。</summary>
        void UpdateStreaming(Vector3 center, bool immediate)
        {
            var cfg = GameConfig.World;
            float cs = Mathf.Max(16f, cfg.chunkSize);
            int R = Mathf.Max(0, cfg.loadRadius);
            int ccx = Mathf.FloorToInt(center.x / cs);
            int ccz = Mathf.FloorToInt(center.z / cs);

            // 水面跟随基地车（流式无限模式：水面是单个大平面，跟随中心移动覆盖周边）
            if (waterTransform != null)
                waterTransform.position = new Vector3(center.x, waterLevel, center.z);

            // 1) 卸载超出加载半径的区块
            List<ChunkInfo> toUnload = null;
            foreach (var c in chunks.Values)
            {
                if (Mathf.Abs(c.cx - ccx) > R || Mathf.Abs(c.cz - ccz) > R)
                {
                    if (toUnload == null) toUnload = new List<ChunkInfo>();
                    toUnload.Add(c);
                }
            }
            if (toUnload != null)
            {
                foreach (var c in toUnload)
                {
                    chunks.Remove(ChunkKey(c.cx, c.cz));
                    UnloadChunk(c);
                }
            }

            // 2) 加载缺失区块（按距中心由近到远）
            var missing = new List<Vector3Int>();
            for (int dz = -R; dz <= R; dz++)
            {
                for (int dx = -R; dx <= R; dx++)
                {
                    int cx = ccx + dx, cz = ccz + dz;
                    if (chunks.ContainsKey(ChunkKey(cx, cz))) continue;
                    missing.Add(new Vector3Int(cx, cz, dx * dx + dz * dz));
                }
            }
            if (missing.Count > 0)
            {
                missing.Sort((a, b) => a.z.CompareTo(b.z));
                int budget = immediate ? missing.Count : Mathf.Max(1, cfg.maxChunkLoadsPerUpdate);
                for (int i = 0; i < missing.Count && i < budget; i++)
                    GenerateChunk(missing[i].x, missing[i].y);
            }

            RefreshTerrainNeighbors();
        }

        /// <summary>刷新相邻地形连接（消除区块接缝的 LOD 裂缝）。</summary>
        void RefreshTerrainNeighbors()
        {
            foreach (var c in chunks.Values)
            {
                if (c.terrain == null) continue;
                Terrain left = GetLoadedTerrain(c.cx - 1, c.cz);
                Terrain right = GetLoadedTerrain(c.cx + 1, c.cz);
                Terrain top = GetLoadedTerrain(c.cx, c.cz + 1);
                Terrain bottom = GetLoadedTerrain(c.cx, c.cz - 1);
                c.terrain.SetNeighbors(left, top, right, bottom);
            }
        }

        Terrain GetLoadedTerrain(int cx, int cz)
        {
            return chunks.TryGetValue(ChunkKey(cx, cz), out var c) ? c.terrain : null;
        }

        /// <summary>读档后调用：把玩家修改记录重新应用到已加载区块的节点（已采集状态 / 剩余量）。</summary>
        public void ReapplyModifications()
        {
            if (!streaming) return;
            foreach (var c in chunks.Values)
            {
                for (int i = 0; i < c.nodes.Count; i++)
                {
                    var n = c.nodes[i];
                    if (n != null) WorldModifications.ApplyToNode(n);
                }
            }
        }

        // ---- 查询接口 ----

        public float SampleHeight(Vector3 worldPos)
        {
            if (streaming)
            {
                // 解析式双线性采样：与区块高度图网格一致（不依赖区块是否已加载）；无限世界不裁剪坐标
                var cfg = GameConfig.World;
                int res = Mathf.Clamp(cfg.chunkHeightmapResolution, 2, 129);
                float step = Mathf.Max(0.01f, cfg.chunkSize / (res - 1));
                float fx = worldPos.x / step;
                float fz = worldPos.z / step;
                int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
                float tx = fx - x0, tz = fz - z0;
                float h00 = HeightAt(x0 * step / worldSize, z0 * step / worldSize);
                float h10 = HeightAt((x0 + 1) * step / worldSize, z0 * step / worldSize);
                float h01 = HeightAt(x0 * step / worldSize, (z0 + 1) * step / worldSize);
                float h11 = HeightAt((x0 + 1) * step / worldSize, (z0 + 1) * step / worldSize);
                return Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
            }
            if (data == null) return 0f;
            float nx = Mathf.Clamp01(worldPos.x / worldSize);
            float nz = Mathf.Clamp01(worldPos.z / worldSize);
            return data.GetInterpolatedHeight(nx, nz);
        }

        public Vector3 SampleNormal(Vector3 worldPos)
        {
            if (streaming)
            {
                const float e = 1.5f;
                float hl = SampleHeight(worldPos + Vector3.left * e);
                float hr = SampleHeight(worldPos + Vector3.right * e);
                float hd = SampleHeight(worldPos + Vector3.back * e);
                float hu = SampleHeight(worldPos + Vector3.forward * e);
                return new Vector3(hl - hr, 2f * e, hd - hu).normalized;
            }
            if (data == null) return Vector3.up;
            float nx = Mathf.Clamp01(worldPos.x / worldSize);
            float nz = Mathf.Clamp01(worldPos.z / worldSize);
            return data.GetInterpolatedNormal(nx, nz);
        }

        /// <summary>从中心向外寻找一个平缓、高于水位且周边开阔的出生点（区块模式返回预计算的出生点）。</summary>
        public Vector3 FindSpawnPoint()
        {
            if (streaming) return cachedSpawnPoint;
            Vector3 c = new Vector3(worldSize * 0.5f, 0f, worldSize * 0.5f);
            for (int r = 0; r < worldSize / 2; r += 12)
            {
                int steps = Mathf.Max(1, r / 2);
                for (int a = 0; a < steps; a++)
                {
                    float angle = a * 360f / steps * Mathf.Deg2Rad;
                    Vector3 p = c + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                    if (p.x < 30f || p.z < 30f || p.x > worldSize - 30f || p.z > worldSize - 30f) continue;
                    float h = SampleHeight(p);
                    if (h < waterLevel + 3.5f || h > 30f) continue;
                    if (SampleNormal(p).y < 0.955f) continue;
                    if (!IsSpawnClear(p)) continue;
                    return new Vector3(p.x, h, p.z);
                }
            }
            return new Vector3(c.x, SampleHeight(c) + 2f, c.z);
        }

        /// <summary>出生点周边需开阔：8方向12米内高于水位，且距离所有障碍至少6米。</summary>
        bool IsSpawnClear(Vector3 p)
        {
            for (int d = 0; d < 8; d++)
            {
                float ang = d * 45f * Mathf.Deg2Rad;
                Vector3 q = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 12f;
                if (q.x < 5f || q.z < 5f || q.x > worldSize - 5f || q.z > worldSize - 5f) return false;
                if (SampleHeight(q) < waterLevel + 1.5f) return false;
            }
            var obs = WorldObstacles.All;
            for (int i = 0; i < obs.Count; i++)
            {
                if (!obs[i].Enabled) continue;
                Vector2 d2 = new Vector2(p.x, p.z) - obs[i].Pos;
                if (d2.sqrMagnitude < 36f) return false;
            }
            return true;
        }
    }
}
