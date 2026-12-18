using UnityEngine;

namespace W.Presentation
{
    /// <summary>
    /// 1938 台儿庄《英雄连3》美漫写实视觉资产库：
    /// 包含双阵营按史料分工的 7 种分体单兵预制体、6 种差异化重武器与轻坦预制体，
    /// 以及美漫体积烟雾、纯圆形炮击弹坑 Mesh/材质（彻底杜绝方形贴花框）。
    /// </summary>
    [CreateAssetMenu(fileName = "BattlefieldVisualLibrary", menuName = "W/Battlefield Visual Library")]
    public class BattlefieldVisualLibrary : ScriptableObject
    {
        [Header("Nationalist Army (ROC) Specialized Soldiers")]
        public GameObject RocOfficerPrefab;       // 中央军班长：M35钢盔 + 橄榄绿德械军装 + 毛瑟C96驳壳枪 + 红袖标
        public GameObject RocZb26GunnerPrefab;    // 中央军机枪手：M35钢盔 + 捷克式ZB-26轻机枪（顶部醒目竖直弹匣）
        public GameObject RocRiflemanPrefab;      // 中央军步枪手：M35钢盔 + 中正式长步枪+刺刀 + 木柄手榴弹
        public GameObject RocDadaoAssaultPrefab;  // 西北军31师敢死队：灰蓝布军装 + 布军帽 + 厚背红绸大刀 + 盒子炮 + 胸挂手榴弹

        [Header("Imperial Japanese Army (IJA) Specialized Soldiers")]
        public GameObject IjaOfficerPrefab;       // 濑谷支队分队长：土黄昭五军装 + 软战斗帽 + 九八式指挥刀 + 南部手枪
        public GameObject IjaType96GunnerPrefab;  // 濑谷支队轻机枪手：九零盔+帽垂 + 九六式/歪把子轻机枪
        public GameObject IjaRiflemanPrefab;      // 濑谷支队步枪手：九零盔+帽垂 + 长刺刀三八式步枪

        [Header("Vehicles & Faction-Distinct Heavy Weapons")]
        public GameObject IjaType95TankPrefab;    // 铆接美漫三色迷彩九五式轻型坦克
        public GameObject AntiTankGunPrefab;      // 国军德制 PaK 36 37mm 战防炮
        public GameObject RocMg24Prefab;          // 国军粗筒水冷民24式马克沁重机枪
        public GameObject IjaType92MgPrefab;      // 日军空冷散热片九二式重机枪（鸡脖子造型）
        public GameObject RocMortar82Prefab;      // 国军二十式 82mm 重型迫击炮
        public GameObject IjaKneeMortar89Prefab;  // 日军八九式 50mm 轻便掷弹筒
        public GameObject AmmoCratePrefab;        // 写实军用弹药箱

        [Header("VFX, Circular Crater & Rubble Materials")]
        public Material BattleSmokeMaterial;
        public Mesh CraterDiscMesh;
        public Material CraterDiscMaterial;
        public Material DestroyedRubbleMaterial;
        public Material GunMetalMaterial;
        public Material RifleWoodMaterial;
    }
}
