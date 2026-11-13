using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// 灰盒UI构建工具：运行时代码构建UGUI层级（美术化阶段可替换为场景内置UI资产）。
    /// 颜色/字号/排版参数由 HUDController 从 Resources/Configs/UIConfig 读取后传入。
    /// </summary>
    public static class UIBuilder
    {
        public struct UIRect
        {
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 OffsetMin;
            public Vector2 OffsetMax;
        }

        // 基础配色改由 UIConfig 提供（原硬编码值见 UIConfig 默认值）
        public static Color PanelColor => GameConfig.UI.panelColor;
        public static Color PanelLightColor => GameConfig.UI.panelLightColor;
        public static Color TextColor => GameConfig.UI.textColor;
        public static Color TextDimColor => GameConfig.UI.textDimColor;
        public static Color ButtonColor => GameConfig.UI.buttonColor;

        static Font font;

        public static Font DefaultFont
        {
            get
            {
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                    catch { font = null; }
                    if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return font;
            }
        }

        static Sprite circle;

        public static Sprite CircleSprite
        {
            get
            {
                if (circle != null) return circle;
                const int r = 62;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f, size / 2f));
                        float a = Mathf.Clamp01((r + 1f - d) / 2f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return circle;
            }
        }

        static Sprite white;

        /// <summary>纯白方形Sprite：供数值条填充使用（Image 无 sprite 时 fillAmount 会被忽略）。</summary>
        public static Sprite WhiteSprite
        {
            get
            {
                if (white != null) return white;
                const int size = 8;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var px = new Color32[size * size];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.Apply();
                white = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return white;
            }
        }

        // ---- 布局辅助 ----

        /// <summary>以指定锚点为原点的矩形（x/y 相对锚点，可为负）。</summary>
        public static UIRect Anchored(Vector2 anchor, float x, float y, float width, float height)
        {
            return new UIRect
            {
                AnchorMin = anchor,
                AnchorMax = anchor,
                OffsetMin = new Vector2(x, y),
                OffsetMax = new Vector2(x + width, y + height),
            };
        }

        /// <summary>父容器左上角为原点、向下排布的矩形。</summary>
        public static UIRect FromTop(float x, float yTop, float width, float height)
        {
            return new UIRect
            {
                AnchorMin = new Vector2(0f, 1f),
                AnchorMax = new Vector2(0f, 1f),
                OffsetMin = new Vector2(x, -(yTop + height)),
                OffsetMax = new Vector2(x + width, -yTop),
            };
        }

        // ---- 元素构建 ----

        public static Canvas CreateRootCanvas()
        {
            var ui = GameConfig.UI;
            var go = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ui.referenceResolution;
            scaler.matchWidthOrHeight = ui.matchWidthOrHeight;

            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(null);
            }
            return canvas;
        }

        public static RectTransform NewRect(Transform parent, string name, UIRect rect)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rect.AnchorMin;
            rt.anchorMax = rect.AnchorMax;
            rt.offsetMin = rect.OffsetMin;
            rt.offsetMax = rect.OffsetMax;
            return rt;
        }

        /// <summary>
        /// 统一的九宫格绘制入口：所有面板 / 按钮 / 条框共用。
        /// 通过 pixelsPerUnitMultiplier 把每个精灵自带的边框归一化到目标圆角半径（画布像素），
        /// 因此不同尺寸、不同九宫格边距的精灵都会得到同一套圆角，四角不会被拉伸、边缘不会被压扁。
        /// </summary>
        public static void ApplySliced(Image img, Sprite sprite, float cornerRadiusPx)
        {
            if (img == null || sprite == null) return;

            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Vector4 border = sprite.border;
            float borderPx = Mathf.Max(Mathf.Max(border.x, border.y), Mathf.Max(border.z, border.w));
            if (borderPx <= 0.01f)
            {
                // 精灵没有九宫格边框：无角部可保护，保持整体拉伸
                img.pixelsPerUnitMultiplier = 1f;
                return;
            }

            // 渲染后的边框像素 = borderPx * (canvasRefPPU / spritePPU) / pixelsPerUnitMultiplier
            // CanvasScaler 的参考 Pixels Per Unit 默认为 100
            const float canvasRefPpu = 100f;
            float spriteScale = canvasRefPpu / Mathf.Max(1f, sprite.pixelsPerUnit);
            img.pixelsPerUnitMultiplier = Mathf.Max(1f, borderPx * spriteScale / Mathf.Max(1f, cornerRadiusPx));
        }

        /// <summary>
        /// 竖长条元素（滑轨等）绘制：按目标显示宽度等比例归一化，
        /// 左右边框/端部装饰与原图比例一致，中段竖向拉伸不变形。
        /// </summary>
        public static void ApplyVerticalBar(Image img, Sprite sprite, float displayWidth)
        {
            if (img == null || sprite == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            const float canvasRefPpu = 100f;
            float spriteScale = canvasRefPpu / Mathf.Max(1f, sprite.pixelsPerUnit);
            img.pixelsPerUnitMultiplier = Mathf.Max(1f, sprite.rect.width * spriteScale / Mathf.Max(1f, displayWidth));
        }

        /// <summary>简单图（图标/滑块把手）：等比显示，不拉伸。</summary>
        public static void ApplySimple(Image img, Sprite sprite)
        {
            if (img == null || sprite == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.pixelsPerUnitMultiplier = 1f;
        }

        public static RectTransform PanelRect(Transform parent, string name, UIRect rect, Color? color = null)
        {
            var rt = NewRect(parent, name, rect);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;   // 面板阻挡游戏输入

            // 皮肤Sprite优先（九宫格）；标题遮罩等近黑色面板保留暗色调
            var skin = UISkin.Instance;
            if (skin != null)
            {
                bool light = color.HasValue && color.Value == PanelLightColor;
                Sprite sprite = light ? skin.panelLightSprite : skin.panelSprite;
                if (sprite != null && (color == null || color.Value.a > 0.5f))
                {
                    ApplySliced(img, sprite, GameConfig.UI.panelCornerRadius);
                    // 近黑色的全屏遮罩保持原色调；普通面板用白底显纹理
                    Color c = color ?? PanelColor;
                    if (c.a > 0.9f && c.r < 0.15f && c.g < 0.15f) img.color = c;
                    else img.color = Color.white;
                    return rt;
                }
            }
            img.color = color ?? PanelColor;
            return rt;
        }

        public static Text Label(Transform parent, string name, string content, int fontSize, Color color, TextAnchor anchor, UIRect rect)
        {
            var rt = NewRect(parent, name, rect);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = DefaultFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = anchor;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        public static Image ImageRect(Transform parent, string name, Color color, UIRect rect)
        {
            var rt = NewRect(parent, name, rect);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>创建进度条：返回填充Image（fillAmount驱动），背景通过 out 返回。</summary>
        public static Image Bar(Transform parent, string name, Color fillColor, UIRect rect, out Image background)
        {
            background = ImageRect(parent, name + "BG", GameConfig.UI.barBgColor, rect);

            // 条框皮肤Sprite（九宫格，统一小圆角，避免薄条被边框挤压变形）
            var skin = UISkin.Instance;
            if (skin != null && skin.barFrameSprite != null)
            {
                ApplySliced(background, skin.barFrameSprite, GameConfig.UI.barCornerRadius);
            }

            Image fill = ImageRect(background.transform, name, fillColor, new UIRect
            {
                AnchorMin = Vector2.zero,
                AnchorMax = Vector2.one,
                OffsetMin = new Vector2(3f, 3f),
                OffsetMax = new Vector2(-3f, -3f),
            });
            // 必须指定 sprite：Image 在 activeSprite 为空时会退回默认四边形并忽略 fillAmount，
            // 导致数值条永远显示满格、不随数值伸缩
            fill.sprite = WhiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            return fill;
        }

        /// <summary>
        /// 通用按钮：与面板共用同一套九宫格绘制入口（统一圆角、四角不拉伸）。
        /// spriteOverride：按钮专属贴图（如右下功能按钮），为空则用全局 buttonSprite。
        /// labelRect：文字区域（专属贴图自带图标时用底部文字区），为空则铺满按钮。
        /// </summary>
        public static Button ButtonRect(Transform parent, string name, string label, int fontSize, Color bg, Color labelColor, UIRect rect,
            Sprite spriteOverride = null, UIRect? labelRect = null)
        {
            var rt = NewRect(parent, name, rect);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;

            // 统一绘制：专属贴图优先，其次全局按钮皮肤；有精灵时统一使用 buttonTint 色调
            var skin = UISkin.Instance;
            Sprite sprite = spriteOverride != null ? spriteOverride : (skin != null ? skin.buttonSprite : null);
            if (sprite != null)
            {
                ApplySliced(img, sprite, GameConfig.UI.buttonCornerRadius);
                img.color = GameConfig.UI.buttonTint;
            }
            else
            {
                img.color = bg;
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(AudioManager.PlayUiClick);   // 全部按钮统一挂点击音
            UIRect textArea = labelRect ?? new UIRect { AnchorMin = Vector2.zero, AnchorMax = Vector2.one, OffsetMin = Vector2.zero, OffsetMax = Vector2.zero };
            var txt = Label(rt, name + "Label", label, fontSize, labelColor, TextAnchor.MiddleCenter, textArea);
            txt.raycastTarget = false;
            return btn;
        }
    }
}
