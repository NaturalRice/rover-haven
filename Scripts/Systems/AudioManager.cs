using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 音频管理：2D一次性音效（UI/采集）、3D定位音效（炮台/怪物）、
    /// 引擎循环（音量随车速）、昼夜BGM交叉淡化。
    /// AudioClip引用由场景接线分配。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("音效引用（场景接线分配）")]
        public AudioClip turretShot;
        public AudioClip monsterGrowl;
        public AudioClip monsterDeath;
        public AudioClip gatherDone;
        public AudioClip uiClick;
        public AudioClip engineLoop;
        public AudioClip bgmDay;
        public AudioClip bgmNight;

        [Header("音量")]
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Range(0f, 1f)] public float bgmVolume = 0.35f;

        AudioSource sfx2D;
        AudioSource engineSrc;
        AudioSource daySrc;
        AudioSource nightSrc;

        void Awake()
        {
            Instance = this;

            sfx2D = gameObject.AddComponent<AudioSource>();
            sfx2D.playOnAwake = false;
            sfx2D.spatialBlend = 0f;

            engineSrc = gameObject.AddComponent<AudioSource>();
            engineSrc.playOnAwake = false;
            engineSrc.loop = true;
            engineSrc.spatialBlend = 0f;

            daySrc = gameObject.AddComponent<AudioSource>();
            daySrc.playOnAwake = false;
            daySrc.loop = true;
            daySrc.spatialBlend = 0f;

            nightSrc = gameObject.AddComponent<AudioSource>();
            nightSrc.playOnAwake = false;
            nightSrc.loop = true;
            nightSrc.spatialBlend = 0f;
        }

        void Start()
        {
            if (engineLoop != null) { engineSrc.clip = engineLoop; engineSrc.Play(); }
            if (bgmDay != null) { daySrc.clip = bgmDay; daySrc.Play(); }
            if (bgmNight != null) { nightSrc.clip = bgmNight; nightSrc.Play(); }
        }

        void Update()
        {
            // 使用 unscaledDeltaTime：标题界面(timeScale=0)时BGM/引擎音量仍能正常渐变
            float dt = Time.unscaledDeltaTime;

            // 引擎循环：音量随车速，音调微变
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : null;
            if (engineSrc != null && engineLoop != null)
            {
                float sp = veh != null ? Mathf.Abs(veh.Speed) : 0f;
                float target = Mathf.Clamp01(sp / 17f) * 0.6f;

                var mode = PlayerModeController.Instance;
                bool muffled = (mode != null && mode.OnFoot) || (veh != null && veh.IsDeployed);
                if (muffled) target *= 0.3f;

                engineSrc.volume = Mathf.Lerp(engineSrc.volume, target, dt * 4f);
                engineSrc.pitch = 0.85f + Mathf.Clamp01(sp / 17f) * 0.35f;
            }

            // BGM 昼夜交叉淡化
            var clock = TimeSystem.Instance;
            if (clock != null && daySrc != null && nightSrc != null)
            {
                float daylight = Mathf.Clamp01(Mathf.Sin((clock.HourOfDay - 6f) / 12f * Mathf.PI));
                daySrc.volume = Mathf.Lerp(daySrc.volume, daylight * bgmVolume, dt * 0.6f);
                nightSrc.volume = Mathf.Lerp(nightSrc.volume, (1f - daylight) * bgmVolume, dt * 0.6f);
            }
        }

        // ---- 2D 一次性音效 ----

        public static void PlayUiClick()
        {
            if (Instance == null || Instance.uiClick == null) return;
            Instance.sfx2D.PlayOneShot(Instance.uiClick, Instance.sfxVolume * 0.6f);
        }

        public static void PlayGatherDone()
        {
            if (Instance == null || Instance.gatherDone == null) return;
            Instance.sfx2D.PlayOneShot(Instance.gatherDone, Instance.sfxVolume);
        }

        // ---- 3D 定位音效 ----

        public static void PlayTurretShot(Vector3 pos)
        {
            PlayAt(pos, Instance != null ? Instance.turretShot : null, 0.7f);
        }

        public static void PlayMonsterGrowl(Vector3 pos)
        {
            PlayAt(pos, Instance != null ? Instance.monsterGrowl : null, 0.8f);
        }

        public static void PlayMonsterDeath(Vector3 pos)
        {
            PlayAt(pos, Instance != null ? Instance.monsterDeath : null, 0.95f);
        }

        static void PlayAt(Vector3 pos, AudioClip clip, float volumeScale)
        {
            if (clip == null) return;
            float vol = volumeScale * (Instance != null ? Instance.sfxVolume : 1f);
            AudioSource.PlayClipAtPoint(clip, pos, vol);
        }
    }
}
