using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 载具高低模自动切换（SPEC_3D资产管线规范 1.3 / 5.5）。
    /// 按 AssetQuality.LowPoly 编译期宏选择模型源：WebGL(微信小游戏)=低模，其余=高模。
    /// 高低模共用同一套 Shader 与材质，渲染部分不做任何区分。
    ///
    /// 执行顺序 -90：必须早于 VehicleController / TurretController 的 Start
    /// （它们在那时捕获车轮/炮塔的基础旋转并查找节点）。
    ///
    /// 高模路径：若场景已存在装配好的 ModelRoot（编辑器可见的那份），直接复用，零改动；
    /// 低模路径：销毁现有 ModelRoot → 实例化低模 → 动态装配 → 指定共用材质 → 回接引用。
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class VehicleModelSwap : MonoBehaviour
    {
        [Serializable]
        public class PartMaterial
        {
            public string node;          // 契约节点名
            public Material material;    // 高低模共用材质
        }

        [Header("模型源（FBX 或 Prefab，节点须为英文契约名）")]
        public GameObject highModelSource;
        public GameObject lowModelSource;

        [Header("共用材质（按契约节点名指定）")]
        public List<PartMaterial> partMaterials = new List<PartMaterial>();

        [Header("测试")]
        [Tooltip("仅测试用：在编辑器/PC 内强制走低模路径，验证切换逻辑")]
        public bool debugForceLow;

        /// <summary>本次实际使用的档位。</summary>
        public bool UsingLowPoly { get; private set; }

        void Awake()
        {
            UsingLowPoly = AssetQuality.LowPoly || debugForceLow;
            var existing = transform.Find("ModelRoot");

            var source = UsingLowPoly ? lowModelSource : highModelSource;
            if (source == null)
            {
                Debug.LogWarning("[VehicleModelSwap] 缺少" + (UsingLowPoly ? "低模" : "高模") + "模型源，沿用场景现有模型");
                if (existing != null) Wire(existing);
                return;
            }

            // 一律从源重建：场景中的 ModelRoot 只是编辑器预览，其补偿角在装配当时写死，
            // FBX 根旋转/轴向变更后可能过期；运行时按当前 FBX 动态求解补偿，杜绝错配。
            // 必须先脱离层级再销毁：Destroy 延迟到帧末执行，
            // 若旧模型仍挂在车上，TurretController.Start 的 FindDeep 会先找到旧节点并绑定，
            // 帧末销毁后引用变 null，炮塔将彻底失效。
            if (existing != null)
            {
                existing.SetParent(null, false);
                Destroy(existing.gameObject);
            }

            var inst = Instantiate(source, transform);
            inst.name = "ModelRoot";
            inst.transform.localPosition = new Vector3(0f, 0.02f, 0f);   // 轮底贴地
            inst.transform.localScale = Vector3.one;                    // 保留源根旋转（轴向转换）

            VehicleModelRig.Build(inst.transform, transform);
            ApplyMaterials(inst.transform);
            Wire(inst.transform);
        }

#if UNITY_EDITOR
        /// <summary>编辑器预览：按当前高模源重建场景 ModelRoot（FBX 更新后手动刷新一次即可）。</summary>
        [ContextMenu("重建编辑器预览模型")]
        void RebuildPreview()
        {
            if (Application.isPlaying) return;
            var old = transform.Find("ModelRoot");
            if (old != null) DestroyImmediate(old.gameObject);
            if (highModelSource == null) { Debug.LogWarning("[VehicleModelSwap] 未指定高模源"); return; }

            var inst = Instantiate(highModelSource, transform);
            inst.name = "ModelRoot";
            inst.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            inst.transform.localScale = Vector3.one;
            VehicleModelRig.Build(inst.transform, transform);
            ApplyMaterials(inst.transform);
            Wire(inst.transform);
            UnityEditor.EditorUtility.SetDirty(gameObject);
            Debug.Log("[VehicleModelSwap] 编辑器预览模型已按当前 FBX 重建");
        }
#endif

        void ApplyMaterials(Transform modelRoot)
        {
            foreach (var pm in partMaterials)
            {
                if (pm == null || pm.material == null || string.IsNullOrEmpty(pm.node)) continue;
                var node = modelRoot.Find(pm.node);
                if (node == null) node = FindDeep(modelRoot, pm.node);
                if (node == null) continue;
                var rend = node.GetComponentInChildren<MeshRenderer>();
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = pm.material;
                rend.sharedMaterials = mats;
            }
        }

        void Wire(Transform modelRoot)
        {
            var vc = GetComponent<VehicleController>();
            if (vc == null) return;
            vc.frontWheelPivotL = modelRoot.Find("WheelFL");
            vc.frontWheelPivotR = modelRoot.Find("WheelFR");
            vc.rearWheelPivotL = modelRoot.Find("WheelBL");
            vc.rearWheelPivotR = modelRoot.Find("WheelBR");
            var l = modelRoot.Find("HeadlightL/HeadlightL_Spot");
            var r = modelRoot.Find("HeadlightR/HeadlightR_Spot");
            if (l != null) vc.headlightL = l.GetComponent<Light>();
            if (r != null) vc.headlightR = r.GetComponent<Light>();
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
