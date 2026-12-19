using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// HUD控制器：运行时构建全部UGUI界面。
    /// - 左上：玩家生命 / 钱币 / 基地车血量 / 能量（燃料）/ 饥饿 / 口渴
    /// - 右上：生存天数 + 游戏时间 + 昼夜
    /// - 底部中央：资源采集提示按钮与采集进度
    /// - 左下：基地车小画面（点击打开车辆详情面板）
    /// - 右下：基地库存 / 背包按钮与面板（背包内可使用/加注消耗品）
    /// - 触屏：浮动虚拟摇杆视觉
    /// 排版/颜色/字号见 Resources/Configs/UIConfig（GameConfig.UI，构建时读取）。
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

        // 滚动列表（背包/基地库存/合成台/车辆详情）
        UIScrollList backpackList;
        UIScrollList inventoryList;
        UIScrollList craftingList;
        UIScrollList vehicleList;

        // 阶段5
        GameObject titleOverlay;

        // 车辆详情：车灯开关行（位于车灯部件行下方）
        Button headlightBtn;
        Text headlightStateText;

        // 右下合成台入口按钮（下车步行时禁用）
        Button craftTabBtn;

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
            public Button UseBtn;
            public Button TransferBtn;
            public HoldRepeatButton TransferHold;
            public string Key;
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

        /// <summary>为面板套用美术Sprite：统一走 UIBuilder.ApplySliced，圆角半径自动归一化。</summary>
        static void ApplyPanelSprite(RectTransform panel, Sprite sprite)
        {
            if (sprite == null || panel == null) return;
            var img = panel.GetComponent<Image>();
            if (img == null) return;
            UIBuilder.ApplySliced(img, sprite, GameConfig.UI.panelCornerRadius);
        }

        /// <summary>右上角关闭按钮（位置=面板宽度-按钮尺寸-右边距-右侧预留区）。</summary>
        static Button BuildCloseButton(Transform panel, string name, float panelWidth, float rightReserve = 0f)
        {
            var ui = GameConfig.UI;
            return UIBuilder.ButtonRect(panel, name, "×", ui.fontSizeClose, ui.btnCloseColor, UIBuilder.TextColor,
                UIBuilder.FromTop(panelWidth - ui.closeButtonSize - ui.closeButtonRightMargin - rightReserve, ui.panelPadding, ui.closeButtonSize, ui.closeButtonSize));
        }

        /// <summary>滚动区可视范围与右侧竖版滑轨区域（面板内坐标）。</summary>
        static (UIRectDef viewport, UIRectDef bar, float slotWidth) BuildScrollAreas(float panelWidth, float panelHeight, float viewTop, float viewBottom)
        {
            var ui = GameConfig.UI;
            float viewW = panelWidth - ui.scrollLeftPad - (ui.scrollBarWidth + ui.scrollBarGap + ui.scrollLeftPad);
            var viewport = new UIRectDef { x = ui.scrollLeftPad, y = viewTop, width = viewW, height = viewBottom - viewTop };
            var bar = new UIRectDef
            {
                x = panelWidth - ui.scrollBarInset - ui.scrollBarWidth,
                y = ui.scrollBarInset,
                width = ui.scrollBarWidth,
                height = panelHeight - ui.scrollBarInset * 2f,
            };
            return (viewport, bar, viewW);
        }

        // ---- 标题界面 ----

        void BuildTitleOverlay(Transform root)
        {
            var ui = GameConfig.UI;
            var overlay = UIBuilder.PanelRect(root, "TitleOverlay",
                new UIBuilder.UIRect { AnchorMin = Vector2.zero, AnchorMax = Vector2.one, OffsetMin = Vector2.zero, OffsetMax = Vector2.zero },
                ui.titleOverlayColor);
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

            UIBuilder.Label(overlay, "GameTitle", "末日基地车", ui.fontSizeTitle, UIBuilder.TextColor, TextAnchor.MiddleCenter, ui.titleText.ToCenter());
            UIBuilder.Label(overlay, "GameSub", "DOOMSDAY BASE VEHICLE  ·  灰盒原型", ui.fontSizeSmall, UIBuilder.TextDimColor, TextAnchor.MiddleCenter, ui.titleSub.ToCenter());

            bool hasSave = SaveSystem.HasSave;
            if (hasSave)
            {
                var cont = UIBuilder.ButtonRect(overlay, "BtnContinue", "继续游戏", ui.fontSizeTitleButton, ui.btnContinueColor, UIBuilder.TextColor, ui.titleContinue.ToCenter());
                cont.onClick.AddListener(ContinueGame);

                var restart = UIBuilder.ButtonRect(overlay, "BtnRestart", "重新开始", ui.fontSizeNormal, ui.btnRestartColor, UIBuilder.TextColor, ui.titleRestart.ToCenter());
                restart.onClick.AddListener(RestartGame);
            }
            else
            {
                var start = UIBuilder.ButtonRect(overlay, "BtnStart", "开始游戏", ui.fontSizeTitleButton, ui.btnContinueColor, UIBuilder.TextColor, ui.titleStart.ToCenter());
                start.onClick.AddListener(StartFreshGame);
            }

            // 退出游戏：WebGL / 微信小游戏无法退出程序，不显示该按钮
#if !UNITY_WEBGL || UNITY_EDITOR
            {
                // 无存档时上方少一个按钮，退出按钮上移一格保持等距
                float quitY = hasSave ? ui.titleQuit.y : ui.titleQuit.y + (ui.titleStart.y - ui.titleRestart.y);
                var quitRect = new UIRectDef { x = ui.titleQuit.x, y = quitY, width = ui.titleQuit.width, height = ui.titleQuit.height };
                var quitBtn = UIBuilder.ButtonRect(overlay, "BtnQuit", "退出游戏", ui.fontSizeNormal, ui.btnRestartColor, UIBuilder.TextColor, quitRect.ToCenter());
                quitBtn.onClick.AddListener(QuitGame);
            }
#endif

            UIBuilder.Label(overlay, "ControlHint",
                "W/S 前进倒车 · A/D 转向 · E 采集 · B 部署基地 · F 下车/上车 · Q/E 环绕视角 · 滚轮缩放",
                ui.fontSizeTiny, UIBuilder.TextDimColor, TextAnchor.MiddleCenter, ui.titleHint.ToCenter());

            Time.timeScale = 0f;   // 标题期间暂停游戏
        }

        /// <summary>退出游戏（编辑器内停止 Play 模式）。</summary>
        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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
            var ui = GameConfig.UI;
            var panel = UIBuilder.PanelRect(root, "TopLeftPanel", ui.topLeftPanel.ToTopLeft());
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.topLeftPanelSprite : null);

            float y = ui.statFirstY;
            hpFill = StatRow(panel, "玩家生命", ui.hpBarColor, ref y, out hpValue);

            // 货币图标与数字使用独立坐标（coinsIconX/coinsIconY、coinsValueX/coinsValueY），
            // 不与其它数值行共用 y 流，调整位置不会影响其他数值行
            var coinsIconImg = UIBuilder.ImageRect(panel, "CoinsIcon", ui.coinsIconColor,
                UIBuilder.FromTop(ui.coinsIconX, ui.coinsIconY, ui.coinsIconSize, ui.coinsIconSize));
            var coinSprite = UISkin.Instance != null ? UISkin.Instance.coinSprite : null;
            if (coinSprite != null) UIBuilder.ApplySimple(coinsIconImg, coinSprite);
            coinsValue = UIBuilder.Label(panel, "CoinsValue", "0", ui.fontSizeLarge, UIBuilder.TextColor, TextAnchor.MiddleLeft,
                UIBuilder.FromTop(ui.coinsValueX, ui.coinsValueY, ui.coinsValueWidth, ui.coinsValueHeight));
            y += ui.coinsRowHeight;

            vehicleHpFill = StatRow(panel, "基地车血量", ui.vehicleHpBarColor, ref y, out vehicleHpValue);
            fuelFill = StatRow(panel, "能量（燃料）", ui.fuelBarColor, ref y, out fuelValue);
            hungerFill = StatRow(panel, "饥饿", ui.hungerBarColor, ref y, out hungerValue);
            thirstFill = StatRow(panel, "口渴", ui.thirstBarColor, ref y, out thirstValue);
        }

        Image StatRow(Transform parent, string title, Color barColor, ref float y, out Text value)
        {
            var ui = GameConfig.UI;
            UIBuilder.Label(parent, title + "Label", title, ui.fontSizeNormal, UIBuilder.TextColor, TextAnchor.MiddleLeft, UIBuilder.FromTop(ui.statLabelX, y, ui.statLabelWidth, ui.statLabelHeight));
            value = UIBuilder.Label(parent, title + "Value", "", ui.fontSizeNormal, UIBuilder.TextColor, TextAnchor.MiddleRight, UIBuilder.FromTop(ui.statValueX, y, ui.statValueWidth, ui.statValueHeight));
            Image fill = UIBuilder.Bar(parent, title + "Bar", barColor, UIBuilder.FromTop(ui.statLabelX, y + ui.statBarYOffset, ui.statBarWidth, ui.statBarHeight), out _);
            y += ui.statRowHeight;
            return fill;
        }

        // ---- 右上：时间 ----

        void BuildTopRight(Transform root)
        {
            var ui = GameConfig.UI;
            var panel = UIBuilder.PanelRect(root, "TopRightPanel", ui.topRightPanel.ToTopRight());
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.topRightPanelSprite : null);
            dayText = UIBuilder.Label(panel, "DayText", "生存天数  第 1 天", ui.fontSizeLarge, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.topRightDay.FromTopAt(ui.topRightDay.y));
            clockText = UIBuilder.Label(panel, "ClockText", "游戏时间  第 1 天 08:00", ui.fontSizeLarge, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.topRightClock.FromTopAt(ui.topRightClock.y));
            phaseText = UIBuilder.Label(panel, "PhaseText", "白天", ui.fontSizeMedium, UIBuilder.TextDimColor, TextAnchor.MiddleRight, ui.topRightPhase.FromTopAt(ui.topRightPhase.y));
            statusText = UIBuilder.Label(panel, "StatusText", "状态：行驶中", ui.fontSizeNormal, ui.statusTextColor, TextAnchor.MiddleLeft, ui.topRightStatus.FromTopAt(ui.topRightStatus.y));
        }

        // ---- 左下：基地车小画面 ----

        void BuildBottomLeft(Transform root)
        {
            var ui = GameConfig.UI;
            var panel = UIBuilder.PanelRect(root, "BottomLeftPanel", ui.bottomLeftPanel.ToBottomLeft());
            ApplyPanelSprite(panel, UISkin.Instance != null ? UISkin.Instance.bottomLeftPanelSprite : null);

            var miniRt = UIBuilder.NewRect(panel, "MiniView", ui.miniView.FromTopAt(ui.miniView.y));
            miniView = miniRt.gameObject.AddComponent<RawImage>();
            miniView.color = Color.white;
            miniView.raycastTarget = false;

            var btnRt = UIBuilder.NewRect(panel, "MiniViewButton", ui.miniView.FromTopAt(ui.miniView.y));
            var btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.color = ui.miniViewHitColor;
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() => TogglePanel(vehicleDetailPanel));

            UIBuilder.Label(panel, "MiniLabel", "基地车 · 点击查看", ui.fontSizeSmall, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, ui.miniLabel.FromTopAt(ui.miniLabel.y));
        }

        // ---- 右下：按钮 ----

        /// <summary>图标按钮的底部文字区（贴图自带图标，文字落在底部预留带内）。</summary>
        static UIBuilder.UIRect IconButtonLabelArea(UIRectDef def)
        {
            var ui = GameConfig.UI;
            float h = Mathf.Max(0f, ui.btnIconLabelHeight);
            float top = def.height - ui.btnIconLabelBottomInset - h;
            return UIBuilder.FromTop(2f, top, def.width - 4f, h);
        }

        void BuildBottomRight(Transform root)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;
            var panel = UIBuilder.PanelRect(root, "BottomRightPanel", ui.bottomRightPanel.ToBottomRight());
            ApplyPanelSprite(panel, skin != null ? skin.bottomRightPanelSprite : null);

            // 五个功能按钮：专属贴图（自带图标）+ 底部文字区，与其他按钮共用统一九宫格绘制入口
            var btnBackpack = UIBuilder.ButtonRect(panel, "BtnBackpack", "背包", ui.fontSizeTiny, UIBuilder.ButtonColor, UIBuilder.TextColor,
                ui.btnBackpack.FromTopAt(ui.btnBackpack.y), skin != null ? skin.btnBackpackSprite : null, IconButtonLabelArea(ui.btnBackpack));
            btnBackpack.onClick.AddListener(() => TogglePanel(backpackPanel));

            var btnInventory = UIBuilder.ButtonRect(panel, "BtnInventory", "基地库存", ui.fontSizeTiny, UIBuilder.ButtonColor, UIBuilder.TextColor,
                ui.btnInventory.FromTopAt(ui.btnInventory.y), skin != null ? skin.btnInventorySprite : null, IconButtonLabelArea(ui.btnInventory));
            btnInventory.onClick.AddListener(() => TogglePanel(inventoryPanel));

            var btnCraft = UIBuilder.ButtonRect(panel, "BtnCraft", "合成台", ui.fontSizeTiny, UIBuilder.ButtonColor, UIBuilder.TextColor,
                ui.btnCraft.FromTopAt(ui.btnCraft.y), skin != null ? skin.btnCraftSprite : null, IconButtonLabelArea(ui.btnCraft));
            btnCraft.onClick.AddListener(() =>
            {
                // 只有上车状态才允许打开合成台
                var m = PlayerModeController.Instance;
                if (m != null && m.OnFoot) return;
                TogglePanel(craftingPanel);
            });
            craftTabBtn = btnCraft;

            footBtn = UIBuilder.ButtonRect(panel, "BtnFoot", "下车行动", ui.fontSizeTiny, ui.btnFootColor, UIBuilder.TextColor,
                ui.btnFoot.FromTopAt(ui.btnFoot.y), skin != null ? skin.btnFootSprite : null, IconButtonLabelArea(ui.btnFoot));
            footBtn.onClick.AddListener(() =>
            {
                var m = PlayerModeController.Instance;
                if (m != null) m.ToggleFoot();
            });
            footBtnLabel = footBtn.GetComponentInChildren<Text>();

            deployBtn = UIBuilder.ButtonRect(panel, "BtnDeploy", "部署基地", ui.fontSizeTiny, ui.btnDeployColor, UIBuilder.TextColor,
                ui.btnDeploy.FromTopAt(ui.btnDeploy.y), skin != null ? skin.btnDeploySprite : null, IconButtonLabelArea(ui.btnDeploy));
            deployBtn.onClick.AddListener(() =>
            {
                var v = GameManager.Instance != null ? GameManager.Instance.Vehicle : null;
                if (v != null) v.ToggleDeploy();
            });
            deployBtnLabel = deployBtn.GetComponentInChildren<Text>();
        }

        // ---- 车辆详情面板（滚动列表：部件行 = 物品框） ----

        void BuildVehiclePanel(Transform root)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;
            var panel = UIBuilder.PanelRect(root, "VehicleDetailPanel", ui.vehiclePanel.ToCenter(), UIBuilder.PanelLightColor);
            ApplyPanelSprite(panel, skin != null ? skin.resourcePanelSprite : null);
            vehicleDetailPanel = panel.gameObject;

            UIBuilder.Label(panel, "VDTitle", "基地车详情", ui.fontSizePanelTitle, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.vehicleTitle.FromTopAt(ui.vehicleTitle.y));
            var close = BuildCloseButton(panel, "VDClose", ui.vehiclePanel.width, ui.scrollBarInset + ui.scrollBarWidth + 6f);
            close.onClick.AddListener(() => vehicleDetailPanel.SetActive(false));

            UIBuilder.Label(panel, "VDHeader", "部件        等级    耐久度            升级", ui.fontSizeSmall, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, ui.vehicleHeader.FromTopAt(ui.vehicleHeader.y));

            // 滚动区：表头之下、警告/维修按钮之上；滑轨贴底板右边缘、与底板对齐高度
            float viewTop = ui.vehicleHeader.y + ui.vehicleHeader.height + 8f;
            float viewBottom = ui.vehicleWarning.y - 8f;
            var (viewportArea, barArea, slotW) = BuildScrollAreas(ui.vehiclePanel.width, ui.vehiclePanel.height, viewTop, viewBottom);
            vehicleList = UIScrollList.Create(panel, viewportArea, barArea);

            int partIndex = 0;
            foreach (var part in vehicleStats.parts)
            {
                var row = new PartRow();
                var slot = UIScrollList.CreateSlot(vehicleList.Content, part.displayName + "Row", ui.partRowHeight);

                row.Name = UIBuilder.Label(slot, part.displayName + "Name", part.displayName, ui.fontSizeMedium, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.partName.FromTopAt(ui.partName.y));
                row.Level = UIBuilder.Label(slot, part.displayName + "Level", "Lv." + part.level, ui.fontSizeMedium, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, ui.partLevel.FromTopAt(ui.partLevel.y));
                row.DurFill = UIBuilder.Bar(slot, part.displayName + "Dur", ui.partDurBarColor, ui.partDurBar.FromTopAt(ui.partDurBar.y), out _);
                row.DurText = UIBuilder.Label(slot, part.displayName + "DurVal", "", ui.fontSizeTiny, UIBuilder.TextDimColor, TextAnchor.MiddleLeft, ui.partDurVal.FromTopAt(ui.partDurVal.y));

                int idx = partIndex;
                float upgX = slotW - ui.partUpgradeBtn.width - 20f;
                row.UpgradeBtn = UIBuilder.ButtonRect(slot, part.displayName + "UpgBtn", "升级", ui.fontSizeSmall, ui.btnUpgradeColor, UIBuilder.TextColor,
                    UIBuilder.FromTop(upgX, ui.partUpgradeBtn.y, ui.partUpgradeBtn.width, ui.partUpgradeBtn.height));
                row.UpgradeBtn.onClick.AddListener(() =>
                {
                    var up = VehicleUpgradeSystem.Instance;
                    if (up != null) up.TryUpgrade(idx);
                });

                float costW = slotW - ui.partCost.x - 12f;
                row.CostText = UIBuilder.Label(slot, part.displayName + "Cost", "", ui.fontSizeMini, UIBuilder.TextDimColor, TextAnchor.MiddleLeft,
                    UIBuilder.FromTop(ui.partCost.x, ui.partCost.y, costW, ui.partCost.height));

                partRows.Add(row);
                partIndex++;
            }

            // 车灯开关行：紧接在车灯部件行下方，复用部件行（物品框）与升级按钮样式
            {
                var slot = UIScrollList.CreateSlot(vehicleList.Content, "HeadlightSwitchRow", ui.partRowHeight);
                UIBuilder.Label(slot, "HeadlightSwitchName", "车灯开关", ui.fontSizeMedium, UIBuilder.TextColor, TextAnchor.MiddleLeft,
                    ui.partName.FromTopAt(ui.partName.y));
                headlightStateText = UIBuilder.Label(slot, "HeadlightSwitchState", "已关闭", ui.fontSizeMedium, UIBuilder.TextDimColor, TextAnchor.MiddleLeft,
                    ui.partLevel.FromTopAt(ui.partLevel.y));
                float swX = slotW - ui.partUpgradeBtn.width - 20f;
                headlightBtn = UIBuilder.ButtonRect(slot, "HeadlightToggleBtn", "开关灯", ui.fontSizeSmall, ui.btnUpgradeColor, UIBuilder.TextColor,
                    UIBuilder.FromTop(swX, ui.partUpgradeBtn.y, ui.partUpgradeBtn.width, ui.partUpgradeBtn.height));
                headlightBtn.onClick.AddListener(() =>
                {
                    var v = GameManager.Instance != null ? GameManager.Instance.Vehicle : null;
                    if (v != null) v.ToggleHeadlights();
                });
                float hintW = slotW - ui.partCost.x - 12f;
                UIBuilder.Label(slot, "HeadlightSwitchHint", "手动开关车灯（升级可提升照射距离与强度）", ui.fontSizeMini, UIBuilder.TextDimColor,
                    TextAnchor.MiddleLeft, UIBuilder.FromTop(ui.partCost.x, ui.partCost.y, hintW, ui.partCost.height));
            }

            // 阶段3：损毁警告与维修按钮
            destroyedWarning = UIBuilder.Label(panel, "VDWarning", "警告：发动机已损毁，车辆无法行驶！", ui.fontSizeNormal,
                ui.warningTextColor, TextAnchor.MiddleLeft, ui.vehicleWarning.FromTopAt(ui.vehicleWarning.y));
            destroyedWarning.gameObject.SetActive(false);

            repairBtn = UIBuilder.ButtonRect(panel, "VDRepair", "维修（消耗钢材×" + GameConfig.Survival.repairSteelCost + "）", ui.fontSizeNormal,
                ui.btnRepairColor, UIBuilder.TextColor, ui.vehicleRepair.FromTopAt(ui.vehicleRepair.y));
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
            var ui = GameConfig.UI;
            var panel = UIBuilder.PanelRect(root, "GatherPrompt", ui.gatherPanel.ToBottomCenter(), UIBuilder.PanelLightColor);

            gatherBtn = UIBuilder.ButtonRect(panel, "GatherBtn", "采集（E）", ui.fontSizeLarge, UIBuilder.ButtonColor, UIBuilder.TextColor, ui.gatherButton.FromTopAt(ui.gatherButton.y));
            gatherBtn.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Gathering != null) gm.Gathering.TryStartGather();
            });
            gatherLabel = gatherBtn.GetComponentInChildren<Text>();

            gatherProgressFill = UIBuilder.Bar(panel, "GatherProgress", ui.gatherBarColor, ui.gatherProgressBar.FromTopAt(ui.gatherProgressBar.y), out _);

            panel.gameObject.SetActive(false);
            gatherPrompt = panel.gameObject;
        }

        // ---- 资源面板（滚动列表：物品框行） ----

        GameObject BuildResourcePanel(Transform root, string objName, string title, List<ResourceItem> items, List<ResourceRow> rows, bool backpackMode)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;
            var panel = UIBuilder.PanelRect(root, objName, ui.resourcePanel.ToCenter(), UIBuilder.PanelLightColor);
            ApplyPanelSprite(panel, skin != null ? skin.resourcePanelSprite : null);

            UIBuilder.Label(panel, objName + "Title", title, ui.fontSizePanelTitle, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.resourceTitle.FromTopAt(ui.resourceTitle.y));
            var close = BuildCloseButton(panel, objName + "Close", ui.resourcePanel.width, ui.scrollBarInset + ui.scrollBarWidth + 6f);
            var self = panel.gameObject;
            close.onClick.AddListener(() => self.SetActive(false));

            // 滚动区：标题之下；滑轨贴底板右边缘、与底板对齐高度
            float viewTop = ui.resourceTitle.y + ui.resourceTitle.height + 10f;
            float viewBottom = ui.resourcePanel.height - ui.scrollBottomPad;
            var (viewportArea, barArea, slotW) = BuildScrollAreas(ui.resourcePanel.width, ui.resourcePanel.height, viewTop, viewBottom);
            var list = UIScrollList.Create(panel, viewportArea, barArea);
            if (backpackMode) backpackList = list;
            else inventoryList = list;

            foreach (var item in items)
            {
                var row = new ResourceRow();
                var slot = UIScrollList.CreateSlot(list.Content, item.key + "Row", ui.resourceRowHeight);

                var icon = UIBuilder.ImageRect(slot, item.key + "Icon", item.iconColor, ui.resIcon.FromTopAt(ui.resIcon.y));
                var iconSprite = UISkin.GetIcon(item.key);
                if (iconSprite != null) { icon.sprite = iconSprite; icon.color = Color.white; icon.preserveAspect = true; }
                row.Name = UIBuilder.Label(slot, item.key + "Name", item.displayName, ui.fontSizeLarge, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.resName.FromTopAt(ui.resName.y));

                // 数量列（背包/基地库存统一位置）
                var amtDef = backpackMode ? ui.resAmountBackpack : ui.resAmountBase;
                row.Amount = UIBuilder.Label(slot, item.key + "Amt", item.amount.ToString(), ui.fontSizeLarge, UIBuilder.TextColor, TextAnchor.MiddleRight,
                    amtDef.FromTopAt(amtDef.y));

                string key = item.key;

                // 行中间：转移按钮（点击转移 1 个；长按连续转移并逐渐加快）
                var transferBtn = UIBuilder.ButtonRect(slot, objName + "_" + key + "Transfer",
                    backpackMode ? "存入基地" : "存入背包", ui.fontSizeTiny, ui.btnUpgradeColor, UIBuilder.TextColor,
                    ui.resTransferBtn.FromTopAt(ui.resTransferBtn.y));
                var hold = transferBtn.gameObject.AddComponent<HoldRepeatButton>();
                hold.onTrigger = () =>
                {
                    if (playerStats == null) return;
                    // 下车步行时不能存取（基地不在身边）：按钮禁用 + 逻辑兜底
                    if (PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot) return;
                    if (backpackMode) playerStats.TransferBackpackToBase(key);
                    else playerStats.TransferBaseToBackpack(key);
                };
                row.TransferBtn = transferBtn;
                row.TransferHold = hold;

                // 右侧：消耗品使用按钮（背包与基地库存共用；显隐/可用性由 UpdateUseButtons 按状态控制）
                if (IsConsumable(key))
                {
                    string useLabel = key == "fuel" ? "加注" : "使用";
                    var useBtn = UIBuilder.ButtonRect(slot, objName + "_" + key + "Use", useLabel, ui.fontSizeMedium, ui.btnUseColor, UIBuilder.TextColor,
                        ui.resUseBtn.FromTopAt(ui.resUseBtn.y));
                    useBtn.onClick.AddListener(() => OnUseResource(key));
                    row.Key = key;
                    row.UseBtn = useBtn;
                }

                rows.Add(row);
            }
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        static bool IsConsumable(string key)
        {
            return key == "food" || key == "water" || key == "medicine" || key == "fuel";
        }

        /// <summary>背包行是否显示使用按钮：不需要该消耗品时不显示
        /// （饥饿=0 隐藏食物、口渴=0 隐藏水、玩家满血隐藏药品、基地车燃料已满隐藏加注）。</summary>
        bool ShouldShowUseButton(string key)
        {
            var gm = GameManager.Instance;
            var survival = gm != null ? gm.Survival : null;
            switch (key)
            {
                case "food": return survival != null && survival.Hunger > 10f;
                case "water": return survival != null && survival.Thirst > 10f;
                case "medicine": return playerStats != null && playerStats.hp < playerStats.hpMax - 10f;
                case "fuel": return vehicleStats != null && vehicleStats.fuel < vehicleStats.fuelMax - 10f;
            }
            return true;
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

        // ---- 合成台面板（滚动列表：配方行 = 物品框） ----

        void BuildCraftingPanel(Transform root)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;
            var panel = UIBuilder.PanelRect(root, "CraftingPanel", ui.craftingPanel.ToCenter(), UIBuilder.PanelLightColor);
            ApplyPanelSprite(panel, skin != null ? skin.resourcePanelSprite : null);

            UIBuilder.Label(panel, "CraftTitle", "合成台", ui.fontSizePanelTitle, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.craftingTitle.FromTopAt(ui.craftingTitle.y));
            var close = BuildCloseButton(panel, "CraftClose", ui.craftingPanel.width, ui.scrollBarInset + ui.scrollBarWidth + 6f);
            var self = panel.gameObject;
            close.onClick.AddListener(() => self.SetActive(false));

            // 滚动区：标题之下；滑轨贴底板右边缘、与底板对齐高度
            float viewTop = ui.craftingTitle.y + ui.craftingTitle.height + 10f;
            float viewBottom = ui.craftingPanel.height - ui.scrollBottomPad;
            var (viewportArea, barArea, slotW) = BuildScrollAreas(ui.craftingPanel.width, ui.craftingPanel.height, viewTop, viewBottom);
            craftingList = UIScrollList.Create(panel, viewportArea, barArea);

            var recipes = CraftingSystem.Recipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                var slot = UIScrollList.CreateSlot(craftingList.Content, "CraftRow" + i, ui.craftingRowHeight);

                Color iconColor = ui.craftIconFallbackColor;
                if (playerStats != null)
                {
                    var item = playerStats.FindBackpackItem(EconomyConfig.Key(r.result));
                    if (item != null) iconColor = item.iconColor;
                }
                var craftIcon = UIBuilder.ImageRect(slot, "CraftIcon" + i, iconColor, ui.craftIcon.FromTopAt(ui.craftIcon.y));
                var craftIconSprite = UISkin.GetIcon(EconomyConfig.Key(r.result));
                if (craftIconSprite != null) { craftIcon.sprite = craftIconSprite; craftIcon.color = Color.white; craftIcon.preserveAspect = true; }

                UIBuilder.Label(slot, "CraftName" + i,
                    "合成 " + EconomyConfig.DisplayName(r.result) + " ×" + r.resultAmount,
                    ui.fontSizeNormal, UIBuilder.TextColor, TextAnchor.MiddleLeft, ui.craftName.FromTopAt(ui.craftName.y));

                string costText = "耗材：";
                for (int k = 0; k < r.costs.Length; k++)
                {
                    if (k > 0) costText += " + ";
                    costText += EconomyConfig.DisplayName(r.costs[k].type) + "×" + r.costs[k].amount;
                }

                // 右侧对齐：合成按钮靠右，耗材文本在其左侧自动收窄
                float btnX = slotW - ui.craftBtn.width - 20f;
                float costW = btnX - ui.craftCost.x - 12f;
                UIBuilder.Label(slot, "CraftCost" + i, costText, ui.fontSizeTiny, UIBuilder.TextDimColor, TextAnchor.MiddleLeft,
                    UIBuilder.FromTop(ui.craftCost.x, ui.craftCost.y, costW, ui.craftCost.height));

                var craftBtn = UIBuilder.ButtonRect(slot, "CraftBtn" + i, "合成", ui.fontSizeMedium, ui.btnUseColor, UIBuilder.TextColor,
                    UIBuilder.FromTop(btnX, ui.craftBtn.y, ui.craftBtn.width, ui.craftBtn.height));
                int idx = i;
                craftBtn.onClick.AddListener(() =>
                {
                    var c = CraftingSystem.Instance;
                    if (c != null) c.TryCraft(idx);
                });
                craftBtns.Add(craftBtn);
            }

            panel.gameObject.SetActive(false);
            craftingPanel = panel.gameObject;
        }

        // ---- 浮动摇杆 ----

        void BuildJoystick(Transform root)
        {
            var ui = GameConfig.UI;
            float half = ui.joystickBaseSize * 0.5f;
            var baseRt = UIBuilder.NewRect(root, "JoystickBase", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(0.5f, 0.5f),
                AnchorMax = new Vector2(0.5f, 0.5f),
                OffsetMin = new Vector2(-half, -half),
                OffsetMax = new Vector2(half, half),
            });
            var baseImg = baseRt.gameObject.AddComponent<Image>();
            baseImg.sprite = UIBuilder.CircleSprite;
            baseImg.color = new Color(1f, 1f, 1f, ui.joystickBaseAlpha);
            baseImg.raycastTarget = false;

            float knobHalf = ui.joystickKnobSize * 0.5f;
            var knobRt = UIBuilder.NewRect(baseRt, "JoystickKnob", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(0.5f, 0.5f),
                AnchorMax = new Vector2(0.5f, 0.5f),
                OffsetMin = new Vector2(-knobHalf, -knobHalf),
                OffsetMax = new Vector2(knobHalf, knobHalf),
            });
            var knobImg = knobRt.gameObject.AddComponent<Image>();
            knobImg.sprite = UIBuilder.CircleSprite;
            knobImg.color = new Color(1f, 1f, 1f, ui.joystickKnobAlpha);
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
            if (open) ListFor(p)?.ResetToTop();   // 每次打开回到列表顶部
        }

        UIScrollList ListFor(GameObject p)
        {
            if (p == backpackPanel) return backpackList;
            if (p == inventoryPanel) return inventoryList;
            if (p == craftingPanel) return craftingList;
            if (p == vehicleDetailPanel) return vehicleList;
            return null;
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

            var ui = GameConfig.UI;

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
                fuelFill.color = vehicleStats.fuel < vehicleStats.fuelMax * 0.2f ? ui.dangerColor : ui.fuelBarColor;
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
                    // 下车步行时不能执行基地车相关操作（修车）
                    repairBtn.interactable = gm.Survival != null && !(PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot);
                }

                if (vehicleStats.hp < prevVehicleHp) vehDmgFlashTimer = 0.35f;
                prevVehicleHp = vehicleStats.hp;
                vehDmgFlashTimer = Mathf.Max(0f, vehDmgFlashTimer - Time.deltaTime);
                vehicleHpFill.color = destroyed
                    ? ui.vehicleHpDestroyedColor
                    : (vehDmgFlashTimer > 0f ? ui.vehicleHpFlashColor : ui.vehicleHpBarColor);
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
                float htMax = GameConfig.Survival.hungerThirstMax;
                hungerFill.fillAmount = Mathf.Clamp01(survival.Hunger / htMax);
                hungerValue.text = Mathf.RoundToInt(survival.Hunger) + " / " + Mathf.RoundToInt(htMax);
                hungerFill.color = survival.Hunger >= 90f ? ui.dangerColor : ui.hungerBarColor;
                thirstFill.fillAmount = Mathf.Clamp01(survival.Thirst / htMax);
                thirstValue.text = Mathf.RoundToInt(survival.Thirst) + " / " + Mathf.RoundToInt(htMax);
                thirstFill.color = survival.Thirst >= 90f ? ui.dangerColor : ui.thirstBarColor;
            }

            UpdateUseButtons();

            var gathering = gm.Gathering;
            if (gathering != null && gatherPrompt != null)
            {
                // 只有下车步行状态才允许采集（在车上不显示采集提示）
                bool gatherOnFoot = PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot;
                bool show = gatherOnFoot && (gathering.Gathering || gathering.Target != null || gathering.IsWaterTarget);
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
                    Vector2 off = Vector2.ClampMagnitude(input.JoystickPos - input.JoystickOrigin, GameConfig.Settings.joystickRadius);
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
                deployBtn.interactable = veh != null && Mathf.Abs(veh.Speed) < GameConfig.Vehicle.deployMaxSpeed && !(mode != null && mode.OnFoot);

            // 合成台入口：只有上车状态可用；下车时禁用并关闭已打开的合成台面板
            bool onFootNow = mode != null && mode.OnFoot;
            if (craftTabBtn != null) craftTabBtn.interactable = !onFootNow;
            if (onFootNow && craftingPanel != null && craftingPanel.activeSelf) craftingPanel.SetActive(false);

            if (craftBtns.Count > 0)
            {
                var cs = CraftingSystem.Instance;
                for (int i = 0; i < craftBtns.Count; i++)
                    craftBtns[i].interactable = !onFootNow && cs != null && cs.CanCraft(i);
            }
        }

        /// <summary>按当前状态刷新背包/基地库存各消耗品行的「使用/加注」按钮显隐：
        /// 下车步行只能用背包内物品（加注燃料属于基地车操作，禁用）；基地库存物品仅上车状态可用。
        /// 同时刷新行中间的「存入基地 / 存入背包」转移按钮：下车步行时全部禁用（基地不在身边）。</summary>
        void UpdateUseButtons()
        {
            bool onFoot = PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot;

            for (int i = 0; i < backpackRows.Count; i++)
            {
                var row = backpackRows[i];
                UpdateTransferButton(row, !onFoot);
                if (row.UseBtn == null) continue;
                bool show = ShouldShowUseButton(row.Key) && (!onFoot || row.Key != "fuel");
                if (row.UseBtn.gameObject.activeSelf != show) row.UseBtn.gameObject.SetActive(show);
            }

            for (int i = 0; i < inventoryRows.Count; i++)
            {
                var row = inventoryRows[i];
                UpdateTransferButton(row, !onFoot);
                if (row.UseBtn == null) continue;
                bool show = !onFoot && ShouldShowUseButton(row.Key);
                if (row.UseBtn.gameObject.activeSelf != show) row.UseBtn.gameObject.SetActive(show);
            }
        }

        /// <summary>转移按钮可用性：仅上车状态可点（禁用时同时停掉长按连发组件）。</summary>
        static void UpdateTransferButton(ResourceRow row, bool interactable)
        {
            if (row == null) return;
            if (row.TransferBtn != null && row.TransferBtn.interactable != interactable)
                row.TransferBtn.interactable = interactable;
            if (row.TransferHold != null && row.TransferHold.enabled != interactable)
                row.TransferHold.enabled = interactable;   // 禁用后不再响应按下/长按（并自动停止当前连发）
        }

        void UpdatePartRows()
        {
            if (vehicleStats == null) return;
            var up = VehicleUpgradeSystem.Instance;
            bool onFoot = PlayerModeController.Instance != null && PlayerModeController.Instance.OnFoot;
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
                    row.UpgradeBtn.interactable = !onFoot && up.CanUpgrade(i);
                }
            }

            var veh = GameManager.Instance != null ? GameManager.Instance.Vehicle : null;
            if (headlightStateText != null)
            {
                bool on = veh != null && veh.HeadlightsOn;
                headlightStateText.text = on ? "已开启" : "已关闭";
                headlightStateText.color = on ? GameConfig.UI.statusTextColor : UIBuilder.TextDimColor;
            }
            // 下车步行时不能执行基地车操作（开关灯）
            if (headlightBtn != null) headlightBtn.interactable = !onFoot;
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
