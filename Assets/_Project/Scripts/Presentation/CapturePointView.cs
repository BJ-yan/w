using UnityEngine;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 战略据点视图（台儿庄西门街垒 / 清真寺广场 / 东门石桥）：旗杆升降与地面占领区色环实时反映归属。
    /// </summary>
    public class CapturePointView : MonoBehaviour
    {
        public string SectorName = "战略据点";
        public float CaptureRadius = 7.5f;
        public Faction InitialOwner = Faction.Neutral;

        public SimCapturePoint SimPoint { get; private set; }

        private Transform _flagMesh;
        private MeshRenderer _flagRenderer;
        private MeshRenderer _ringRenderer;

        public void Bind(SimCapturePoint point)
        {
            SimPoint = point;
            CacheRenderers();
            UpdateVisual();
        }

        private void CacheRenderers()
        {
            var flagTf = transform.Find("SectorFlag");
            if (flagTf != null)
            {
                _flagMesh = flagTf;
                _flagRenderer = flagTf.GetComponent<MeshRenderer>();
            }
            var ringTf = transform.Find("SectorRing");
            if (ringTf != null)
            {
                _ringRenderer = ringTf.GetComponent<MeshRenderer>();
            }
        }

        public void UpdateVisual()
        {
            if (SimPoint == null) return;
            if (_flagRenderer == null || _ringRenderer == null)
            {
                CacheRenderers();
            }

            Color c = SimPoint.Owner switch
            {
                Faction.Nationalist => BattlefieldPalette.CoverHeavyGreen,
                Faction.ImperialJapan => BattlefieldPalette.PinnedDangerRed,
                _ => BattlefieldPalette.NeutralBanner
            };

            string key = $"Sector_{SimPoint.Owner}";
            var mat = BattlefieldMaterials.GetSolidUnlit(key, c);
            if (_flagRenderer != null) _flagRenderer.sharedMaterial = mat;
            if (_ringRenderer != null) _ringRenderer.sharedMaterial = mat;

            if (_flagMesh != null)
            {
                float height = Mathf.Lerp(1.6f, 5.2f, SimPoint.CaptureProgress);
                var p = _flagMesh.localPosition;
                p.y = Mathf.Lerp(p.y, height, Time.deltaTime * 6f);
                _flagMesh.localPosition = p;
            }
        }
    }
}
