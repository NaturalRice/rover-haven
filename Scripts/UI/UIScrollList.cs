using UnityEngine;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// 可复用滚动列表：由 UIBuilder 动态生成的「Viewport + 竖版 Scrollbar + 垂直布局内容」组合。
    /// 供 背包 / 基地库存 / 合成台 / 车辆详情 等面板复用：
    /// - 内容行用 ItemSlot（物品框九宫格底框）逐条排布，行数随配置增长自动滚动
    /// - 滑轨贴底板右边缘、与底板对齐高度；滑块用滑轨同风格精灵
    /// - Scrollbar 设为 AutoHide：内容不足一屏时自动隐藏
    /// 数据来源由调用方决定（资源=EconomyConfig/PlayerStats、配方=EconomyConfig.recipes、部件=VehicleConfig.parts）。
    /// </summary>
    public class UIScrollList
    {
        public RectTransform Viewport;
        public RectTransform Content;
        public ScrollRect Scroll;
        public Scrollbar Bar;

        public bool CanScroll => Content != null && Viewport != null && Content.rect.height > Viewport.rect.height + 0.5f;

        /// <summary>滚动到顶部（打开面板时复位）。</summary>
        public void ResetToTop()
        {
            if (Scroll != null) Scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>滚动到指定归一化位置（0=底部，1=顶部）。</summary>
        public void ScrollTo(float normalized)
        {
            if (Scroll != null) Scroll.verticalNormalizedPosition = Mathf.Clamp01(normalized);
        }

        /// <summary>
        /// 构建滚动列表。
        /// panel：底板（素材用 ui_panel_inventory 统一底板）
        /// viewportRect：内容可视区（面板内坐标，FromTop 语义：x/y=距左/上边，width/height=尺寸）
        /// barRect：滑轨区域（锚点坐标系，通常贴底板右边缘、上下对齐底板）
        /// </summary>
        public static UIScrollList Create(RectTransform panel, UIRectDef viewportRect, UIRectDef barRect)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;

            // -- 滚动根（占满内容区，承载 ScrollRect）--
            var root = UIBuilder.NewRect(panel, "ScrollRoot", viewportRect.ToStretch());
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            // -- Viewport（裁剪窗口）--
            var vp = UIBuilder.NewRect(root, "Viewport", new UIBuilder.UIRect
            {
                AnchorMin = Vector2.zero,
                AnchorMax = Vector2.one,
                OffsetMin = Vector2.zero,
                OffsetMax = Vector2.zero,
            });
            vp.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = vp;

            // -- Content（顶部对齐、自动撑高）--
            var content = UIBuilder.NewRect(vp, "Content", new UIBuilder.UIRect
            {
                AnchorMin = new Vector2(0f, 1f),
                AnchorMax = new Vector2(1f, 1f),
                OffsetMin = Vector2.zero,
                OffsetMax = Vector2.zero,
            });
            content.pivot = new Vector2(0.5f, 1f);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = ui.scrollRowSpacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;   // 行高由 LayoutElement.preferredHeight 驱动
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            var list = new UIScrollList
            {
                Scroll = scroll,
                Viewport = vp,
                Content = content,
                Bar = null,
            };

            // -- 竖版滑轨（贴底板右边缘）--
            if (skin != null && skin.scrollTrackSprite != null)
            {
                var barRt = UIBuilder.NewRect(panel, "Scrollbar", barRect.ToStretch());
                var track = barRt.gameObject.AddComponent<Image>();
                UIBuilder.ApplyVerticalBar(track, skin.scrollTrackSprite, ui.scrollBarWidth);
                track.raycastTarget = true;

                var bar = barRt.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.BottomToTop;
                bar.targetGraphic = track;

                var sliding = UIBuilder.NewRect(barRt, "SlidingArea", new UIBuilder.UIRect
                {
                    AnchorMin = Vector2.zero,
                    AnchorMax = Vector2.one,
                    OffsetMin = new Vector2(4f, 6f),
                    OffsetMax = new Vector2(-4f, -6f),
                });

                float thumbH = ui.scrollThumbHeight;
                var handle = UIBuilder.NewRect(sliding, "Handle", new UIBuilder.UIRect
                {
                    AnchorMin = Vector2.zero,
                    AnchorMax = Vector2.one,
                    OffsetMin = new Vector2(3f, 3f),
                    OffsetMax = new Vector2(-3f, 3f - thumbH),
                });
                var handleImg = handle.gameObject.AddComponent<Image>();
                if (skin.scrollThumbSprite != null) UIBuilder.ApplySimple(handleImg, skin.scrollThumbSprite);
                else handleImg.color = new Color(0.75f, 0.72f, 0.62f, 0.95f);
                handleImg.raycastTarget = true;

                bar.handleRect = handle;
                list.Bar = bar;
            }

            scroll.verticalScrollbar = list.Bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            // 初次构建后定位到顶部：否则 ScrollRect 首次布局会停在底部，第一行被隐藏
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
            return list;
        }

        /// <summary>
        /// 在内容区追加一个「物品框」行：固定高度、宽度撑满、九宫格底框（UISkin.itemSlotSprite）。
        /// 返回行根节点，调用方在其上布置 图标/名称/数量/按钮 等子元素。
        /// </summary>
        public static RectTransform CreateSlot(Transform content, string name, float height)
        {
            var ui = GameConfig.UI;
            var skin = UISkin.Instance;

            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(content, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var img = go.AddComponent<Image>();
            if (skin != null && skin.itemSlotSprite != null)
            {
                UIBuilder.ApplySliced(img, skin.itemSlotSprite, ui.slotCornerRadius);
                img.raycastTarget = true;   // 让拖动事件冒泡到 ScrollRect，空白处也能拖动滚动
            }
            else
            {
                img.color = UIBuilder.PanelLightColor;
                img.raycastTarget = true;
            }
            return rt;
        }
    }
}
