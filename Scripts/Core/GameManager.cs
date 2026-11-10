using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 全局系统注册中枢：负责世界种子（跨会话持久化）与各系统引用的初始化。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public const string PrefsSeed = "RoverHaven.WorldSeed";

        public static GameManager Instance { get; private set; }

        public TerrainGenerator Terrain { get; private set; }
        public VehicleController Vehicle { get; private set; }
        public PlayerStats Player { get; private set; }
        public TimeSystem Clock { get; private set; }
        public GameInput Controls { get; private set; }
        public GatheringSystem Gathering { get; private set; }
        public SurvivalSystem Survival { get; private set; }
        public MonsterManager Monsters { get; private set; }

        public int WorldSeed { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // 世界种子：首次随机生成并持久化，保证玩家的世界跨会话一致
            if (!PlayerPrefs.HasKey(PrefsSeed))
            {
                WorldSeed = System.Guid.NewGuid().GetHashCode();
                PlayerPrefs.SetInt(PrefsSeed, WorldSeed);
            }
            else
            {
                WorldSeed = PlayerPrefs.GetInt(PrefsSeed);
            }

            Terrain = FindObjectOfType<TerrainGenerator>();
            Vehicle = FindObjectOfType<VehicleController>();
            Player = FindObjectOfType<PlayerStats>();
            Clock = FindObjectOfType<TimeSystem>();
            Controls = FindObjectOfType<GameInput>();
            Gathering = FindObjectOfType<GatheringSystem>();
            Survival = FindObjectOfType<SurvivalSystem>();
            Monsters = FindObjectOfType<MonsterManager>();
        }

        /// <summary>清空世界种子，下次启动生成全新世界。</summary>
        public void RegenerateWorld()
        {
            PlayerPrefs.DeleteKey(PrefsSeed);
        }
    }
}
