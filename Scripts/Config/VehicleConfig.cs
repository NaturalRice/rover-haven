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

        [Header("越野能力")]
        [Tooltip("可攀爬的最大坡度（度）：候选点地形坡度超过该值且不比当前位置更缓时不能继续向上爬（陡坡：停止推进并沿坡向下溜车）")] public float maxClimbSlopeDeg = 32f;
        [Tooltip("可越过的最大台阶高度（米）：沿行进方向 1m 探针的地形抬升超过该值视为过高台阶被阻挡；独立低矮障碍按障碍高度单独判定")] public float maxStepHeight = 0.6f;
        [Tooltip("陡坡溜车速度上限（米/秒）")] public float slideSpeedMax = 4f;
        [Tooltip("溜车加速度（米/秒²）：陡坡上沿坡向下的溜车速度增长速度")] public float slideAccel = 2.5f;
        [Tooltip("坡阻力（米/秒²）：溜车时的减速抵抗，离开陡坡后溜车速度以此回落")] public float slideResistance = 1.2f;
        [Tooltip("车身姿态探针距离（米）：车头/车尾各一处（地形 + 可通行低矮障碍顶面高度）")] public float poseProbeDistance = 2f;
        [Tooltip("车身姿态倾斜平滑速度（越大越快跟上，避免抖动）")] public float poseSmoothSpeed = 6f;
        [Tooltip("车身姿态最大附加俯仰角（度）：限制前轮爬上低矮障碍时的抬起幅度，防翻得太夸张")] public float poseMaxPitchDeg = 18f;
        [Tooltip("侧倾探针横向偏移（米）：左右探针相对车体中心的横向距离（对应轮距的一半）")] public float rollProbeOffset = 1.1f;
        [Tooltip("侧倾平滑速度（越大越快跟上，避免抖动）")] public float rollSmoothSpeed = 6f;
        [Tooltip("最大侧倾角度（度）：限制单侧轮胎压上低矮障碍时的侧倾幅度，防翻车效果")] public float poseMaxRollDeg = 14f;
        [Tooltip("中心探针俯仰权重：障碍落在车体中部（四轮未踩上）时，中心探针带来的补充俯仰强度（0=关闭该效果）")] public float centerProbeWeight = 0.4f;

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
