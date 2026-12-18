using UnityEngine;
using UnityEngine.AI;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 可破坏方向性掩体视图（砖石残垣 / 沙袋街垒）：
    /// 绑定 SimCoverSegment 与 NavMeshObstacle；炮火击毁后坍塌为碎石并取消寻路阻挡。
    /// </summary>
    public class CoverWallView : MonoBehaviour
    {
        public string CoverLabel = "沙袋街垒";
        public CoverLevel CoverLevel = CoverLevel.Heavy;
        public Vector2 HalfExtents = new Vector2(3.2f, 0.7f);
        public Vector2 ForwardNormal = new Vector2(0f, 1f);
        public float MaxIntegrity = 180f;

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

            // 掩体被炮火炸毁：压低为残破碎石堆并切换为焦土瓦砾材质
            var s = transform.localScale;
            transform.localScale = new Vector3(s.x, 0.22f, s.z);
            var p = transform.position;
            transform.position = new Vector3(p.x, 0.11f, p.z);

            var mr = GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = BattlefieldMaterials.GetSolidLit("DestroyedRubble", BattlefieldPalette.BrickRubble, 0.12f);
            }
        }
    }
}
