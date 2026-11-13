using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// UI皮肤：持有末日废土风格Sprite引用（AI生成图层，场景接线分配）。
    /// UIBuilder构建UI时优先使用皮肤Sprite（九宫格拉伸），否则回退灰盒纯色。
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class UISkin : MonoBehaviour
    {
        public static UISkin Instance { get; private set; }

        [Header("面板 / 按钮 / 条框")]
        public Sprite panelSprite;
        public Sprite panelLightSprite;
        public Sprite buttonSprite;
        public Sprite barFrameSprite;

        [Header("专属面板（用户美术）")]
        public Sprite titleBackgroundSprite;     // 标题界面背景（全屏）
        public Sprite topLeftPanelSprite;       // 左上数值面板
        public Sprite topRightPanelSprite;       // 右上时间面板
        public Sprite bottomLeftPanelSprite;    // 左下基地车画面面板
        public Sprite bottomRightPanelSprite;   // 右下选项面板
        public Sprite resourcePanelSprite;      // 滚动列表面板统一底板（背包/基地库存/合成台/车辆详情）

        [Header("滚动列表（物品框/滑轨/滑块）")]
        public Sprite itemSlotSprite;            // 复用物品框（列表每行的底框）
        public Sprite scrollTrackSprite;         // 竖版滑轨（底板右边缘）
        public Sprite scrollThumbSprite;         // 滑块把手

        [Header("右下功能按钮专属贴图（含图标）")]
        public Sprite btnBackpackSprite;         // 背包
        public Sprite btnInventorySprite;        // 基地库存
        public Sprite btnCraftSprite;            // 合成台
        public Sprite btnDeploySprite;           // 部署基地
        public Sprite btnFootSprite;             // 下车行动

        [Header("专用图标")]
        public Sprite coinSprite;                // 左上货币图标

        [Header("资源图标")]
        public Sprite iconWater;
        public Sprite iconFood;
        public Sprite iconWood;
        public Sprite iconStone;
        public Sprite iconSteel;
        public Sprite iconFuel;
        public Sprite iconMedicine;

        void Awake()
        {
            Instance = this;
        }

        public static Sprite GetIcon(string key)
        {
            var s = Instance;
            if (s == null) return null;
            switch (key)
            {
                case "water": return s.iconWater;
                case "food": return s.iconFood;
                case "wood": return s.iconWood;
                case "stone": return s.iconStone;
                case "steel": return s.iconSteel;
                case "fuel": return s.iconFuel;
                case "medicine": return s.iconMedicine;
                default: return null;
            }
        }
    }
}
