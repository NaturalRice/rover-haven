using UnityEngine;

namespace RoverHaven
{
    /// <summary>闪光面片始终朝向相机（用于枪口/命中/子弹光点面片）。</summary>
    public class VfxBillboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
