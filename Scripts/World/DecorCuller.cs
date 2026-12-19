using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 装饰物距离剔除（性能优化）：超出设定距离的树木等装饰整体停用，
    /// 同时关闭其碰撞（由 ResourceNode.SetCulled 处理），避免"隐形墙"。
    /// 参数见 Resources/Configs/SystemConfig（decorCullDistance / decorCullInterval）。
    /// 由 TerrainGenerator 在世界生成后挂载并注册树木。
    /// </summary>
    public class DecorCuller : MonoBehaviour
    {
        class Item
        {
            public GameObject go;
            public ResourceNode node;
            public Vector3 pos;
        }

        readonly List<Item> items = new List<Item>();
        float timer;

        /// <summary>当前可见数量（调试/验证用）。</summary>
        public int VisibleCount { get; private set; }
        public int TotalCount => items.Count;

        public void Register(GameObject go, ResourceNode node)
        {
            if (go == null) return;
            items.Add(new Item { go = go, node = node, pos = go.transform.position });
            VisibleCount++;
        }

        /// <summary>清空注册表（世界重新生成时调用）。</summary>
        public void Clear()
        {
            items.Clear();
            VisibleCount = 0;
        }

        /// <summary>区块卸载：移除该区块根下注册的装饰（在销毁区块对象之前调用）。</summary>
        public void UnregisterChunk(Transform chunkRoot)
        {
            if (chunkRoot == null) return;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                if (it.go == null || it.go.transform.IsChildOf(chunkRoot)) items.RemoveAt(i);
            }
        }

        void Update()
        {
            var cfg = GameConfig.Settings;
            float dist = cfg.decorCullDistance;
            if (dist <= 0f || items.Count == 0) return;

            timer += Time.deltaTime;
            if (timer < Mathf.Max(0.05f, cfg.decorCullInterval)) return;
            timer = 0f;

            Vector3 center = ActiveCenter();
            float sqr = dist * dist;
            int visible = 0;

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.go == null) continue;

                bool show = (it.pos - center).sqrMagnitude <= sqr;
                if (it.go.activeSelf != show)
                {
                    if (it.node != null) it.node.SetCulled(!show);
                    else it.go.SetActive(show);
                }
                if (show) visible++;
            }
            VisibleCount = visible;
        }

        /// <summary>剔除中心：步行时用角色位置，否则用基地车。</summary>
        static Vector3 ActiveCenter()
        {
            var mode = PlayerModeController.Instance;
            if (mode != null) return mode.ActivePosition;
            var gm = GameManager.Instance;
            return gm != null && gm.Vehicle != null ? gm.Vehicle.transform.position : Vector3.zero;
        }
    }
}
