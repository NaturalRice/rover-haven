using UnityEngine;
using UnityEngine.Rendering;

namespace RoverHaven
{
    /// <summary>
    /// 游戏时间系统：时间流速/夜晚边界/新游戏开始时刻见 Resources/Configs/SystemConfig（GameConfig.Settings）。
    /// 累计游戏小时跨会话持久化；生存天数 = 累计游戏小时 / 24。同时驱动昼夜光照。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class TimeSystem : MonoBehaviour
    {
        /// <summary>现实1秒 = 游戏X分钟（默认1=现实1分钟游戏1小时），由系统配置提供。</summary>
        public static float GameMinutesPerRealSecond => GameConfig.Settings.gameMinutesPerRealSecond;

        const string KeyFirstLaunch = "RoverHaven.FirstLaunchUnix";
        const string KeyTotalHours = "RoverHaven.TotalGameHours";

        public static TimeSystem Instance { get; private set; }

        public float TotalGameHours { get; private set; }
        public float DebugTimeScale { get; set; } = 1f;   // 演示/测试用：加速时间流逝

        public int SurvivalDay => Mathf.FloorToInt(TotalGameHours / 24f) + 1;
        public int CurrentDay => Mathf.FloorToInt(TotalGameHours / 24f) + 1;
        public float HourOfDay => Mathf.Repeat(TotalGameHours, 24f);
        public bool IsNight
        {
            get
            {
                var cfg = GameConfig.Settings;
                return HourOfDay < cfg.nightEndHour || HourOfDay > cfg.nightStartHour;
            }
        }

        Light sun;
        float saveTimer;

        static readonly Color DayAmbient = new Color(0.52f, 0.55f, 0.60f);
        static readonly Color NightAmbient = new Color(0.045f, 0.055f, 0.095f);
        static readonly Color DayFog = new Color(0.62f, 0.66f, 0.72f);
        static readonly Color NightFog = new Color(0.05f, 0.06f, 0.09f);
        static readonly Color SunNoonColor = new Color(1f, 0.97f, 0.92f);
        static readonly Color SunDawnColor = new Color(1f, 0.72f, 0.5f);
        const float NightReflectionIntensity = 0.05f;   // 夜间环境反射强度（白天为 1）

        void Awake()
        {
            Instance = this;

            if (!PlayerPrefs.HasKey(KeyFirstLaunch))
                PlayerPrefs.SetString(KeyFirstLaunch, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());

            TotalGameHours = PlayerPrefs.GetFloat(KeyTotalHours, GameConfig.Settings.newGameStartHour);

            var sunGo = GameObject.Find("Directional Light");
            if (sunGo != null) sun = sunGo.GetComponent<Light>();
            if (sun == null)
            {
                var lights = FindObjectsOfType<Light>();
                foreach (var l in lights)
                    if (l.type == LightType.Directional) { sun = l; break; }
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        void Update()
        {
            TotalGameHours += Time.deltaTime * (GameMinutesPerRealSecond / 60f) * DebugTimeScale;

            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer >= GameConfig.Settings.autoSaveIntervalSeconds)
            {
                saveTimer = 0f;
                Save();
            }

            ApplyDayNight();
        }

        // 原太阳弧线锚点：6 点日出、12 点正午、18 点日落（太阳方向/强度/颜色继续使用这条曲线，不变）
        const float SunSunrise = 6f;
        const float SunSunset = 18f;

        /// <summary>环境光/天空渐变曲线的日出锚点：提前 ambientSunriseLead 小时（日出前就柔和抬升）。</summary>
        float CurveSunrise => SunSunrise - Mathf.Max(0f, GameConfig.Settings.ambientSunriseLead);
        /// <summary>环境光/天空渐变曲线的日落锚点：延后 ambientSunsetDelay 小时（下午保持明亮、黄昏再逐步变暗）。</summary>
        float CurveSunset => SunSunset + Mathf.Max(0f, GameConfig.Settings.ambientSunsetDelay);

        /// <summary>正弦昼夜波：日出锚点=0、锚点中点=1、日落锚点=0；窗口外恒为 0（夜晚保持原夜色值）。</summary>
        static float DayWave(float h, float sunrise, float sunset)
        {
            float span = Mathf.Max(0.01f, sunset - sunrise);
            return Mathf.Sin(Mathf.Clamp01((h - sunrise) / span) * Mathf.PI);
        }

        /// <summary>天空渐变颜色曲线（0=夜雾、1=日雾）：雾色/雾密度按此曲线过渡，时序与环境光曲线一致。</summary>
        float SkyGradientCurve(float h) => DayWave(h, CurveSunrise, CurveSunset);

        /// <summary>环境光强度曲线（0=夜环境光、1=日环境光）：日出阶段提前抬升、日落阶段延后衰减。</summary>
        float AmbientIntensityCurve(float h) => DayWave(h, CurveSunrise, CurveSunset);

        void ApplyDayNight()
        {
            float h = HourOfDay;
            // 太阳弧线（保持原样）：6点日出、12点正午、18点日落
            float daylight = Mathf.Clamp01(Mathf.Sin((h - SunSunrise) / 12f * Mathf.PI));

            if (sun != null)
            {
                float sunAngle = h / 24f * 360f - 90f;   // 6点时位于地平线、12点时正上方
                sun.transform.rotation = Quaternion.Euler(sunAngle, 170f, 0f);
                sun.intensity = Mathf.Lerp(0.02f, 1.15f, daylight);
                sun.color = Color.Lerp(SunDawnColor, SunNoonColor, daylight);
            }

            // 曲线 1：天空渐变颜色（雾色/雾密度）——与环境光时序对齐，清晨提前给天色、日落延后收暗
            float skyCurve = SkyGradientCurve(h);
            RenderSettings.fogColor = Color.Lerp(NightFog, DayFog, skyCurve);
            RenderSettings.fogDensity = Mathf.Lerp(0.0036f, 0.0012f, skyCurve);

            // 曲线 2：环境光强度——日出阶段提前抬升、日落阶段延后衰减（夜晚为 0 → 保持原 NightAmbient 不变）
            float ambientCurve = AmbientIntensityCurve(h);
            RenderSettings.ambientLight = Color.Lerp(NightAmbient, DayAmbient, ambientCurve);
            // 环境反射强度跟随环境光曲线收放：程序化天空盒的地面半球颜色恒定偏亮，其生成的默认反射探针
            // 夜里依然明亮，会让地形等较光滑的表面在夜晚出现"反光发亮"。夜间压到 0.05，白天保持 1。
            RenderSettings.reflectionIntensity = Mathf.Lerp(NightReflectionIntensity, 1f, ambientCurve);
        }

        void Save()
        {
            PlayerPrefs.SetFloat(KeyTotalHours, TotalGameHours);
        }

        void OnApplicationQuit() => Save();

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        // ---- 调试/测试辅助 ----

        /// <summary>直接跳到当前天的指定小时（0-24）。</summary>
        public void DebugSetHourOfDay(float hour)
        {
            TotalGameHours = (SurvivalDay - 1) * 24f + Mathf.Clamp(hour, 0f, 23.999f);
        }

        /// <summary>清空时间存档（重置生存天数）。</summary>
        public void ResetSave()
        {
            PlayerPrefs.DeleteKey(KeyTotalHours);
            TotalGameHours = GameConfig.Settings.newGameStartHour;
        }
    }
}
