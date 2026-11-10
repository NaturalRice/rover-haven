using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// HUD控制器（灰盒阶段）：
    /// - 左上：玩家生命 / 钱币 / 基地车血量 / 能量（燃料）/ 饥饿 / 口渴
    /// - 右上：生存天数 + 游戏时间 + 昼夜
    /// - 底部中央：资源采集提示按钮与采集进度
    /// - 左下：基地车小画面（点击打开车辆详情面板）
    /// - 右下：基地库存 / 背包按钮与面板（背包内可使用/加注消耗品）
    /// - 触屏：浮动虚拟摇杆视觉
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class HUDController : MonoBehaviour
    {
        Text hpValue, coinsValue, vehicleHpValue, fuelValue, hungerValue, thirstValue;
        Image hpFill, vehicleHpFill, fuelFill, hungerFill, thirstFill;
        Text dayText, clockText, phaseText;

        RawImage miniView;

        GameObject vehicleDetailPanel;
        GameObject inventoryPanel;
        GameObject backpackPanel;

        GameObject gatherPrompt;
        Button gatherBtn;
        Text gatherLabel;
        Image gatherProgressFill;

        RectTransform joystickBase, joystickKnob;

        Button repairBtn;
        Text destroyedWarning;
        float prevVehicleHp;
        float vehDmgFlashTimer;

        // 阶段4
        Text statusText;
        Button footBtn;
        Text footBtnLabel;
        Button deployBtn;
        Text deployBtnLabel;
        GameObject craftingPanel;
        readonly List<Button> craftBtns = new List<Button>();

        // 阶段5
        GameObject titleOverlay;

        class PartRow
        {
            public Text Name;
            public Text Level;
            public Image DurFill;
            public Text DurText;
            public Button UpgradeBtn;
            public Text CostText;
        }

        class ResourceRow
        {
            public Text Name;
            public Text Amount;
        }

        readonly List<PartRow> partRows = new List<PartRow>();
        readonly List<ResourceRow> inventoryRows = new List<ResourceRow>();
        readonly List<ResourceRow> backpackRows = new List<ResourceRow>();

        VehicleStats vehicleStats;
        PlayerStats playerStats;

        void Awake()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Vehicle != null) vehicleStats = gm.Vehicle.GetComponent<VehicleStats>();
            playerStats = gm != null ? gm.Player : null;
            Build();
        }

        void Build()
        {
            var canvas = UIBuilder.CreateRootCanvas();

            // 移动端安全区容器：避开刘海/圆角/状态栏
            var safe = UIBuilder.NewRect(canvas.transform, "SafeArea", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(Screen.safeArea.xMin / Screen.width, Screen.safeArea.yMin / Screen.height),
                AnchorMax = new Vector2(Screen.safeArea.xMax / Screen.width, Screen.safeArea.yMax / Screen.height),
                OffsetMin = Vector2.zero,
                OffsetMax = Vector2.zero,
            });

            BuildTopLeft(safe);
            BuildTopRight(safe);
            BuildBottomLeft(safe);
            BuildBottomRight(safe);
            BuildGatherPrompt(safe);

            if (vehicleStats != null) BuildVehiclePanel(safe);
            if (playerStats != null)
            {
                inventoryPanel = BuildResourcePanel(safe, "InventoryPanel", "基地库存", playerStats.baseInventory, inventoryRows, false);
                backpackPanel = BuildResourcePanel(safe, "BackpackPanel", "背包", playerStats.backpack, backpackRows, true);
            }
            BuildCraftingPanel(safe);
            BuildJoystick(safe);
            BuildTitleOverlay(canvas.transform);
        }

        /// <summary>为面板套用用户美术Sprite（九宫格拉伸、白底显图）。</summary>
        static void ApplyPanelSprite(RectTransform panel, Sprite sprite)
        {
            if (sprite == null || panel == null) return;
            var img = panel.GetComponent<Image>();
            if (img == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        // ---- 标题界面 ----

        void BuildTitleOverlay(Transform root)
        {
            var overlay = UIBuilder.PanelRect(root, "TitleOverlay",
                new UIBuilder.UIRect { AnchorMin = Vector2.zero, AnchorMax = Vector2.one, OffsetMin = Vector2.zero, OffsetMax = Vector2.zero },
                new Color(0.02f, 0.02f, 0.03f, 0.97f));
            titleOverlay = overlay.gameObject;

            // 标题背景：用户美术全屏拉伸
            var skin = UISkin.Instance;
            if (skin != null && skin.titleBackgroundSprite != null)
            {
                var bg = overlay.GetComponent<Image>();
                bg.sprite = skin.titleBackgroundSprite;
                bg.type = Image.Type.Simple;
                bg.color = Color.white;
                bg.preserveAspect = true;
            }

            UIBuilder.Label(overlay, "GameTitle", "末日基地车", 68, UIBuilder.TextColor, TextAnchor.MiddleCenter,
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -300f, 40f, 600f, 90f));
            UIBuilder.Label(overlay, "GameSub", "DOOMSDAY BASE VEHICLE  ·  灰盒原型", 20, UIBuilder.TextDimColor, TextAnchor.MiddleCenter,
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -300f, 10f, 600f, 30f));

            bool hasSave = SaveSystem.HasSave;
            if (hasSave)
            {
                var cont = UIBuilder.ButtonRect(overlay, "BtnContinue", "继续游戏", 28, new Color(0.24f, 0.38f, 0.28f, 1f), UIBuilder.TextColor,
                    UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -170f, -90f, 340f, 66f));
                cont.onClick.AddListener(ContinueGame);

                var restart = UIBuilder.ButtonRect(overlay, "BtnRestart", "重新开始", 24, new Color(0.42f, 0.24f, 0.22f, 1f), UIBuilder.TextColor,
                    UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -170f, -170f, 340f, 66f));
                restart.onClick.AddListener(RestartGame);
            }
            else
            {
                var start = UIBuilder.ButtonRect(overlay, "BtnStart", "开始游戏", 28, new Color(0.24f, 0.38f, 0.28f, 1f), UIBuilder.TextColor,
                    UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -170f, -110f, 340f, 66f));
                start.onClick.AddListener(StartFreshGame);
            }

            UIBuilder.Label(overlay, "ControlHint",
                "W/S 前进倒车 · A/D 转向 · E 采集 · B 部署基地 · F 下车/上车 · Q/E 环绕视角 · 滚轮缩放",
                18, UIBuilder.TextDimColor, TextAnchor.MiddleCenter,
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -400f, -300f, 800f, 60f));

            Time.timeScale = 0f;   // 标题期间暂停游戏
        }

        void ContinueGame()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.ApplyLatest();
                SaveSystem.Instance.NotifyGameStarted();
            }
            HideTitle();
        }

        void StartFreshGame()
        {
            if (SaveSystem.Instance != null) SaveSystem.Instance.NotifyGameStarted();
            HideTitle();
        }

        void RestartGame()
        {
            if (SaveSystem.Instance != null) SaveSystem.Instance.NewGame();
        }

        public void HideTitle()
        {
            if (titleOverlay != null) titleOverlay.SetActive(false);
            Time.timeScale = 1f;
        }

        /// <summary>测试辅助：以"继续游戏"方式跳过标题界面。</summary>
        public void DebugContinueForTesting()
        {
            ContinueGame();
        }

        // ---- 左上：核心数值 ----

        void BuildTopLeft(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "TopLeftPanel", UIBuilder.Anchored(new Vector2(0f, 1f), 16f, -410f, 388f, 394f));
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.topLeftPanelSprite : null);

            float y = 14f;
            hpFill = StatRow(panel, "玩家生命", new Color(0.93f, 0.30f, 0.32f), ref y, out hpValue);

            UIBuilder.ImageRect(panel, "CoinsIcon", new Color(0.95f, 0.78f, 0.25f), UIBuilder.FromTop(16f, y + 4f, 30f, 30f));
            coinsValue = UIBuilder.Label(panel, "CoinsValue", "0", 26, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(58f, y + 2f, 200f, 34f));
            y += 46f;

            vehicleHpFill = StatRow(panel, "基地车血量", new Color(0.30f, 0.62f, 0.95f), ref y, out vehicleHpValue);
            fuelFill = StatRow(panel, "能量（燃料）", new Color(0.95f, 0.60f, 0.15f), ref y, out fuelValue);
            hungerFill = StatRow(panel, "饥饿", new Color(0.90f, 0.55f, 0.20f), ref y, out hungerValue);
            thirstFill = StatRow(panel, "口渴", new Color(0.30f, 0.65f, 0.95f), ref y, out thirstValue);
        }

        Image StatRow(Transform parent, string title, Color barColor, ref float y, out Text value)
        {
            UIBuilder.Label(parent, title + "Label", title, 24, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(16f, y, 150f, 28f));
            value = UIBuilder.Label(parent, title + "Value", "", 24, UIBuilder.TextColor, TextAnchor.MiddleRight, UIBuilder.FromTop(190f, y, 182f, 28f));
            Image fill = UIBuilder.Bar(parent, title + "Bar", barColor, UIBuilder.FromTop(16f, y + 32f, 356f, 20f), out _);
            y += 64f;
            return fill;
        }

        // ---- 右上：时间 ----

        void BuildTopRight(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "TopRightPanel", UIBuilder.Anchored(new Vector2(1f, 1f), -372f, -184f, 356f, 168f));
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.topRightPanelSprite : null);
            dayText = UIBuilder.Label(panel, "DayText", "生存天数  第 1 天", 26, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(16f, 12f, 308f, 34f));
            clockText = UIBuilder.Label(panel, "ClockText", "游戏时间  第 1 天 08:00", 26, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(16f, 54f, 308f, 34f));
            phaseText = UIBuilder.Label(panel, "PhaseText", "白天", 22, UIBuilder.TextDimColor, TextAnchor.MiddleRight, UIBuilder.FromTop(248f, 54f, 100f, 30f));
            statusText = UIBuilder.Label(panel, "StatusText", "状态：行驶中", 24, new Color(0.55f, 0.85f, 0.60f), TextAnchor.MiddleLeft, UIBuilder.FromTop(16f, 96f, 308f, 32f));
        }

        // ---- 左下：基地车小画面 ----

        void BuildBottomLeft(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "BottomLeftPanel", UIBuilder.Anchored(new Vector2(0f, 0f), 16f, 16f, 244f, 216f));
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.bottomLeftPanelSprite : null);

            var miniRt = UIBuilder.NewRect(panel, "MiniView", UIBuilder.FromTop(12f, 12f, 160f, 160f));
            miniView = miniRt.gameObject.AddComponent<RawImage>();
            miniView.color = Color.white;
            miniView.raycastTarget = false;

            var btnRt = UIBuilder.NewRect(panel, "MiniViewButton", UIBuilder.FromTop(12f, 12f, 160f, 160f));
            var btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.color = new Color(1f, 1f, 1f, 0.06f);
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() => TogglePanel(vehicleDetailPanel));

            UIBuilder.Label(panel, "MiniLabel", "基地车 · 点击查看", 20, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(14f, 180f, 220f, 26f));
        }

        // ---- 右下：按钮 ----

        void BuildBottomRight(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "BottomRightPanel", UIBuilder.Anchored(new Vector2(1f, 0f), -496f, 16f, 480f, 172f));
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.bottomRightPanelSprite : null);

            var btnBackpack = UIBuilder.ButtonRect(panel, "BtnBackpack", "背包", 24, UIBuilder.ButtonColor, UIBuilder.TextColor, UIBuilder.FromTop(12f, 14f, 146f, 56f));
            btnBackpack.onClick.AddListener(() => TogglePanel(backpackPanel));

            var btnInventory = UIBuilder.ButtonRect(panel, "BtnInventory", "基地库存", 22, UIBuilder.ButtonColor, UIBuilder.TextColor, UIBuilder.FromTop(166f, 14f, 146f, 56f));
            btnInventory.onClick.AddListener(() => TogglePanel(inventoryPanel));

            var btnCraft = UIBuilder.ButtonRect(panel, "BtnCraft", "合成台", 24, UIBuilder.ButtonColor, UIBuilder.TextColor, UIBuilder.FromTop(320f, 14f, 148f, 56f));
            btnCraft.onClick.AddListener(() => TogglePanel(craftingPanel));

            footBtn = UIBuilder.ButtonRect(panel, "BtnFoot", "下车行动", 24, new Color(0.22f, 0.30f, 0.38f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(12f, 84f, 230f, 56f));
            footBtn.onClick.AddListener(() =>
            {
                var m = PlayerModeController.Instance;
                if (m != null) m.ToggleFoot();
            });
            footBtnLabel = footBtn.GetComponentInChildren<Text>();

            deployBtn = UIBuilder.ButtonRect(panel, "BtnDeploy", "部署基地", 24, new Color(0.28f, 0.34f, 0.24f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(250f, 84f, 218f, 56f));
            deployBtn.onClick.AddListener(() =>
            {
                var v = GameManager.Instance != null ? GameManager.Instance.Vehicle : null;
                if (v != null) v.ToggleDeploy();
            });
            deployBtnLabel = deployBtn.GetComponentInChildren<Text>();
        }

        // ---- 车辆详情面板 ----

        void BuildVehiclePanel(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "VehicleDetailPanel",
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), 60f, -350f, 480f, 700f), UIBuilder.PanelLightColor);
            vehicleDetailPanel = panel.gameObject;

            UIBuilder.Label(panel, "VDTitle", "基地车详情", 32, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, 16f, 300f, 42f));
            var close = UIBuilder.ButtonRect(panel, "VDClose", "×", 28, new Color(0.25f, 0.27f, 0.32f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(418f, 16f, 42f, 42f));
            close.onClick.AddListener(() => vehicleDetailPanel.SetActive(false));

            UIBuilder.Label(panel, "VDHeader", "部件        等级    耐久度            升级", 20, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, 70f, 440f, 26f));

            float y = 108f;
            int partIndex = 0;
            foreach (var part in vehicleStats.parts)
            {
                var row = new PartRow();
                row.Name = UIBuilder.Label(panel, part.displayName + "Name", part.displayName, 22, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, y, 120f, 30f));
                row.Level = UIBuilder.Label(panel, part.displayName + "Level", "Lv." + part.level, 22, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(142f, y, 50f, 30f));
                row.DurFill = UIBuilder.Bar(panel, part.displayName + "Dur", new Color(0.30f, 0.75f, 0.45f), UIBuilder.FromTop(192f, y + 5f, 96f, 20f), out _);
                row.DurText = UIBuilder.Label(panel, part.displayName + "DurVal", "", 18, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(292f, y + 3f, 46f, 26f));

                int idx = partIndex;
                row.UpgradeBtn = UIBuilder.ButtonRect(panel, part.displayName + "UpgBtn", "升级", 20,
                    new Color(0.24f, 0.30f, 0.42f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(344f, y, 96f, 38f));
                row.UpgradeBtn.onClick.AddListener(() =>
                {
                    var up = VehicleUpgradeSystem.Instance;
                    if (up != null) up.TryUpgrade(idx);
                });

                row.CostText = UIBuilder.Label(panel, part.displayName + "Cost", "", 16, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, y + 46f, 420f, 24f));

                partRows.Add(row);
                y += 96f;
                partIndex++;
            }

            // 阶段3：损毁警告与维修按钮
            destroyedWarning = UIBuilder.Label(panel, "VDWarning", "警告：发动机已损毁，车辆无法行驶！", 24,
                new Color(1f, 0.35f, 0.3f), TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, 596f, 440f, 32f));
            destroyedWarning.gameObject.SetActive(false);

            repairBtn = UIBuilder.ButtonRect(panel, "VDRepair", "维修（消耗钢材×2）", 24,
                new Color(0.22f, 0.36f, 0.24f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(90f, 636f, 300f, 52f));
            repairBtn.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Survival != null) gm.Survival.TryRepairVehicle();
            });
            repairBtn.gameObject.SetActive(false);

            vehicleDetailPanel.SetActive(false);
        }

        // ---- 底部中央：采集提示 ----

        void BuildGatherPrompt(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "GatherPrompt",
                UIBuilder.Anchored(new Vector2(0.5f, 0f), -120f, 26f, 240f, 100f), UIBuilder.PanelLightColor);

            gatherBtn = UIBuilder.ButtonRect(panel, "GatherBtn", "采集（E）", 26, UIBuilder.ButtonColor, UIBuilder.TextColor, UIBuilder.FromTop(14f, 12f, 212f, 52f));
            gatherBtn.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Gathering != null) gm.Gathering.TryStartGather();
            });
            gatherLabel = gatherBtn.GetComponentInChildren<Text>();

            gatherProgressFill = UIBuilder.Bar(panel, "GatherProgress", new Color(0.35f, 0.85f, 0.45f), UIBuilder.FromTop(14f, 72f, 212f, 12f), out _);

            panel.gameObject.SetActive(false);
            gatherPrompt = panel.gameObject;
        }

        // ---- 资源面板 ----

        GameObject BuildResourcePanel(Transform root, string objName, string title, List<ResourceItem> items, List<ResourceRow> rows, bool backpackMode)
        {
            var panel = UIBuilder.PanelRect(root, objName,
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -560f, -330f, 500f, 660f), UIBuilder.PanelLightColor);
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.resourcePanelSprite : null);

            UIBuilder.Label(panel, objName + "Title", title, 32, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, 16f, 320f, 42f));
            var close = UIBuilder.ButtonRect(panel, objName + "Close", "×", 28, new Color(0.25f, 0.27f, 0.32f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(438f, 16f, 42f, 42f));
            var self = panel.gameObject;
            close.onClick.AddListener(() => self.SetActive(false));

            float y = 84f;
            foreach (var item in items)
            {
                var row = new ResourceRow();
                var icon = UIBuilder.ImageRect(panel, item.key + "Icon", item.iconColor, UIBuilder.FromTop(22f, y + 2f, 44f, 44f));
                var iconSprite = UISkin.GetIcon(item.key);
                if (iconSprite != null) { icon.sprite = iconSprite; icon.color = Color.white; icon.preserveAspect = true; }
                row.Name = UIBuilder.Label(panel, item.key + "Name", item.displayName, 26, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(80f, y + 8f, 200f, 34f));

                if (backpackMode && IsConsumable(item.key))
                {
                    row.Amount = UIBuilder.Label(panel, item.key + "Amt", item.amount.ToString(), 26, UIBuilder.TextColor, TextAnchor.MiddleRight, UIBuilder.FromTop(270f, y + 8f, 110f, 34f));

                    string useLabel = item.key == "fuel" ? "加注" : "使用";
                    var useBtn = UIBuilder.ButtonRect(panel, item.key + "Use", useLabel, 22, new Color(0.26f, 0.36f, 0.26f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(388f, y + 4f, 88f, 42f));
                    string key = item.key;
                    useBtn.onClick.AddListener(() => OnUseResource(key));
                }
                else
                {
                    row.Amount = UIBuilder.Label(panel, item.key + "Amt", item.amount.ToString(), 26, UIBuilder.TextColor, TextAnchor.MiddleRight, UIBuilder.FromTop(300f, y + 8f, 178f, 34f));
                }

                rows.Add(row);
                y += 80f;
            }
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        static bool IsConsumable(string key)
        {
            return key == "food" || key == "water" || key == "medicine" || key == "fuel";
        }

        void OnUseResource(string key)
        {
            var gm = GameManager.Instance;
            var survival = gm != null ? gm.Survival : null;
            if (survival == null) return;

            switch (key)
            {
                case "food": survival.TryEat(); break;
                case "water": survival.TryDrink(); break;
                case "medicine": survival.TryUseMedicine(); break;
                case "fuel": survival.TryRefuelVehicle(); break;
            }
        }

        // ---- 合成台面板 ----

        void BuildCraftingPanel(Transform root)
        {
            var panel = UIBuilder.PanelRect(root, "CraftingPanel",
                UIBuilder.Anchored(new Vector2(0.5f, 0.5f), -560f, -240f, 500f, 480f), UIBuilder.PanelLightColor);

            UIBuilder.Label(panel, "CraftTitle", "合成台", 32, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(20f, 16f, 300f, 42f));
            var close = UIBuilder.ButtonRect(panel, "CraftClose", "×", 28, new Color(0.25f, 0.27f, 0.32f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(438f, 16f, 42f, 42f));
            var self = panel.gameObject;
            close.onClick.AddListener(() => self.SetActive(false));

            var recipes = CraftingSystem.Recipes;
            float y = 80f;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];

                Color iconColor = new Color(0.7f, 0.7f, 0.7f);
                if (playerStats != null)
                {
                    var item = playerStats.FindBackpackItem(r.resultKey);
                    if (item != null) iconColor = item.iconColor;
                }
                var craftIcon = UIBuilder.ImageRect(panel, "CraftIcon" + i, iconColor, UIBuilder.FromTop(22f, y + 8f, 44f, 44f));
                var craftIconSprite = UISkin.GetIcon(r.resultKey);
                if (craftIconSprite != null) { craftIcon.sprite = craftIconSprite; craftIcon.color = Color.white; craftIcon.preserveAspect = true; }

                UIBuilder.Label(panel, "CraftName" + i,
                    "合成 " + CraftingSystem.ResourceDisplayName(r.resultKey) + " ×" + r.resultAmount,
                    24, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(80f, y + 4f, 214f, 32f));

                string costText = "耗材：";
                for (int k = 0; k < r.costKeys.Length; k++)
                {
                    if (k > 0) costText += " + ";
                    costText += CraftingSystem.ResourceDisplayName(r.costKeys[k]) + "×" + r.costAmounts[k];
                }
                UIBuilder.Label(panel, "CraftCost" + i, costText, 18, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(80f, y + 40f, 250f, 28f));

                var craftBtn = UIBuilder.ButtonRect(panel, "CraftBtn" + i, "合成", 22,
                    new Color(0.26f, 0.36f, 0.26f, 1f), UIBuilder.TextColor, UIBuilder.FromTop(318f, y + 18f, 130f, 50f));
                int idx = i;
                craftBtn.onClick.AddListener(() =>
                {
                    var c = CraftingSystem.Instance;
                    if (c != null) c.TryCraft(idx);
                });
                craftBtns.Add(craftBtn);

                y += 120f;
            }

            panel.gameObject.SetActive(false);
            craftingPanel = panel.gameObject;
        }

        // ---- 浮动摇杆 ----

        void BuildJoystick(Transform root)
        {
            var baseRt = UIBuilder.NewRect(root, "JoystickBase", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(0.5f, 0.5f),
                AnchorMax = new Vector2(0.5f, 0.5f),
                OffsetMin = new Vector2(-120f, -120f),
                OffsetMax = new Vector2(120f, 120f),
            });
            var baseImg = baseRt.gameObject.AddComponent<Image>();
            baseImg.sprite = UIBuilder.CircleSprite;
            baseImg.color = new Color(1f, 1f, 1f, 0.13f);
            baseImg.raycastTarget = false;

            var knobRt = UIBuilder.NewRect(baseRt, "JoystickKnob", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(0.5f, 0.5f),
                AnchorMax = new Vector2(0.5f, 0.5f),
                OffsetMin = new Vector2(-48f, -48f),
                OffsetMax = new Vector2(48f, 48f),
            });
            var knobImg = knobRt.gameObject.AddComponent<Image>();
            knobImg.sprite = UIBuilder.CircleSprite;
            knobImg.color = new Color(1f, 1f, 1f, 0.30f);
            knobImg.raycastTarget = false;

            baseRt.gameObject.SetActive(false);
            joystickBase = baseRt;
            joystickKnob = knobRt;
        }

        // ---- 面板开关 ----

        void TogglePanel(GameObject p)
        {
            if (p == null) return;
            bool open = !p.activeSelf;
            CloseAllPanels();
            p.SetActive(open);
        }

        void CloseAllPanels()
        {
            if (vehicleDetailPanel != null) vehicleDetailPanel.SetActive(false);
            if (inventoryPanel != null) inventoryPanel.SetActive(false);
            if (backpackPanel != null) backpackPanel.SetActive(false);
            if (craftingPanel != null) craftingPanel.SetActive(false);
        }

        // ---- 数据绑定 ----

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (playerStats != null && hpFill != null)
            {
                hpFill.fillAmount = Mathf.Clamp01(playerStats.hp / playerStats.hpMax);
                hpValue.text = Mathf.CeilToInt(playerStats.hp) + " / " + Mathf.CeilToInt(playerStats.hpMax);
                coinsValue.text = playerStats.coins.ToString("N0");
                UpdateResourceRows(inventoryRows, playerStats.baseInventory);
                UpdateResourceRows(backpackRows, playerStats.backpack);
            }

            var veh = gm.Vehicle;
            if (vehicleStats != null)
            {
                vehicleHpFill.fillAmount = Mathf.Clamp01(vehicleStats.hp / vehicleStats.hpMax);
                vehicleHpValue.text = Mathf.RoundToInt(vehicleStats.hp) + " / " + Mathf.RoundToInt(vehicleStats.hpMax);
                fuelFill.fillAmount = Mathf.Clamp01(vehicleStats.fuel / vehicleStats.fuelMax);
                fuelValue.text = Mathf.RoundToInt(vehicleStats.fuel) + " / " + Mathf.RoundToInt(vehicleStats.fuelMax);
                fuelFill.color = vehicleStats.fuel < vehicleStats.fuelMax * 0.2f
                    ? new Color(1f, 0.28f, 0.22f)
                    : new Color(0.95f, 0.60f, 0.15f);
                UpdatePartRows();

                if (miniView != null && miniView.texture == null && veh != null && veh.MiniViewTexture != null)
                    miniView.texture = veh.MiniViewTexture;

                // 阶段3：损毁警告、维修按钮、血条受击反馈
                bool destroyed = vehicleStats.hp <= 0f;
                if (destroyedWarning != null) destroyedWarning.gameObject.SetActive(destroyed);

                bool damaged = vehicleStats.hp < vehicleStats.hpMax;
                if (repairBtn != null)
                {
                    repairBtn.gameObject.SetActive(damaged);
                    repairBtn.interactable = gm.Survival != null;
                }

                if (vehicleStats.hp < prevVehicleHp) vehDmgFlashTimer = 0.35f;
                prevVehicleHp = vehicleStats.hp;
                vehDmgFlashTimer = Mathf.Max(0f, vehDmgFlashTimer - Time.deltaTime);
                vehicleHpFill.color = destroyed
                    ? new Color(1f, 0.1f, 0.1f)
                    : (vehDmgFlashTimer > 0f ? new Color(1f, 0.45f, 0.2f) : new Color(0.30f, 0.62f, 0.95f));
            }

            var clock = gm.Clock;
            if (clock != null)
            {
                int hh = Mathf.FloorToInt(clock.HourOfDay);
                int mm = Mathf.FloorToInt((clock.HourOfDay - hh) * 60f);
                dayText.text = "生存天数  第 " + clock.SurvivalDay + " 天";
                clockText.text = "游戏时间  第 " + clock.CurrentDay + " 天 " + hh.ToString("00") + ":" + mm.ToString("00");
                phaseText.text = clock.IsNight ? "夜晚" : "白天";
            }

            var survival = gm.Survival;
            if (survival != null && hungerFill != null)
            {
                hungerFill.fillAmount = Mathf.Clamp01(survival.Hunger / 100f);
                hungerValue.text = Mathf.RoundToInt(survival.Hunger) + " / 100";
                hungerFill.color = survival.Hunger >= 90f ? new Color(1f, 0.28f, 0.22f) : new Color(0.90f, 0.55f, 0.20f);
                thirstFill.fillAmount = Mathf.Clamp01(survival.Thirst / 100f);
                thirstValue.text = Mathf.RoundToInt(survival.Thirst) + " / 100";
                thirstFill.color = survival.Thirst >= 90f ? new Color(1f, 0.28f, 0.22f) : new Color(0.30f, 0.65f, 0.95f);
            }

            var gathering = gm.Gathering;
            if (gathering != null && gatherPrompt != null)
            {
                bool show = gathering.Gathering || gathering.Target != null || gathering.IsWaterTarget;
                gatherPrompt.SetActive(show);
                if (show)
                {
                    string targetName = gathering.Target != null ? gathering.Target.TypeDisplayName : "水";
                    gatherLabel.text = gathering.Gathering ? "采集中…" : ("采集：" + targetName + "（E）");
                    gatherProgressFill.fillAmount = gathering.Progress01;
                }
            }

            var input = gm.Controls;
            if (input != null && joystickBase != null)
            {
                bool active = input.JoystickActive;
                joystickBase.gameObject.SetActive(active);
                if (active)
                {
                    joystickBase.position = input.JoystickOrigin;
                    Vector2 off = Vector2.ClampMagnitude(input.JoystickPos - input.JoystickOrigin, 110f);
                    joystickKnob.position = (Vector2)joystickBase.position + off;
                }
            }

            // 阶段4：状态、下车/部署按钮、合成按钮可用性
            var mode = PlayerModeController.Instance;
            if (statusText != null)
            {
                string state = "行驶中";
                if (mode != null && mode.OnFoot) state = "步行中";
                else if (veh != null && veh.IsDeployed) state = "基地已部署";
                statusText.text = "状态：" + state;
            }

            if (footBtnLabel != null)
                footBtnLabel.text = mode != null && mode.OnFoot ? "返回车上" : "下车行动";

            if (deployBtnLabel != null)
                deployBtnLabel.text = veh != null && veh.IsDeployed ? "收起基地" : "部署基地";

            if (deployBtn != null)
                deployBtn.interactable = veh != null && Mathf.Abs(veh.Speed) < 1.5f && !(mode != null && mode.OnFoot);

            if (craftBtns.Count > 0)
            {
                var cs = CraftingSystem.Instance;
                for (int i = 0; i < craftBtns.Count; i++)
                    craftBtns[i].interactable = cs != null && cs.CanCraft(i);
            }
        }

        void UpdatePartRows()
        {
            if (vehicleStats == null) return;
            var up = VehicleUpgradeSystem.Instance;
            for (int i = 0; i < partRows.Count && i < vehicleStats.parts.Count; i++)
            {
                var part = vehicleStats.parts[i];
                var row = partRows[i];
                row.Level.text = "Lv." + part.level;
                row.DurFill.fillAmount = Mathf.Clamp01(part.durability / part.durabilityMax);
                row.DurText.text = Mathf.RoundToInt(part.durability).ToString();
                if (up != null)
                {
                    row.CostText.text = up.GetCostText(i) + "    " + up.GetEffectText(i);
                    row.UpgradeBtn.interactable = up.CanUpgrade(i);
                }
            }
        }

        void UpdateResourceRows(List<ResourceRow> rows, List<ResourceItem> items)
        {
            for (int i = 0; i < rows.Count && i < items.Count; i++)
            {
                rows[i].Amount.text = items[i].amount.ToString();
                rows[i].Name.text = items[i].displayName;
            }
        }
    }
}
