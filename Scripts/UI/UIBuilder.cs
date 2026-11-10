using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoverHaven
{
    /// <summary>
    /// 灰盒UI构建工具：运行时代码构建UGUI层级（美术化阶段可替换为场景内置UI资产）。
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

        public static readonly Color PanelColor = new Color(0.05f, 0.06f, 0.08f, 0.85f);
        public static readonly Color PanelLightColor = new Color(0.10f, 0.11f, 0.14f, 0.96f);
        public static readonly Color TextColor = new Color(0.92f, 0.93f, 0.95f);
        public static readonly Color TextDimColor = new Color(0.62f, 0.64f, 0.68f);
        public static readonly Color ButtonColor = new Color(0.20f, 0.22f, 0.26f, 0.95f);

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
            var go = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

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
                    img.sprite = sprite;
                    img.type = Image.Type.Sliced;
                    img.color = (color ?? Color.white);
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
            background = ImageRect(parent, name + "BG", new Color(0.10f, 0.10f, 0.12f, 0.9f), rect);

            // 条框皮肤Sprite（九宫格）
            var skin = UISkin.Instance;
            if (skin != null && skin.barFrameSprite != null)
            {
                background.sprite = skin.barFrameSprite;
                background.type = Image.Type.Sliced;
                background.color = Color.white;
            }

            Image fill = ImageRect(background.transform, name, fillColor, new UIRect
            {
                AnchorMin = Vector2.zero,
                AnchorMax = Vector2.one,
                OffsetMin = new Vector2(3f, 3f),
                OffsetMax = new Vector2(-3f, -3f),
            });
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            return fill;
        }

        public static Button ButtonRect(Transform parent, string name, string label, int fontSize, Color bg, Color labelColor, UIRect rect)
        {
            var rt = NewRect(parent, name, rect);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;

            // 按钮皮肤Sprite（九宫格），原色作为色调提亮使用
            var skin = UISkin.Instance;
            if (skin != null && skin.buttonSprite != null)
            {
                img.sprite = skin.buttonSprite;
                img.type = Image.Type.Sliced;
                img.color = Color.Lerp(bg, Color.white, 0.45f);
            }
            else
            {
                img.color = bg;
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(AudioManager.PlayUiClick);   // 全部按钮统一挂点击音
            var txt = Label(rt, name + "Label", label, fontSize, labelColor, TextAnchor.MiddleCenter,
                new UIRect { AnchorMin = Vector2.zero, AnchorMax = Vector2.one, OffsetMin = Vector2.zero, OffsetMax = Vector2.zero });
            txt.raycastTarget = false;
            return btn;
        }
    }
}
