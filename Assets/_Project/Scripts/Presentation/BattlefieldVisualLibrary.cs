using UnityEngine;

namespace W.Presentation
{
    /// <summary>
    /// 序列化引用 1938 台儿庄写实 3D 预制体与 PBR 特效/贴花材质的资产库，
    /// 挂载于场景 BattlefieldController 上，确保 Editor 与 Standalone Player 构建均可直接加载且零缺失。
    /// </summary>
    [CreateAssetMenu(fileName = "BattlefieldVisualLibrary", menuName = "W/Battlefield Visual Library")]
    public class BattlefieldVisualLibrary : ScriptableObject
    {
        [Header("Infantry Prefabs (Rigged Humanoid + Helmet + WW2 Rifle)")]
        public GameObject RocOliveSoldierPrefab;
        public GameObject RocSlateSoldierPrefab;
        public GameObject IjaKhakiSoldierPrefab;

        [Header("Vehicles & Heavy Weapons")]
        public GameObject IjaType95TankPrefab;
        public GameObject AntiTankGunPrefab;
        public GameObject HeavyMgPrefab;
        public GameObject AmmoCratePrefab;

        [Header("PBR Materials & Decals")]
        public Material BattleSmokeMaterial;
        public Material ShellCraterDecalMaterial;
        public Material DestroyedRubbleMaterial;
        public Material GunMetalMaterial;
        public Material RifleWoodMaterial;
    }
}
