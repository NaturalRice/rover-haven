using System;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 模型变体集合：同一类物件的多个外观变体（如 3 种岩石 / 3 种废墟建筑），
    /// 生成时随机选一种；高/低模按 AssetQuality.LowPoly 切换，材质共用。
    /// 数组下标一一对应：highModels[i] ↔ lowModels[i] ↔ materials[i]。
    /// </summary>
    [Serializable]
    public class ModelVariantSet
    {
        public string name;
        public GameObject[] highModels;
        public GameObject[] lowModels;
        public Material[] materials;

        public int Count => highModels != null ? highModels.Length : 0;

        /// <summary>是否配置了可用模型。</summary>
        public bool HasModels => highModels != null && highModels.Length > 0;
    }
}
