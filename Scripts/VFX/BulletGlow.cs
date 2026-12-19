using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 子弹飞行自发光（拖尾 + 光点）：挂在 Resources/VFX/BulletGlow.prefab 根节点上。
    /// 可复用：任意枪械子弹把该预制体作为子物体挂上即可共用同一套发光设置。
    /// 重新启用时清空拖尾，避免对象池复用时残留上一发子弹的轨迹。
    /// </summary>
    public class BulletGlow : MonoBehaviour
    {
        public TrailRenderer trail;

        void OnEnable()
        {
            if (trail != null) trail.Clear();
        }
    }
}
