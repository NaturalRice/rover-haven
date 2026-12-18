using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// 资源增减飘字：通用接口 ShowResourceTip(itemName, delta)。
    /// - delta > 0 显示「物品名+数量」绿色；delta < 0 显示「物品名-数量」红色。
    /// - 从指针（鼠标点击 / 触屏）位置上方弹出，淡入 → 停留 → 淡出，约 2 秒后回收。
    /// - 多条同时存在时竖向错开堆叠，避免重叠。
    /// - 自动引导（无需场景接线）：创建独立置顶画布，实例化 Resources/UI/ResourceTipItem 预制体（TextMeshProUGUI），
    ///   并订阅 PlayerStats.ResourceChanged —— 采集/合成/消耗/升级/掉落等所有资源变更都会自动飘字。
    /// - 跨场景常驻（DontDestroyOnLoad）：重新开始/重载场景后自动重新绑定新场景的 PlayerStats，
    ///   避免重载后事件订阅丢失导致飘字失效。
    /// - 时长/颜色/字号/堆叠行距见 UIConfig 的「资源增减飘字」分组。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ResourceTipManager : MonoBehaviour
    {
        public static ResourceTipManager Instance { get; private set; }

        /// <summary>飘字项预制体（Resources 相对路径，不含扩展名）。</summary>
        public const string PrefabResourcePath = "UI/ResourceTipItem";

        class ActiveTip
        {
            public ResourceTipItem item;
            public Vector2 slotPos;   // 分配到的堆叠槽位（画布局部坐标）
        }

        readonly List<ActiveTip> active = new List<ActiveTip>();
        readonly Stack<ResourceTipItem> pool = new Stack<ResourceTipItem>();

        GameObject prefab;
        RectTransform canvasRect;
        PlayerStats player;

        /// <summary>当前存活的飘字数量（测试/调试用）。</summary>
        public int ActiveCount => active.Count;

        /// <summary>测试/演示辅助：设置后飘字使用该屏幕坐标代替真实指针位置；置空恢复。</summary>
        public static Vector2? debugPointerOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("ResourceTipManager");
            DontDestroyOnLoad(go);
            go.AddComponent<ResourceTipManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            BuildCanvas();
            prefab = Resources.Load<GameObject>(PrefabResourcePath);
            if (prefab == null)
                Debug.LogWarning("[ResourceTipManager] 找不到飘字预制体 Resources/" + PrefabResourcePath);
        }

        void Start()
        {
            BindPlayer();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindPlayer();
            if (Instance == this) Instance = null;
        }

        /// <summary>场景重载（重新开始 / 新游戏）后：旧 PlayerStats 已销毁，绑定新场景的 PlayerStats。</summary>
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindPlayer();
        }

        void BindPlayer()
        {
            var gm = GameManager.Instance;
            var p = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
            if (p == player) return;
            UnbindPlayer();
            player = p;
            if (player != null) player.ResourceChanged += OnResourceChanged;
        }

        void UnbindPlayer()
        {
            if (player != null) player.ResourceChanged -= OnResourceChanged;
            player = null;
        }

        void BuildCanvas()
        {
            var ui = GameConfig.UI;
            var go = new GameObject("ResourceTipCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = ui.resourceTipSortingOrder;   // 高于 HUDCanvas(100)，飘字始终在最上层
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ui.referenceResolution;
            scaler.matchWidthOrHeight = ui.matchWidthOrHeight;
            canvasRect = (RectTransform)go.transform;
        }

        // ---- 通用接口 ----

        /// <summary>
        /// 显示一条资源增减飘字。
        /// delta > 0：「物品名+数量」绿色；delta &lt; 0：「物品名-数量」红色；delta == 0 不显示。
        /// 例：ShowResourceTip("木材", 1) → 木材+1；ShowResourceTip("石材", -2) → 石材-2。
        /// </summary>
        public static void ShowResourceTip(string itemName, int delta)
        {
            if (delta == 0 || string.IsNullOrEmpty(itemName)) return;
            if (Instance == null) Bootstrap();
            if (Instance != null) Instance.Spawn(itemName, delta);
        }

        void OnResourceChanged(string key, int delta)
        {
            if (delta == 0) return;
            string name = null;
            var item = player != null ? player.FindBackpackItem(key) : null;
            if (item != null) name = item.displayName;
            if (string.IsNullOrEmpty(name)) name = EconomyConfig.DisplayName(EconomyConfig.TypeOf(key));
            ShowResourceTip(name, delta);
        }

        // ---- 内部实现 ----

        void Spawn(string itemName, int delta)
        {
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>(PrefabResourcePath);
                if (prefab == null) return;
            }

            var ui = GameConfig.UI;
            string text = itemName + (delta > 0 ? "+" + delta : delta.ToString());
            Color color = delta > 0 ? ui.resourceTipGainColor : ui.resourceTipLoseColor;

            // 指针位置（鼠标或最后一次触摸）→ 画布局部坐标（画布中心为原点）
            Vector2 localPoint;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, PointerPosition(), null, out localPoint);
            Vector2 basePos = localPoint + new Vector2(0f, ui.resourceTipOffsetY);

            Vector2 slot = FindSlot(basePos, ui.resourceTipLineHeight, ui.resourceTipStackWidth);

            var tip = GetFromPool();
            if (tip == null) return;
            tip.transform.SetParent(canvasRect, false);
            active.Add(new ActiveTip { item = tip, slotPos = slot });
            tip.Play(text, color, slot, ui.resourceTipLifetime, ui.resourceTipFadeIn, ui.resourceTipFadeOut, ui.resourceTipRise, OnTipFinished);
        }

        /// <summary>为新飘字找一个不与现有飘字重叠的槽位：同一竖列冲突时向上错开一行。</summary>
        Vector2 FindSlot(Vector2 basePos, float lineHeight, float stackWidth)
        {
            Vector2 slot = basePos;
            for (int guard = 0; guard < 64; guard++)
            {
                bool moved = false;
                for (int i = 0; i < active.Count; i++)
                {
                    var a = active[i];
                    if (a.item == null) continue;
                    if (Mathf.Abs(a.slotPos.x - slot.x) < stackWidth && Mathf.Abs(a.slotPos.y - slot.y) < lineHeight)
                    {
                        slot.y = a.slotPos.y + lineHeight;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            return slot;
        }

        static Vector2 PointerPosition()
        {
            if (debugPointerOverride.HasValue) return debugPointerOverride.Value;
            if (Input.touchCount > 0) return Input.GetTouch(Input.touchCount - 1).position;
            return Input.mousePosition;
        }

        ResourceTipItem GetFromPool()
        {
            while (pool.Count > 0)
            {
                var p = pool.Pop();
                if (p != null) return p;
            }
            var go = Instantiate(prefab, canvasRect);
            var item = go.GetComponent<ResourceTipItem>();
            if (item == null) item = go.AddComponent<ResourceTipItem>();
            return item;
        }

        void OnTipFinished(ResourceTipItem item)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].item == item)
                {
                    active.RemoveAt(i);
                    break;
                }
            }
            if (item != null) pool.Push(item);
        }
    }
}
