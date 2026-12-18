using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    [Serializable]
    public class VehiclePartDef
    {
        public string displayName = "部件";
        public float durabilityMax = 100f;
    }

    /// <summary>基地车配置：驾驶手感、初始状态与部件清单。资产：Resources/Configs/VehicleConfig。</summary>
    [CreateAssetMenu(fileName = "VehicleConfig", menuName = "末日基地车/载具配置")]
    public class VehicleConfig : ScriptableObject
    {
        [Header("驾驶手感")]
        [Tooltip("前进最高速度（米/秒）")] public float maxSpeed = 17f;
        [Tooltip("倒车最高速度（米/秒）")] public float maxReverseSpeed = 7f;
        [Tooltip("加速度（米/秒²）")] public float acceleration = 8f;
        [Tooltip("刹车/减速力度")] public float braking = 15f;
        [Tooltip("转向速度（度/秒）")] public float turnDegreesPerSec = 55f;
        [Tooltip("低速转向力度下限（0..1），速度越低转向越钝")] public float lowSpeedSteerFactor = 0.3f;
        [Tooltip("达到该速度后转向力度恢复为满")] public float steerFullSpeedAt = 6f;
        [Tooltip("每行驶1米消耗的能量")] public float fuelPerMeter = 0.01f;

        [Header("车体")]
        [Tooltip("基地车血量上限")] public float hpMax = 200f;
        [Tooltip("能量（燃料）上限")] public float fuelMax = 100f;
        [Tooltip("新游戏初始能量")] public float initialFuel = 78f;
        [Tooltip("车体碰撞半径（米）")] public float vehicleRadius = 2.4f;
        [Tooltip("部署基地要求车速低于该值")] public float deployMaxSpeed = 1.5f;
        [Tooltip("水位低于水面该深度视为深水，阻挡车辆")] public float deepWaterBlockDepth = 0.35f;
        [Tooltip("撞到障碍后速度保留比例")] public float obstacleSpeedFactor = 0.6f;
        [Tooltip("车轮半径（米）：行驶时轮胎滚动角速度 = 车速 / 轮半径")] public float wheelRadius = 0.65f;

        [Header("车灯（部件：车灯）")]
        [Tooltip("车灯基础照射距离（米）")] public float headlightRange = 36f;
        [Tooltip("车灯基础光照强度")] public float headlightIntensity = 3.2f;
        [Tooltip("车灯聚光角度（度）")] public float headlightSpotAngle = 42f;
        [Tooltip("车灯颜色")] public Color headlightColor = new Color(1f, 0.95f, 0.82f);
        [Tooltip("车灯模型自发光颜色（开灯时）")] public Color headlightEmissionColor = new Color(1f, 0.93f, 0.75f);
        [Tooltip("车灯模型自发光基础强度（随灯光强度加成等比放大）")] public float headlightEmissionIntensity = 1.6f;

        [Header("部件清单（顺序与升级效果一一对应）")]
        [Tooltip("部件名称同时是存档匹配键：改名后旧存档将无法恢复该部件的等级/耐久")]
        public List<VehiclePartDef> parts = new List<VehiclePartDef>
        {
            new VehiclePartDef { displayName = "车体外壳" },
            new VehiclePartDef { displayName = "发动机" },
            new VehiclePartDef { displayName = "悬挂与轮胎" },
            new VehiclePartDef { displayName = "武器挂点" },
            new VehiclePartDef { displayName = "生活舱" },
            new VehiclePartDef { displayName = "车灯" },
        };
    }
}
