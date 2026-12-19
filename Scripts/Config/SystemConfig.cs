using UnityEngine;

namespace RoverHaven
{
    /// <summary>系统配置：时间流速、夜晚边界、存档间隔、相机、输入与音频音量。资产：Resources/Configs/SystemConfig。</summary>
    [CreateAssetMenu(fileName = "SystemConfig", menuName = "末日基地车/系统配置")]
    public class SystemConfig : ScriptableObject
    {
        [Header("时间")]
        [Tooltip("现实1秒 = 游戏X分钟（1=现实1分钟游戏1小时）")] public float gameMinutesPerRealSecond = 1f;
        [Tooltip("新游戏开始的时刻（0-24）")] public float newGameStartHour = 8f;
        [Tooltip("夜晚结束时刻")] public float nightEndHour = 5.5f;
        [Tooltip("夜晚开始时刻")] public float nightStartHour = 19.5f;

        [Header("昼夜曲线（天空渐变 / 环境光，太阳弧线不变）")]
        [Tooltip("日出环境光提前偏移（小时）：环境光/天空渐变曲线的日出锚点提前量（0=与原太阳弧线 6 点同步）")]
        public float ambientSunriseLead = 2.5f;
        [Tooltip("日落衰减延迟（小时）：环境光/天空渐变曲线的日落锚点延后量（0=与原太阳弧线 18 点同步）")]
        public float ambientSunsetDelay = 3f;

        [Header("存档")]
        [Tooltip("自动存档间隔（秒），同时用于时间 PlayerPrefs 持久化")] public float autoSaveIntervalSeconds = 30f;

        [Header("相机")]
        public float cameraDefaultDistance = 26f;
        public float cameraMinDistance = 11f;
        public float cameraMaxDistance = 52f;
        [Tooltip("默认仰角：相机相对目标的抬升角度，越大越俯视")]
        public float cameraDefaultPitch = 56f;
        [Tooltip("最低仰角（负值=相机降到目标以下、抬头看天）")]
        public float cameraPitchMin = -25f;
        [Tooltip("最高仰角（越大越俯视）")]
        public float cameraPitchMax = 72f;
        public float cameraFollowSpeed = 9f;
        [Tooltip("每像素拖动对应的环绕角度")] public float orbitDegreesPerPixel = 0.22f;
        [Tooltip("每像素拖动对应的俯仰角度")] public float pitchPerPixel = 0.12f;
        [Tooltip("缩放灵敏度")] public float zoomFactorPerPixel = 0.0011f;
        [Tooltip("相机最低离地高度")] public float cameraGroundClearance = 2.4f;
        [Tooltip("视线焦点高于目标的高度")] public float cameraLookHeight = 1.6f;

        [Header("输入")]
        [Tooltip("Q/E 键盘环绕速度（度/秒）")] public float keyboardOrbitDegPerSec = 45f;
        [Tooltip("虚拟摇杆可拖出半径（像素）")] public float joystickRadius = 110f;
        [Tooltip("虚拟摇杆死区")] public float joystickDeadZone = 0.14f;

        [Header("性能")]
        [Tooltip("装饰物（树木）距离剔除：超出该距离自动隐藏并关闭碰撞；0=关闭剔除")]
        public float decorCullDistance = 180f;
        [Tooltip("剔除检查间隔（秒）")] public float decorCullInterval = 0.5f;

        [Header("音频")]
        [Tooltip("音效总音量")] [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Tooltip("BGM总音量")] [Range(0f, 1f)] public float bgmVolume = 0.35f;
        [Tooltip("UI点击音效相对音量")] [Range(0f, 1f)] public float uiClickVolumeScale = 0.6f;
        [Tooltip("引擎循环最大音量")] [Range(0f, 1f)] public float engineMaxVolume = 0.6f;
        [Tooltip("引擎音量达到最大的车速")] public float engineFullSpeedAt = 17f;
        public float enginePitchMin = 0.85f;
        [Tooltip("引擎音调随车速的变化量")] public float enginePitchRange = 0.35f;
        [Tooltip("下车/部署时引擎音量衰减比例")] [Range(0f, 1f)] public float engineMuffledFactor = 0.3f;
        [Range(0f, 1f)] public float turretShotVolume = 0.7f;
        [Range(0f, 1f)] public float monsterGrowlVolume = 0.8f;
        [Range(0f, 1f)] public float monsterDeathVolume = 0.95f;
    }
}
