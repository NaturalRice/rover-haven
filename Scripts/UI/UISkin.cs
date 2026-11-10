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
        public Sprite resourcePanelSprite;      // 背包 / 基地库存面板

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
