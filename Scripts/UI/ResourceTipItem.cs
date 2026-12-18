using TMPro;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 单条资源飘字：挂在 Resources/UI/ResourceTipItem 预制体上。
    /// 淡入 → 停留 → 淡出并上飘，结束后回调通知管理器回收；计时不受 timeScale 影响。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ResourceTipItem : MonoBehaviour
    {
        public TMP_Text label;
        public CanvasGroup group;

        RectTransform rect;
        Vector2 startPos;
        float age, lifetime, fadeIn, fadeOut, rise;
        System.Action<ResourceTipItem> onFinished;

        public RectTransform Rect => rect != null ? rect : (rect = (RectTransform)transform);

        void Awake()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        }

        public void Play(string text, Color color, Vector2 anchoredPos, float lifetime, float fadeIn, float fadeOut, float rise, System.Action<ResourceTipItem> onFinished)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);

            this.lifetime = Mathf.Max(0.1f, lifetime);
            this.fadeIn = Mathf.Clamp(fadeIn, 0.001f, this.lifetime);
            this.fadeOut = Mathf.Clamp(fadeOut, 0.001f, this.lifetime);
            this.rise = rise;
            this.onFinished = onFinished;
            age = 0f;
            startPos = anchoredPos;

            if (label != null)
            {
                label.text = text;
                label.color = color;
                label.fontSize = GameConfig.UI.resourceTipFontSize;
            }
            if (group != null) group.alpha = 0f;
            Rect.anchoredPosition = anchoredPos;
            gameObject.SetActive(true);
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;

            float alpha;
            if (age < fadeIn) alpha = age / fadeIn;
            else if (age > lifetime - fadeOut) alpha = Mathf.Clamp01((lifetime - age) / fadeOut);
            else alpha = 1f;
            if (group != null) group.alpha = alpha;

            float t = Mathf.Clamp01(age / lifetime);
            Rect.anchoredPosition = startPos + new Vector2(0f, rise * Mathf.SmoothStep(0f, 1f, t));

            if (age >= lifetime)
            {
                var cb = onFinished;
                onFinished = null;
                gameObject.SetActive(false);
                if (cb != null) cb(this);
            }
        }
    }
}
