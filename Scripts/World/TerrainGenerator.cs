using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 程序化世界生成（灰盒阶段）：
    /// - fBm 高度图：平原 / 山脉区块 / 河流（脊谷窄带）/ 湖泊
    /// - 湿度×温度双噪声生态：草原、沙漠、雪原、山地岩壁、雪山顶、岸滩
    /// - 灰盒装饰：树木、岩石、废墟城市建筑（注册为圆形障碍并静态合批）
    /// - 资源节点：树木=木材、岩石=石材、废墟=钢材、浆果丛=食物、燃料桶=燃料、医疗箱=药品
    /// 尺寸/密度/节点参数见 Resources/Configs/WorldGenConfig（GameConfig.World）。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class TerrainGenerator : MonoBehaviour
    {
        public bool IsReady { get; private set; }
        public float WaterLevelY => waterLevel;
        public int WorldSize => worldSize;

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

        public void Generate(int seed)
        {
            IsReady = false;
            rng = new System.Random(seed);
            offElev = RandomOffset();
            offMtn = RandomOffset();
            offRiver = RandomOffset();
            offLake = RandomOffset();
            offMoist = RandomOffset();
            offTemp = RandomOffset();
            offCity = RandomOffset();
            offDetail = RandomOffset();

            WorldObstacles.Clear();

            BuildHeightmap();
            BuildAlphamap();
            BuildWater();
            ScatterDecor();
            BuildCity();
            ScatterProps();

            IsReady = true;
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
            Texture2D grass = MakeSplatTexture(GrassColor, Grass2Color, 1);
            Texture2D sand = MakeSplatTexture(SandColor, SandColor * 0.92f, 2);
            Texture2D rock = MakeSplatTexture(RockColor, RockColor * 0.9f, 3);
            Texture2D snow = MakeSplatTexture(SnowColor, SnowColor * 0.96f, 4);
            Texture2D dirt = MakeSplatTexture(DirtColor, DirtColor * 0.9f, 5);

            var layers = new TerrainLayer[5];
            for (int i = 0; i < layers.Length; i++)
                layers[i] = new TerrainLayer();
            layers[0].diffuseTexture = grass; layers[0].tileSize = new Vector2(21f, 21f);
            layers[1].diffuseTexture = sand; layers[1].tileSize = new Vector2(26f, 26f);
            layers[2].diffuseTexture = rock; layers[2].tileSize = new Vector2(19f, 19f);
            layers[3].diffuseTexture = snow; layers[3].tileSize = new Vector2(30f, 30f);
            layers[4].diffuseTexture = dirt; layers[4].tileSize = new Vector2(23f, 23f);
            data.terrainLayers = layers;

            float[,,] alphas = new float[res, res, 5];
            for (int z = 0; z < res; z++)
            {
                float nz = z / (float)(res - 1);
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1);
                    float h = HeightAt(nx, nz);
                    float moist = Fbm01(nx * 2.8f, nz * 2.8f, offMoist, 3);
                    float temp = Fbm01(nx * 1.9f, nz * 1.9f, offTemp, 3);

                    // 沙漠：干且热
                    float wDesert = Smooth01((0.40f - moist) / 0.10f) * Smooth01((temp - 0.42f) / 0.12f);
                    // 寒地雪原 / 高海拔雪顶
                    float wSnow = Mathf.Max(Smooth01((0.34f - temp) / 0.10f), Smooth01((h - 58f) / 10f));
                    // 山地岩壁
                    float wRock = Smooth01((h - 40f) / 12f) * (1f - wSnow);
                    // 岸滩沙
                    float wShore = Smooth01((GameConfig.World.waterLevel + 2.4f - h) / 1.7f) * (1f - wSnow);
                    // 草原裸土斑
                    float wDirt = Smooth01((Fbm01(nx * 9f, nz * 9f, offDetail, 2) - 0.60f) / 0.14f)
                        * (1f - wDesert) * (1f - wSnow) * (1f - wRock);

                    float wGrass = 1f - wDesert - wSnow - wRock - wShore - wDirt;
                    if (wGrass < 0f) wGrass = 0f;

                    alphas[z, x, 0] = wGrass;
                    alphas[z, x, 1] = Mathf.Clamp01(wDesert + wShore * 0.9f);
                    alphas[z, x, 2] = wRock;
                    alphas[z, x, 3] = wSnow;
                    alphas[z, x, 4] = wDirt;
                }
            }
            data.SetAlphamaps(0, 0, alphas);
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
            water.transform.localPosition = new Vector3(cfg.worldSize * 0.5f, cfg.waterLevel, cfg.worldSize * 0.5f);
            water.transform.localScale = new Vector3(cfg.worldSize / 10f, 1f, cfg.worldSize / 10f);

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

            Material trunkMat = MakeMat(new Color(0.36f, 0.27f, 0.18f));
            Material canopyMat = MakeMat(new Color(0.16f, 0.34f, 0.15f));
            Material rockMat = MakeMat(new Color(0.44f, 0.45f, 0.48f));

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

            StaticBatchingUtility.Combine(decorRoot);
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

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk.name = "Tree";
            trunk.transform.SetParent(parent, false);
            trunk.transform.localPosition = new Vector3(p.x, h + 1.5f * scale, p.z);
            trunk.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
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

            WorldObstacles.Register(new Vector3(p.x, 0f, p.z), 0.7f * scale);

            // 资源节点：木材
            var node = trunk.AddComponent<ResourceNode>();
            var def = GameConfig.World.GetNodeDef(ResourceType.Wood);
            node.Init(ResourceType.Wood, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted);
        }

        void SpawnRock(Vector3 p, float h, Transform parent, Material mat)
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

            WorldObstacles.Register(new Vector3(p.x, 0f, p.z), 0.75f * scale);

            // 资源节点：石材（岩石本体保留，采尽后等待刷新）
            var node = rock.AddComponent<ResourceNode>();
            var def = GameConfig.World.GetNodeDef(ResourceType.Stone);
            node.Init(ResourceType.Stone, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted);
        }

        void BuildCity()
        {
            var cityRoot = new GameObject("RuinedCity");
            cityRoot.transform.SetParent(transform, false);

            Material buildingMat = MakeMat(new Color(0.40f, 0.41f, 0.44f));
            Material buildingDarkMat = MakeMat(new Color(0.30f, 0.31f, 0.34f));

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

            StaticBatchingUtility.Combine(cityRoot);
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

            WorldObstacles.Register(new Vector3(p.x, 0f, p.z), Mathf.Max(sx, sz) * 0.62f);

            // 资源节点：废墟钢材（建筑保留，采尽后等待刷新）；采集距离按障碍半径扩展
            var node = b.AddComponent<ResourceNode>();
            var def = GameConfig.World.GetNodeDef(ResourceType.Steel);
            node.Init(ResourceType.Steel, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted, Mathf.Max(sx, sz) * 0.62f);

            // 医疗箱：部分废墟旁（放在建筑体积之外）
            if (rng.NextDouble() < 0.3)
            {
                SpawnMedCrate(p, h, parent, sx);
            }
        }

        void SpawnMedCrate(Vector3 p, float h, Transform parent, float buildingHalfWidth)
        {
            // 放在建筑外围（体积之外8米），避免被建筑节点的扩展采集距离遮蔽
            float offset = buildingHalfWidth * 0.5f + 8f;
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "MedCrate";
            crate.transform.SetParent(parent, false);
            crate.transform.localPosition = new Vector3(p.x + offset, h + 0.35f, p.z + (float)rng.NextDouble() * 8f - 4f);
            crate.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            crate.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            crate.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(new Color(0.92f, 0.92f, 0.94f));
            crate.isStatic = true;
            Object.Destroy(crate.GetComponent<Collider>());

            var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.name = "MedStripe";
            stripe.transform.SetParent(crate.transform, false);
            stripe.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            stripe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            stripe.transform.localScale = new Vector3(1.02f, 0.22f, 1.02f);
            stripe.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(new Color(0.85f, 0.15f, 0.2f));
            stripe.isStatic = true;
            Object.Destroy(stripe.GetComponent<Collider>());

            WorldObstacles.Register(new Vector3(crate.transform.position.x, 0f, crate.transform.position.z), 0.5f);

            var node = crate.AddComponent<ResourceNode>();
            var def = GameConfig.World.GetNodeDef(ResourceType.Medicine);
            node.Init(ResourceType.Medicine, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted);
        }

        // ---- 灰盒采集道具 ----

        void ScatterProps()
        {
            var propsRoot = new GameObject("Props");
            propsRoot.transform.SetParent(transform, false);

            Material bushMat = MakeMat(new Color(0.13f, 0.30f, 0.13f));
            Material berryMat = MakeMat(new Color(0.75f, 0.18f, 0.20f));
            Material barrelMat = MakeMat(new Color(0.80f, 0.35f, 0.10f));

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
                    // 浆果丛：灌木 + 红色浆果块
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

                    var node = bush.AddComponent<ResourceNode>();
                    var def = GameConfig.World.GetNodeDef(ResourceType.Food);
                    node.Init(ResourceType.Food, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted);
                    bushes++;
                }
                else if (barrels < pcfg.maxFuelBarrels)
                {
                    // 燃料桶
                    var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    barrel.name = "FuelBarrel";
                    barrel.transform.SetParent(propsRoot.transform, false);
                    barrel.transform.localPosition = new Vector3(p.x, h + 0.45f, p.z);
                    barrel.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    barrel.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
                    barrel.GetComponent<MeshRenderer>().sharedMaterial = barrelMat;
                    barrel.isStatic = true;
                    Object.Destroy(barrel.GetComponent<Collider>());

                    WorldObstacles.Register(new Vector3(p.x, 0f, p.z), 0.55f);

                    var node = barrel.AddComponent<ResourceNode>();
                    var def = GameConfig.World.GetNodeDef(ResourceType.Fuel);
                    node.Init(ResourceType.Fuel, def.amountMin + (int)(rng.NextDouble() * (def.amountMax - def.amountMin + 1)), def.respawnGameHours, def.hideWhenDepleted);
                    barrels++;
                }
            }

            StaticBatchingUtility.Combine(propsRoot);
        }

        Material MakeMat(Color c)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            return m;
        }

        // ---- 查询接口 ----

        public float SampleHeight(Vector3 worldPos)
        {
            if (data == null) return 0f;
            float nx = Mathf.Clamp01(worldPos.x / worldSize);
            float nz = Mathf.Clamp01(worldPos.z / worldSize);
            return data.GetInterpolatedHeight(nx, nz);
        }

        public Vector3 SampleNormal(Vector3 worldPos)
        {
            if (data == null) return Vector3.up;
            float nx = Mathf.Clamp01(worldPos.x / worldSize);
            float nz = Mathf.Clamp01(worldPos.z / worldSize);
            return data.GetInterpolatedNormal(nx, nz);
        }

        /// <summary>从中心向外寻找一个平缓、高于水位且周边开阔的出生点。</summary>
        public Vector3 FindSpawnPoint()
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
                Vector2 d2 = new Vector2(p.x, p.z) - obs[i].Pos;
                if (d2.sqrMagnitude < 36f) return false;
            }
            return true;
        }
    }
}
