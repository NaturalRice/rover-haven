using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 载具模型装配（SPEC_3D资产管线规范 附录A 节点契约）。
    /// 把一份"根下平铺、英文契约名"的模型 FBX 实例，装配成玩法脚本可用的结构：
    /// - 需脚本旋转的节点（炮塔座/炮管/四轮）：网格移入 Mesh 子节点保持外观，
    ///   节点自身旋转对齐到车辆坐标系（Y=上、Z=前），使偏航/俯仰/滚动轴正确；
    /// - 炮管挂到炮塔座下随动；
    /// - 大灯挂 _Spot 光源子节点。
    ///
    /// 补偿角按节点实际世界变换动态求解，因此**不依赖 FBX 的根旋转/轴向约定**：
    /// 高模 (270,180,0) 与低模 (270,0,0) 这类差异无需分别处理。
    /// </summary>
    public static class VehicleModelRig
    {
        public static readonly string[] WheelNodes = { "WheelFL", "WheelFR", "WheelBL", "WheelBR" };

        /// <summary>装配模型根节点（modelRoot 必须已挂到 vehicle 下）。</summary>
        public static void Build(Transform modelRoot, Transform vehicle)
        {
            var turret = modelRoot.Find("TurretBase");
            var barrel = modelRoot.Find("TurretBarrel");

            // 炮塔座先对齐，炮管再挂到其下（顺序不能反）
            if (turret != null) WrapRotatable(turret, vehicle);
            if (turret != null && barrel != null && barrel.parent != turret)
                barrel.SetParent(turret, true);
            if (barrel != null) WrapRotatable(barrel, vehicle);

            foreach (var w in WheelNodes)
            {
                var t = modelRoot.Find(w);
                if (t != null) WrapRotatable(t, vehicle);
            }

            AddHeadlightSpot(modelRoot, vehicle, "HeadlightL");
            AddHeadlightSpot(modelRoot, vehicle, "HeadlightR");
        }

        /// <summary>车辆坐标系下的世界旋转。</summary>
        static Quaternion InVehicle(Transform t, Transform vehicle)
        {
            return Quaternion.Inverse(vehicle.rotation) * t.rotation;
        }

        /// <summary>
        /// 把节点变成"可被脚本旋转"的干净轴系：
        /// 节点世界旋转归正（Y=上、Z=前），网格移入子节点并保留原世界姿态。
        /// </summary>
        static void WrapRotatable(Transform node, Transform vehicle)
        {
            Quaternion originalWorld = InVehicle(node, vehicle);          // 网格原本的世界姿态
            Quaternion parentWorld = InVehicle(node.parent, vehicle);
            Quaternion align = Quaternion.Inverse(parentWorld);           // 使节点世界旋转归正

            var mf = node.GetComponent<MeshFilter>();
            var mr = node.GetComponent<MeshRenderer>();
            if (mf != null && mr != null)
            {
                var meshGo = new GameObject("Mesh");
                meshGo.transform.SetParent(node, false);
                meshGo.transform.localPosition = Vector3.zero;
                meshGo.transform.localScale = Vector3.one;
                meshGo.transform.localRotation = originalWorld;           // 抵消节点归正，外观不变
                meshGo.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                meshGo.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                // 必须立即销毁：Destroy 延迟到帧末，会让后续 GetComponentInChildren<MeshRenderer>
                // 命中待销毁的旧渲染器，导致材质指定到旧对象上、新 Mesh 子节点仍是默认白材质
                Object.DestroyImmediate(mf);
                Object.DestroyImmediate(mr);
            }
            node.localRotation = align;
        }

        static void AddHeadlightSpot(Transform modelRoot, Transform vehicle, string node)
        {
            var h = modelRoot.Find(node);
            if (h == null) return;
            if (h.Find(node + "_Spot") != null) return;

            var spot = new GameObject(node + "_Spot");
            spot.transform.SetParent(h, false);
            spot.transform.localPosition = Vector3.zero;
            // 目标：光源朝车头(+Z)并下倾6°；换算到该节点的局部系
            Quaternion parentWorld = InVehicle(h, vehicle);
            spot.transform.localRotation = Quaternion.Inverse(parentWorld) * Quaternion.Euler(6f, 0f, 0f);

            var cfg = GameConfig.Vehicle;
            var l = spot.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = cfg.headlightRange;
            l.spotAngle = cfg.headlightSpotAngle;
            l.intensity = cfg.headlightIntensity;
            l.color = cfg.headlightColor;
            l.shadows = LightShadows.None;
            l.enabled = false;   // 默认关闭，由玩家在车辆详情面板手动开关
        }
    }
}
