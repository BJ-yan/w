using UnityEngine;
using UnityEngine.AI;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 可破坏方向性掩体视图（写实沙袋堆 / 弹孔青砖残垣 / 军用弹药箱堆）：
    /// 绑定 SimCoverSegment 与 NavMeshObstacle；炮火击毁后坍塌为碎石瓦砾并实时取消寻路阻挡。
    /// </summary>
    public class CoverWallView : MonoBehaviour
    {
        public string CoverLabel = "沙袋街垒";
        public CoverLevel CoverLevel = CoverLevel.Heavy;
        public Vector2 HalfExtents = new Vector2(3.2f, 0.7f);
        public Vector2 ForwardNormal = new Vector2(0f, 1f);
        public float MaxIntegrity = 180f;
        public Material DestroyedRubbleMaterial;

        public SimCoverSegment SimCover { get; private set; }

        private NavMeshObstacle _obstacle;
        private bool _collapsed;

        public void Bind(SimCoverSegment simCover)
        {
            SimCover = simCover;
            _obstacle = GetComponent<NavMeshObstacle>();
        }

        public void SyncVisual()
        {
            if (SimCover == null || _collapsed) return;
            if (!SimCover.IsDestroyed) return;

            _collapsed = true;
            if (_obstacle != null)
            {
                _obstacle.carving = false;
                _obstacle.enabled = false;
            }

            // 掩体被炮火炸毁：将所有子模型压平坍塌为低矮瓦砾堆，并切换焦土碎砖材质
            var s = transform.localScale;
            transform.localScale = new Vector3(s.x, Mathf.Max(0.16f, s.y * 0.22f), s.z);

            Material rubbleMat = DestroyedRubbleMaterial != null
                ? DestroyedRubbleMaterial
                : BattlefieldMaterials.GetSolidLit("DestroyedRubble", BattlefieldPalette.BrickRubble, 0.12f);

            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = rubbleMat;
            }
        }
    }
}
