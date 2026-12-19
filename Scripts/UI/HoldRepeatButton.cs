using UnityEngine;
using UnityEngine.EventSystems;

namespace RoverHaven
{
    /// <summary>
    /// 按住连发按钮：按下即触发一次（点击=单次）；按住超过 initialDelay 后开始按加速间隔持续触发
    /// （长按连续转移，间隔逐渐缩短直到 minInterval），松开/移出/禁用即停止。
    /// 与 UGUI Button 并存时不要给 Button 挂 onClick 监听，避免松开时再触发一次。
    /// </summary>
    public class HoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action onTrigger;
        [Tooltip("按下后到开始连续触发前的延迟（秒）")] public float initialDelay = 0.35f;
        [Tooltip("连续触发的初始间隔（秒）")] public float initialInterval = 0.22f;
        [Tooltip("最快间隔（秒）")] public float minInterval = 0.04f;
        [Tooltip("每次触发后间隔乘以该系数（越小加速越快）")] public float accel = 0.88f;

        bool held;
        float timer;
        float interval;

        public void OnPointerDown(PointerEventData eventData)
        {
            held = true;
            timer = initialDelay;
            interval = initialInterval;
            Trigger();
        }

        public void OnPointerUp(PointerEventData eventData) => held = false;

        public void OnPointerExit(PointerEventData eventData) => held = false;

        void OnDisable()
        {
            held = false;
        }

        void Update()
        {
            if (!held) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            Trigger();
            interval = Mathf.Max(minInterval, interval * accel);
            timer = interval;
        }

        void Trigger()
        {
            if (onTrigger != null) onTrigger();
        }
    }
}
