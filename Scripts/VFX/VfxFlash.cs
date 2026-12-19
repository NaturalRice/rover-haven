using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 短时闪光（枪口闪光 / 命中闪光）：播放时启用点光源并把面片从起始缩放淡出到结束缩放，
    /// 到时自动关闭并回收到对象池（点光源只存活很短时间，不常驻）。
    /// 挂在 Resources/VFX/MuzzleFlash.prefab 与 HitFlash.prefab 的根节点上。
    /// </summary>
    public class VfxFlash : MonoBehaviour
    {
        public enum Kind { Muzzle, Hit }

        public Kind kind = Kind.Muzzle;
        public Light flashLight;
        public Transform visualRoot;
        [Tooltip("结束时的缩放（相对起始缩放的比例）")] public float endScale = 0.25f;

        float age, duration, startScale, startIntensity;
        bool playing;

        public bool IsPlaying => playing;

        public void Play(float duration, float startScale, float lightIntensity, float lightRange)
        {
            this.duration = Mathf.Max(0.02f, duration);
            this.startScale = Mathf.Max(0.01f, startScale);
            age = 0f;
            playing = true;

            if (visualRoot != null) visualRoot.localScale = Vector3.one * this.startScale;
            if (flashLight != null)
            {
                flashLight.enabled = true;
                flashLight.intensity = lightIntensity;
                flashLight.range = lightRange;
                startIntensity = lightIntensity;
            }
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (!playing) return;

            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            if (flashLight != null) flashLight.intensity = startIntensity * (1f - t);
            if (visualRoot != null) visualRoot.localScale = Vector3.one * Mathf.Lerp(startScale, startScale * endScale, t);

            if (age >= duration)
            {
                playing = false;
                if (flashLight != null) flashLight.enabled = false;
                CombatVfx.ReleaseFlash(this);
            }
        }
    }
}
