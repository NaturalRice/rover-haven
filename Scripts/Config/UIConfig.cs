using System;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>UI 排版矩形：x/y 为相对锚点偏移（与 UIBuilder.Anchored/FromTop 一致），w/h 为尺寸。
    /// 行内元素中 y 表示相对行顶部的偏移。</summary>
    [Serializable]
    public class UIRectDef
    {
        public float x;
        public float y;
        public float width = 100f;
        public float height = 30f;

        public UIBuilder.UIRect ToTopLeft() { return UIBuilder.Anchored(new Vector2(0f, 1f), x, y, width, height); }
        public UIBuilder.UIRect ToTopRight() { return UIBuilder.Anchored(new Vector2(1f, 1f), x, y, width, height); }
        public UIBuilder.UIRect ToBottomLeft() { return UIBuilder.Anchored(new Vector2(0f, 0f), x, y, width, height); }
        public UIBuilder.UIRect ToBottomRight() { return UIBuilder.Anchored(new Vector2(1f, 0f), x, y, width, height); }
        public UIBuilder.UIRect ToCenter() { return UIBuilder.Anchored(new Vector2(0.5f, 0.5f), x, y, width, height); }
        public UIBuilder.UIRect ToBottomCenter() { return UIBuilder.Anchored(new Vector2(0.5f, 0f), x, y, width, height); }

        /// <summary>以父容器左上角为原点的矩形（用于面板内部元素，yTop 由调用方传入）。</summary>
        public UIBuilder.UIRect FromTopAt(float yTop) { return UIBuilder.FromTop(x, yTop, width, height); }

        /// <summary>父容器左上角为原点、从顶部起 y+height 高的矩形（面板内部滚动区域用）。</summary>
        public UIBuilder.UIRect ToStretch() { return UIBuilder.FromTop(x, y, width, height); }
    }

    /// <summary>UI 配置：画布、颜色、字号与全部 HUD 排版参数。资产：Resources/Configs/UIConfig。
    /// 排版在 HUD 构建（Awake）时读取，改排版后需重新进入 Play 模式生效。</summary>
    [CreateAssetMenu(fileName = "UIConfig", menuName = "末日基地车/UI配置")]
    public class UIConfig : ScriptableObject
    {
        [Header("画布")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;

        [Header("通用颜色")]
        public Color panelColor = new Color(0.05f, 0.06f, 0.08f, 0.85f);
        public Color panelLightColor = new Color(0.10f, 0.11f, 0.14f, 0.96f);
        public Color textColor = new Color(0.92f, 0.93f, 0.95f);
        public Color textDimColor = new Color(0.62f, 0.64f, 0.68f);
        public Color buttonColor = new Color(0.20f, 0.22f, 0.26f, 0.95f);
        public Color barBgColor = new Color(0.10f, 0.10f, 0.12f, 0.9f);
        public Color titleOverlayColor = new Color(0.02f, 0.02f, 0.03f, 0.97f);

        [Header("数值条/状态颜色")]
        public Color hpBarColor = new Color(0.93f, 0.30f, 0.32f);
        public Color coinsIconColor = new Color(0.95f, 0.78f, 0.25f);
        public Color vehicleHpBarColor = new Color(0.30f, 0.62f, 0.95f);
        public Color vehicleHpFlashColor = new Color(1f, 0.45f, 0.2f);
        public Color vehicleHpDestroyedColor = new Color(1f, 0.1f, 0.1f);
        public Color fuelBarColor = new Color(0.95f, 0.60f, 0.15f);
        public Color hungerBarColor = new Color(0.90f, 0.55f, 0.20f);
        public Color thirstBarColor = new Color(0.30f, 0.65f, 0.95f);
        [Tooltip("低燃料/饥渴告警通用红色")] public Color dangerColor = new Color(1f, 0.28f, 0.22f);
        public Color partDurBarColor = new Color(0.30f, 0.75f, 0.45f);
        public Color gatherBarColor = new Color(0.35f, 0.85f, 0.45f);
        public Color warningTextColor = new Color(1f, 0.35f, 0.3f);
        public Color statusTextColor = new Color(0.55f, 0.85f, 0.60f);
        public Color craftIconFallbackColor = new Color(0.7f, 0.7f, 0.7f);
        [Tooltip("左下基地车小画面的透明点击热区")] public Color miniViewHitColor = new Color(1f, 1f, 1f, 0.06f);

        [Header("按钮颜色")]
        public Color btnContinueColor = new Color(0.24f, 0.38f, 0.28f, 1f);
        public Color btnRestartColor = new Color(0.42f, 0.24f, 0.22f, 1f);
        public Color btnFootColor = new Color(0.22f, 0.30f, 0.38f, 1f);
        public Color btnDeployColor = new Color(0.28f, 0.34f, 0.24f, 1f);
        public Color btnUpgradeColor = new Color(0.24f, 0.30f, 0.42f, 1f);
        public Color btnUseColor = new Color(0.26f, 0.36f, 0.26f, 1f);
        public Color btnRepairColor = new Color(0.22f, 0.36f, 0.24f, 1f);
        public Color btnCloseColor = new Color(0.25f, 0.27f, 0.32f, 1f);

        [Header("字号")]
        public int fontSizeTitle = 68;
        public int fontSizePanelTitle = 32;
        public int fontSizeTitleButton = 28;
        public int fontSizeClose = 28;
        public int fontSizeLarge = 26;
        public int fontSizeNormal = 24;
        public int fontSizeMedium = 22;
        public int fontSizeSmall = 20;
        public int fontSizeTiny = 18;
        public int fontSizeMini = 16;

        [Header("通用布局")]
        [Tooltip("面板内边距")] public float panelPadding = 16f;
        public float closeButtonSize = 42f;
        public float closeButtonRightMargin = 20f;

        [Header("九宫格圆角（参考分辨率的像素半径，全部面板/按钮/条框统一）")]
        [Tooltip("所有面板的圆角半径；代码按该值自动归一化各精灵的九宫格边框，保证四角不被拉伸、半径一致")]
        public float panelCornerRadius = 15.36f;
        [Tooltip("所有按钮的圆角半径（与面板同一套绘制逻辑）")]
        public float buttonCornerRadius = 15.36f;
        [Tooltip("进度条/条框的圆角半径（条很薄，取更小的值避免边框挤压变形）")]
        public float barCornerRadius = 6f;
        [Tooltip("按钮统一色调：配置了按钮精灵时所有按钮使用同一色调，保证样式一致")]
        public Color buttonTint = Color.white;

        [Header("滚动列表（背包/基地库存/合成台/车辆详情共用）")]
        [Tooltip("物品框行与行之间的间距")] public float scrollRowSpacing = 8f;
        [Tooltip("竖版滑轨宽度")] public float scrollBarWidth = 26f;
        [Tooltip("滑轨距底板上下边缘的内缩")] public float scrollBarInset = 12f;
        [Tooltip("滑轨与内容区之间的水平间距")] public float scrollBarGap = 10f;
        [Tooltip("滑块把手高度")] public float scrollThumbHeight = 56f;
        [Tooltip("物品框的圆角半径")] public float slotCornerRadius = 12f;
        [Tooltip("滚动内容区距底板左右的内边距（左）")] public float scrollLeftPad = 16f;
        [Tooltip("滚动内容区距底板底边的内边距")] public float scrollBottomPad = 12f;

        [Header("面板位置（锚点：四角/居中）")]
        public UIRectDef topLeftPanel = new UIRectDef { x = 16f, y = -410f, width = 388f, height = 394f };
        public UIRectDef topRightPanel = new UIRectDef { x = -372f, y = -184f, width = 356f, height = 168f };
        public UIRectDef bottomLeftPanel = new UIRectDef { x = 16f, y = 16f, width = 244f, height = 216f };
        public UIRectDef bottomRightPanel = new UIRectDef { x = -496f, y = 16f, width = 480f, height = 172f };
        [Tooltip("车辆详情面板（滚动列表版，加宽以容纳部件行+滑轨）")]
        public UIRectDef vehiclePanel = new UIRectDef { x = 60f, y = -350f, width = 560f, height = 700f };
        public UIRectDef resourcePanel = new UIRectDef { x = -560f, y = -330f, width = 500f, height = 660f };
        public UIRectDef craftingPanel = new UIRectDef { x = -560f, y = -240f, width = 500f, height = 480f };
        public UIRectDef gatherPanel = new UIRectDef { x = -120f, y = 26f, width = 240f, height = 100f };

        [Header("左上数值行")]
        public float statFirstY = 14f;
        public float statRowHeight = 64f;
        [Tooltip("进度条相对行顶部的偏移")] public float statBarYOffset = 32f;
        public float statLabelX = 16f;
        public float statLabelWidth = 150f;
        public float statLabelHeight = 28f;
        public float statValueX = 190f;
        public float statValueWidth = 182f;
        public float statValueHeight = 28f;
        public float statBarWidth = 356f;
        public float statBarHeight = 20f;
        public float coinsIconX = 16f;
        [Tooltip("货币图标距面板顶边的绝对偏移（独立于其它数值行，可自由摆放）")] public float coinsIconY = 82f;
        public float coinsIconSize = 30f;
        public float coinsValueX = 58f;
        [Tooltip("货币数字距面板顶边的绝对偏移（独立于其它数值行）")] public float coinsValueY = 80f;
        public float coinsValueWidth = 200f;
        public float coinsValueHeight = 34f;
        [Tooltip("货币行在数值流中占位高度（0=不占位，其余数值行紧接上一行）")] public float coinsRowHeight = 46f;

        [Header("右上时间行")]
        public UIRectDef topRightDay = new UIRectDef { x = 16f, y = 12f, width = 308f, height = 34f };
        public UIRectDef topRightClock = new UIRectDef { x = 16f, y = 54f, width = 308f, height = 34f };
        public UIRectDef topRightPhase = new UIRectDef { x = 248f, y = 54f, width = 100f, height = 30f };
        public UIRectDef topRightStatus = new UIRectDef { x = 16f, y = 96f, width = 308f, height = 32f };

        [Header("左下基地车小画面")]
        public UIRectDef miniView = new UIRectDef { x = 12f, y = 12f, width = 160f, height = 160f };
        public UIRectDef miniLabel = new UIRectDef { x = 14f, y = 180f, width = 220f, height = 26f };
        [Tooltip("小画面渲染分辨率倍率：渲染纹理尺寸 = 画面尺寸 × 该值，保证画面比例与显示一致不变形")]
        public float miniViewSuperSample = 2f;

        [Header("右下按钮（图标按钮：贴图自带图标，文字在底部文字区）")]
        [Tooltip("按钮贴图宽高比≈0.92（200:217），按此比例排版可保证图标不被压扁")]
        public UIRectDef btnBackpack = new UIRectDef { x = 13f, y = 13f, width = 106f, height = 115f };
        public UIRectDef btnInventory = new UIRectDef { x = 132f, y = 13f, width = 106f, height = 115f };
        public UIRectDef btnCraft = new UIRectDef { x = 251f, y = 13f, width = 106f, height = 115f };
        public UIRectDef btnFoot = new UIRectDef { x = 370f, y = 13f, width = 106f, height = 115f };
        public UIRectDef btnDeploy = new UIRectDef { x = 489f, y = 13f, width = 106f, height = 115f };
        [Tooltip("图标按钮底部文字区高度")] public float btnIconLabelHeight = 22f;
        [Tooltip("图标按钮文字区距按钮底边的内缩")] public float btnIconLabelBottomInset = 8f;

        [Header("车辆详情面板")]
        public UIRectDef vehicleTitle = new UIRectDef { x = 20f, y = 16f, width = 300f, height = 42f };
        public UIRectDef vehicleHeader = new UIRectDef { x = 20f, y = 70f, width = 440f, height = 26f };
        public float partRowFirstY = 108f;
        public float partRowHeight = 96f;
        public UIRectDef partName = new UIRectDef { x = 20f, y = 0f, width = 120f, height = 30f };
        public UIRectDef partLevel = new UIRectDef { x = 142f, y = 0f, width = 50f, height = 30f };
        public UIRectDef partDurBar = new UIRectDef { x = 192f, y = 5f, width = 96f, height = 20f };
        public UIRectDef partDurVal = new UIRectDef { x = 292f, y = 3f, width = 46f, height = 26f };
        public UIRectDef partUpgradeBtn = new UIRectDef { x = 344f, y = 0f, width = 96f, height = 38f };
        public UIRectDef partCost = new UIRectDef { x = 20f, y = 46f, width = 420f, height = 24f };
        public UIRectDef vehicleWarning = new UIRectDef { x = 20f, y = 596f, width = 440f, height = 32f };
        public UIRectDef vehicleRepair = new UIRectDef { x = 90f, y = 636f, width = 300f, height = 52f };

        [Header("资源面板行（背包/基地库存）")]
        public UIRectDef resourceTitle = new UIRectDef { x = 20f, y = 16f, width = 320f, height = 42f };
        public float resourceRowFirstY = 84f;
        public float resourceRowHeight = 80f;
        public UIRectDef resIcon = new UIRectDef { x = 14f, y = 2f, width = 40f, height = 40f };
        public UIRectDef resName = new UIRectDef { x = 56f, y = 8f, width = 92f, height = 34f };
        public UIRectDef resAmountBackpack = new UIRectDef { x = 148f, y = 8f, width = 58f, height = 34f };
        public UIRectDef resAmountBase = new UIRectDef { x = 148f, y = 8f, width = 58f, height = 34f };
        [Tooltip("行中间转移按钮（背包→基地库存 / 基地库存→背包）")]
        public UIRectDef resTransferBtn = new UIRectDef { x = 222f, y = 4f, width = 94f, height = 42f };
        public UIRectDef resUseBtn = new UIRectDef { x = 324f, y = 4f, width = 88f, height = 42f };

        [Header("合成台行")]
        public UIRectDef craftingTitle = new UIRectDef { x = 20f, y = 16f, width = 300f, height = 42f };
        public float craftingRowFirstY = 80f;
        public float craftingRowHeight = 120f;
        public UIRectDef craftIcon = new UIRectDef { x = 22f, y = 8f, width = 44f, height = 44f };
        public UIRectDef craftName = new UIRectDef { x = 80f, y = 4f, width = 214f, height = 32f };
        public UIRectDef craftCost = new UIRectDef { x = 80f, y = 40f, width = 250f, height = 28f };
        public UIRectDef craftBtn = new UIRectDef { x = 318f, y = 18f, width = 130f, height = 50f };

        [Header("采集提示")]
        public UIRectDef gatherButton = new UIRectDef { x = 14f, y = 12f, width = 212f, height = 52f };
        public UIRectDef gatherProgressBar = new UIRectDef { x = 14f, y = 72f, width = 212f, height = 12f };

        [Header("标题界面")]
        public UIRectDef titleText = new UIRectDef { x = -300f, y = 40f, width = 600f, height = 90f };
        public UIRectDef titleSub = new UIRectDef { x = -300f, y = 10f, width = 600f, height = 30f };
        public UIRectDef titleContinue = new UIRectDef { x = -170f, y = -90f, width = 340f, height = 66f };
        public UIRectDef titleStart = new UIRectDef { x = -170f, y = -110f, width = 340f, height = 66f };
        public UIRectDef titleRestart = new UIRectDef { x = -170f, y = -170f, width = 340f, height = 66f };
        [Tooltip("退出游戏按钮（有存档时用该 Y；无存档时自动上移一格，与上方按钮保持等距）")]
        public UIRectDef titleQuit = new UIRectDef { x = -170f, y = -250f, width = 340f, height = 66f };
        public UIRectDef titleHint = new UIRectDef { x = -400f, y = -340f, width = 800f, height = 60f };

        [Header("虚拟摇杆")]
        public float joystickBaseSize = 240f;
        public float joystickKnobSize = 96f;
        [Range(0f, 1f)] public float joystickBaseAlpha = 0.13f;
        [Range(0f, 1f)] public float joystickKnobAlpha = 0.30f;

        [Header("资源增减飘字（ShowResourceTip）")]
        [Tooltip("获得资源文字颜色（delta > 0）")] public Color resourceTipGainColor = new Color(0.45f, 0.92f, 0.45f);
        [Tooltip("消耗资源文字颜色（delta < 0）")] public Color resourceTipLoseColor = new Color(1f, 0.40f, 0.34f);
        [Tooltip("飘字字号（TextMeshPro 字号）")] public float resourceTipFontSize = 34f;
        [Tooltip("飘字总存活时长（秒，不受 timeScale 影响）")] public float resourceTipLifetime = 2f;
        [Tooltip("淡入时长（秒）")] public float resourceTipFadeIn = 0.15f;
        [Tooltip("淡出时长（秒）")] public float resourceTipFadeOut = 0.45f;
        [Tooltip("存活期间向上飘动的距离（画布像素）")] public float resourceTipRise = 20f;
        [Tooltip("出现位置相对指针位置向上的偏移（画布像素）")] public float resourceTipOffsetY = 46f;
        [Tooltip("多条飘字竖向错开的行距（画布像素）")] public float resourceTipLineHeight = 56f;
        [Tooltip("同一竖列的判定宽度（画布像素）：水平距离小于该值才上下错开")] public float resourceTipStackWidth = 260f;
        [Tooltip("飘字画布排序值（HUDCanvas=100，飘字在其上）")] public int resourceTipSortingOrder = 200;
    }
}
