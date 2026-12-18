using UnityEngine;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 实体后勤辎重补给站标记组件（断剑式实体补给光环：范围内自动补弹与休整补员）。
    /// </summary>
    public class SupplyDepotView : MonoBehaviour
    {
        public string DepotName = "国军运河辎重站";
        public Faction Faction = Faction.Nationalist;
        public float SupplyRadius = TacticalConstants.SupplyAuraRadius;
    }
}
