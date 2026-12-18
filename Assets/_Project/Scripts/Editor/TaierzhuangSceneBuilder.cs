using System.IO;
using System.Text;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using W.Core;
using W.Presentation;
using W.Simulation;
using W.UI;

namespace W.Editor
{
    /// <summary>
    /// 1938 台儿庄《英雄连3》美式漫画厚涂风格运河古镇场景构建器：
    /// 1) 规整古镇城市肌理：切石路缘石夹道、美漫手绘青石主街、四合院连片街区（灰白抹面墙+青砖勒脚+朱褐木窗+美漫青灰瓦顶+连通院墙与中式门楼）；
    /// 2) 风格化庭院古柏/垂柳、中式运河拱桥、反坦克拒马、手绘连续沙袋工事与弹孔青砖残垣；
    /// 3) 纯圆形径向羽化弹坑 Mesh（数学上彻底杜绝任何方形/菱形贴花重影）；
    /// 4) 阳光明快暖调美漫光照与 ACES 后处理，确保步兵、战车、掩体剪影一目了然。
    /// </summary>
    public static class TaierzhuangSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/BattlefieldSandbox.unity";
        private const string VolumeProfilePath = "Assets/_Project/Settings/Rendering/BattlefieldVolumeProfile.asset";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string ComicMatDir = "Assets/_Project/Art/Materials/Comic";
        private const string ModelDir = "Assets/_Project/Art/Models";
        private const string RingMeshPath = "Assets/_Project/Art/Models/Mesh_TacticalRing.asset";
        private const string CraterMeshPath = "Assets/_Project/Art/Models/Mesh_CraterDisc.asset";
        private const string PanelSettingsPath = "Assets/_Project/UI/TacticalPanelSettings.asset";
        private const string ThemePath = "Assets/_Project/UI/TacticalTheme.tss";
        private const string HudUxmlPath = "Assets/_Project/UI/TacticalHud.uxml";

        private const string SandbagModelPath = "Assets/ThirdParty/Props/Bags/Bags - Props for Interior/models/prefab/bags_1.prefab";
        private const string RuinWallModelPath = "Assets/ThirdParty/Environment/EmbersStorm/Prefabs/Walls/Ruins_BrokenWall_A.prefab";
        private const string RuinArchModelPath = "Assets/ThirdParty/Environment/EmbersStorm/Prefabs/Walls/Ruins_Arch_A.prefab";
        private const string ChineseBridgePath = "Assets/ThirdParty/Environment/Erbeilo3D/3D Model/Bridge/Model/Bridge.fbx";
        private const string DefensivePropsFbxPath = "Assets/ThirdParty/Props/DefensiveProps/models/Defensive_props.fbx";
        private const string RubbleBigPrefabPath = "Assets/ThirdParty/Environment/RubbleAndDebrisSample/Prefabs/Rubble_Big_Sample.prefab";
        private const string DestroyedHouseFbxPath = "Assets/ThirdParty/Environment/WorldWar1Pack/Models/Destroyed_House_V1.fbx";
        private const string OldVillageHousePath = "Assets/ThirdParty/Environment/NikolayFedorov/OldVillage/SurvivalOldHouse01/SurvivalOldHouse01_prefab.prefab";
        private const string DeadTreePrefabPath = "Assets/ThirdParty/Environment/PolylisedDesert/Prefabs/prefab_trees/dead_tree_f.prefab";

        [MenuItem("W/Rebuild Taierzhuang M1 Scene")]
        public static void RebuildMenu()
        {
            Debug.Log(BuildAndBakeScene());
        }

        public static string BuildAndBakeScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(ModelDir);

            // 0. 刷新美漫厚涂材质与 1938 史料分工预制体库
            var visualLibrary = TaierzhuangPrefabBuilder.BuildAllPrefabsAndLibrary(out string prefabLog);
            var ringMesh = EnsureRingMeshAsset();
            var craterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CraterMeshPath);

            // 1. 加载全套统一美漫厚涂材质（W/TaierzhuangComicLit）
            var earthMat = LoadComic("Comic_BattlefieldEarth.mat");
            var cobbleMat = LoadComic("Comic_Cobble.mat");
            var plasterWallMat = LoadComic("Comic_PlasterWall.mat");
            var plasterOchreMat = LoadComic("Comic_PlasterWall_Ochre.mat");
            var brickMat = LoadComic("Comic_GrayBrick.mat");
            var roofMat = LoadComic("Comic_ChineseRoof.mat");
            var sandbagMat = LoadComic("Comic_Sandbag.mat");
            var timberMat = LoadComic("Comic_ChineseTimber.mat");
            var curbStoneMat = LoadComic("Comic_StoneCurb.mat");
            var canalMat = LoadComic("Comic_CanalWater.mat");
            var steelMat = LoadComic("Comic_GunMetal.mat");
            var windowMat = LoadComic("Comic_DarkWindow.mat");
            var deadBarkMat = LoadComic("Mat_1938_DeadBark.mat");
            var awningMat = LoadComic("Mat_1938_AwningStripe.mat");
            var rocTentMat = LoadComic("Comic_RocCanvasTent.mat");
            var ijaTentMat = LoadComic("Comic_IjaCanvasTent.mat");
            var craterDiscMat = LoadComic("Comic_CraterDisc.mat");

            var supplyRocMat = SaveSolidUnlitMat("Mat_SupplyRocRing", BattlefieldPalette.SupplyCyan);
            var supplyIjaMat = SaveSolidUnlitMat("Mat_SupplyIjaRing", BattlefieldPalette.TracerAccent);
            var neutralMat = SaveSolidUnlitMat("Mat_SectorNeutral", BattlefieldPalette.NeutralBanner);
            var skyboxMat = SaveProceduralSkyboxMat("Mat_TaierzhuangSky");

            var sandbagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SandbagModelPath);
            var ruinWallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RuinWallModelPath);
            var ruinArchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RuinArchModelPath);
            var chineseBridgeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ChineseBridgePath);
            var rubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RubbleBigPrefabPath);
            var destroyedHouseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(DestroyedHouseFbxPath);
            var oldVillageHouse = AssetDatabase.LoadAssetAtPath<GameObject>(OldVillageHousePath);
            var deadTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DeadTreePrefabPath);
            var hedgehogMesh = ExtractSubMesh(DefensivePropsFbxPath, "Antitank_hedgehog");

            // 2. 配置 PC 桌面最高画质
            var qualityNames = QualitySettings.names;
            int pcIdx = System.Array.IndexOf(qualityNames, "PC");
            if (pcIdx < 0) pcIdx = qualityNames.Length - 1;
            QualitySettings.SetQualityLevel(pcIdx, true);

            // 3. 创建新场景并配置严格对齐《英雄连3》参考图的低角暖金日光、强暖尘大气雾与无边界战火硝烟
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.74f, 0.70f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.68f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.31f, 0.25f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.81f, 0.75f, 0.65f, 1f);
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 142f;

            // 4. 低角度斜射暖金阳光（24° 俯角拉出参考图同款长斜影与体积感！）
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.91f, 0.76f, 1f);
            dirLight.intensity = 2.25f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.86f;
            dirLight.shadowBias = 0.014f;
            dirLight.shadowNormalBias = 0.06f;
            lightGo.transform.rotation = Quaternion.Euler(24f, 308f, 0f);

            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            var volGo = new GameObject("Global Volume");
            volGo.layer = 0;
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // 5. 构建规整的台儿庄运河古镇道路网格 + 无边界 460m 鲁南黄土外延地表（彻底消灭悬空方板边！）
            var mapRoot = new GameObject("TaierzhuangMap");
            var floor = CreateStaticBox("BattlefieldGround", mapRoot.transform, new Vector3(0f, -0.25f, 0f), new Vector3(114f, 0.5f, 114f), Vector3.zero, earthMat, true);
            var outerGround = CreateVisualBox("OuterShandongPlain", mapRoot.transform, new Vector3(0f, -0.28f, 0f), new Vector3(460f, 0.5f, 460f), Vector3.zero, earthMat);
            var outerEarthMat = new Material(earthMat);
            outerEarthMat.SetTextureScale("_BaseMap", new Vector2(56f, 56f));
            outerEarthMat.SetTextureScale("_BumpMap", new Vector2(56f, 56f));
            string outerEarthPath = $"{ComicMatDir}/Inst_OuterShandongEarth.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(outerEarthPath) != null) AssetDatabase.DeleteAsset(outerEarthPath);
            AssetDatabase.CreateAsset(outerEarthMat, outerEarthPath);
            outerGround.GetComponent<MeshRenderer>().sharedMaterial = outerEarthMat;

            var roadsRoot = new GameObject("CurbedStreetGrid").transform;
            roadsRoot.SetParent(mapRoot.transform, false);

            // 南北中轴青石主街 + 东西城门横街 + 东西纵巷 + 清真寺中心广场（路口完全贯通无横穿路缘石！）
            CreatePavedRoadWithCurbs("MainStreetNS", roadsRoot, new Vector3(0f, 0.02f, 0f), new Vector3(10.8f, 0.04f, 92f), cobbleMat, curbStoneMat, new Vector2(2.7f, 23f), false, false);
            CreatePavedRoadWithCurbs("CrossStreetEW", roadsRoot, new Vector3(0f, 0.025f, 0f), new Vector3(88f, 0.04f, 9.6f), cobbleMat, curbStoneMat, new Vector2(22f, 2.4f), false, false);
            CreatePavedRoadWithCurbs("WestAlley", roadsRoot, new Vector3(-26f, 0.02f, 0f), new Vector3(7.6f, 0.04f, 66f), cobbleMat, curbStoneMat, new Vector2(1.9f, 16.5f), false, false);
            CreatePavedRoadWithCurbs("EastAvenue", roadsRoot, new Vector3(26f, 0.02f, 0f), new Vector3(8.6f, 0.04f, 66f), cobbleMat, curbStoneMat, new Vector2(2.1f, 16.5f), false, false);

            // 分段式路缘石：仅贴合南北中轴路与四角院落外沿，绝不横切路口或压在坦克履带下！
            CreateVisualBox("Curb_SouthRoadW", roadsRoot, new Vector3(-5.6f, 0.065f, -24.5f), new Vector3(0.32f, 0.13f, 29.0f), Vector3.zero, curbStoneMat);
            CreateVisualBox("Curb_SouthRoadE", roadsRoot, new Vector3(5.6f, 0.065f, -24.5f), new Vector3(0.32f, 0.13f, 29.0f), Vector3.zero, curbStoneMat);
            CreateVisualBox("Curb_NorthRoadW", roadsRoot, new Vector3(-5.6f, 0.065f, 26.5f), new Vector3(0.32f, 0.13f, 27.0f), Vector3.zero, curbStoneMat);
            CreateVisualBox("Curb_NorthRoadE", roadsRoot, new Vector3(5.6f, 0.065f, 26.5f), new Vector3(0.32f, 0.13f, 27.0f), Vector3.zero, curbStoneMat);

            // 清真寺中心广场开阔青石铺装
            CreatePavedStrip("CentralPlazaPaving", roadsRoot, new Vector3(0f, 0.032f, 2f), new Vector3(20.6f, 0.045f, 18.6f), cobbleMat, new Vector2(5.2f, 4.7f));

            // 南端京杭大运河与切石驳岸（向东西自然延伸至远雾中，无生硬截断！）
            CreateVisualBox("SouthCanalWater", mapRoot.transform, new Vector3(0f, 0.03f, -45.5f), new Vector3(320f, 0.05f, 11f), Vector3.zero, canalMat);
            CreateStaticBox("SouthCanalBank", mapRoot.transform, new Vector3(0f, 0.40f, -40.8f), new Vector3(114f, 0.80f, 1.4f), Vector3.zero, brickMat, true);
            CreateVisualBox("SouthCanalBankOuterW", mapRoot.transform, new Vector3(-108f, 0.36f, -40.8f), new Vector3(104f, 0.72f, 1.4f), Vector3.zero, brickMat);
            CreateVisualBox("SouthCanalBankOuterE", mapRoot.transform, new Vector3(108f, 0.36f, -40.8f), new Vector3(104f, 0.72f, 1.4f), Vector3.zero, brickMat);
            CreateVisualBox("SouthCanalCoping", mapRoot.transform, new Vector3(0f, 0.82f, -40.8f), new Vector3(320f, 0.14f, 1.65f), Vector3.zero, curbStoneMat);

            // 东门运河支流 + 切石河堤 + 31K 面中式拱桥
            CreateVisualBox("EastStreamNorth", mapRoot.transform, new Vector3(36.5f, 0.03f, 24f), new Vector3(6.2f, 0.05f, 36f), Vector3.zero, canalMat);
            CreateVisualBox("EastStreamSouth", mapRoot.transform, new Vector3(36.5f, 0.03f, -24f), new Vector3(6.2f, 0.05f, 36f), Vector3.zero, canalMat);
            CreateVisualBox("EastStreamWallWN", mapRoot.transform, new Vector3(33.2f, 0.25f, 24f), new Vector3(0.6f, 0.5f, 36f), Vector3.zero, curbStoneMat);
            CreateVisualBox("EastStreamWallWS", mapRoot.transform, new Vector3(33.2f, 0.25f, -24f), new Vector3(0.6f, 0.5f, 36f), Vector3.zero, curbStoneMat);
            CreatePavedStrip("EastStoneBridgeDeck", roadsRoot, new Vector3(36.5f, 0.045f, 0f), new Vector3(9.0f, 0.07f, 11.2f), cobbleMat, new Vector2(2.3f, 2.8f));
            if (chineseBridgeFbx != null)
            {
                var bridgeRoot = new GameObject("EastChineseCanalBridge");
                bridgeRoot.transform.SetParent(mapRoot.transform, false);
                bridgeRoot.transform.position = new Vector3(36.5f, 0f, 0f);
                bridgeRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var bridgeInst = Object.Instantiate(chineseBridgeFbx, bridgeRoot.transform);
                bridgeInst.name = "BridgeMesh";
                bridgeInst.transform.localScale = new Vector3(1.85f, 0.85f, 1.05f);
                bridgeInst.transform.localPosition = new Vector3(2.96f * 1.85f, -0.05f, 0f);
                foreach (var c in bridgeInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in bridgeInst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = timberMat;
                bridgeInst.isStatic = true;
            }
            CreateStaticBox("EastBridgeParapetN", mapRoot.transform, new Vector3(36.5f, 0.60f, 5.9f), new Vector3(8.4f, 1.0f, 0.55f), Vector3.zero, brickMat, true);
            CreateStaticBox("EastBridgeParapetS", mapRoot.transform, new Vector3(36.5f, 0.60f, -5.9f), new Vector3(8.4f, 1.0f, 0.55f), Vector3.zero, brickMat, true);

            // 6. 四大规整台儿庄连片四合院街区（严格对齐路网，绝不散乱浮在泥地上！）
            var townRoot = new GameObject("TaierzhuangCourtyardBlocks").transform;
            townRoot.SetParent(mapRoot.transform, false);

            // 西南四合院街区（暖米白抹灰主堂+厢房+连片院墙+战损枯树）
            BuildCourtyardCompound("Block_Southwest", townRoot, new Vector3(-14.5f, 0f, -16.5f), new Vector3(14.0f, 0f, 13.5f), false,
                plasterWallMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, cobbleMat, deadBarkMat, awningMat);

            // 东南茶肆街区（赭粉风化老屋+战损露梁商铺+院墙+枯树）
            BuildCourtyardCompound("Block_Southeast", townRoot, new Vector3(14.5f, 0f, -16.5f), new Vector3(14.0f, 0f, 13.5f), true,
                plasterOchreMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, cobbleMat, deadBarkMat, awningMat);

            // 西北粮仓四合院（战损大屋+院墙+门楼）
            BuildCourtyardCompound("Block_Northwest", townRoot, new Vector3(-14.5f, 0f, 18.5f), new Vector3(14.0f, 0f, 13.5f), true,
                plasterOchreMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, cobbleMat, deadBarkMat, awningMat);

            // 东北商会大院（暖米白青瓦厅堂+院墙+枯树）
            BuildCourtyardCompound("Block_Northeast", townRoot, new Vector3(14.5f, 0f, 18.5f), new Vector3(14.0f, 0f, 13.5f), false,
                plasterWallMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, cobbleMat, deadBarkMat, awningMat);

            // 外围战损写实废墟与街口老屋组（融合真实高模炮毁砖楼与风化老屋，对齐参考图厚重残垣感！）
            if (oldVillageHouse != null)
            {
                PlaceRealisticHouse("WestGateOldHouse", townRoot, oldVillageHouse, new Vector3(-37.5f, 0f, -15.5f), 90f, 0.92f, null);
                PlaceRealisticHouse("NorthGateOldHouse", townRoot, oldVillageHouse, new Vector3(24.5f, 0f, 34.5f), 180f, 0.90f, null);
            }
            else
            {
                BuildComicChineseHouse("WestGateInn", townRoot, new Vector3(-37.5f, 0f, -15.5f), new Vector3(10.5f, 4.4f, 7.6f), 0f, plasterOchreMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, false, true);
                BuildComicChineseHouse("NorthGateBarracks", townRoot, new Vector3(24.5f, 0f, 34.5f), new Vector3(11.5f, 4.5f, 6.8f), 0f, plasterWallMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, false, true);
            }
            if (destroyedHouseFbx != null)
            {
                PlaceRealisticHouse("WestGateBombedRuin", townRoot, destroyedHouseFbx, new Vector3(-37.5f, 0f, 15.5f), 0f, 0.72f, brickMat);
                PlaceRealisticHouse("EastBridgeBombedRuin", townRoot, destroyedHouseFbx, new Vector3(44.5f, 0f, 15.0f), 90f, 0.65f, brickMat);
            }
            else
            {
                BuildComicChineseHouse("WestGateShop", townRoot, new Vector3(-37.5f, 0f, 15.5f), new Vector3(10.0f, 4.0f, 7.4f), 0f, plasterWallMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, true, false);
                BuildComicChineseHouse("EastBridgeTower", townRoot, new Vector3(44.5f, 0f, 15.0f), new Vector3(8.5f, 5.2f, 7.2f), 0f, plasterOchreMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, false, true);
            }
            BuildComicChineseHouse("SouthDockHall", townRoot, new Vector3(-24.5f, 0f, -33.5f), new Vector3(11.5f, 4.4f, 6.8f), 0f, plasterWallMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, false, true);

            // 战场四周远景废墟与战损围墙轮廓（彻底遮蔽平直地图边界，低俯仰角观察如真实古城街区延伸！）
            var horizonRoot = new GameObject("HorizonPerimeterRuins").transform;
            horizonRoot.SetParent(townRoot, false);
            if (destroyedHouseFbx != null)
            {
                PlaceRealisticHouse("HorizonRuin_NW", horizonRoot, destroyedHouseFbx, new Vector3(-42f, 0f, 38f), 12f, 0.90f, brickMat);
                PlaceRealisticHouse("HorizonRuin_N", horizonRoot, destroyedHouseFbx, new Vector3(-12f, 0f, 47f), 178f, 0.88f, brickMat);
                PlaceRealisticHouse("HorizonRuin_NE", horizonRoot, destroyedHouseFbx, new Vector3(44f, 0f, 36f), -85f, 0.88f, brickMat);
                PlaceRealisticHouse("HorizonRuin_W", horizonRoot, destroyedHouseFbx, new Vector3(-49f, 0f, 0f), 88f, 0.85f, brickMat);
                PlaceRealisticHouse("HorizonRuin_E", horizonRoot, destroyedHouseFbx, new Vector3(49f, 0f, -14f), -92f, 0.85f, brickMat);
            }
            if (oldVillageHouse != null)
            {
                PlaceRealisticHouse("HorizonHouse_N2", horizonRoot, oldVillageHouse, new Vector3(12f, 0f, 49f), 190f, 0.96f, null);
                PlaceRealisticHouse("HorizonHouse_SW", horizonRoot, oldVillageHouse, new Vector3(-47f, 0f, -32f), 75f, 0.94f, null);
                PlaceRealisticHouse("HorizonHouse_SE", horizonRoot, oldVillageHouse, new Vector3(46f, 0f, -32f), -105f, 0.94f, null);
            }
            BuildYardWallSegment("HorizonWall_N", horizonRoot, new Vector3(0f, 0f, 44.5f), new Vector3(36f, 2.4f, 0.55f), brickMat, roofMat);
            BuildYardWallSegment("HorizonWall_W", horizonRoot, new Vector3(-45.5f, 0f, 0f), new Vector3(0.55f, 2.4f, 42f), brickMat, roofMat);

            // 远景外圈连片战火城镇剪影（55m..118m 环绕四周，融入暖金战尘雾中，彻底消除方板地图边缘！）
            (Vector3 p, Vector3 sz, float yaw, bool dmg)[] outerTownBlocks =
            {
                (new Vector3(-62f, 0f, 58f), new Vector3(13f, 5.4f, 8.5f), 8f, true),
                (new Vector3(-30f, 0f, 64f), new Vector3(15f, 6.2f, 9.0f), -4f, false),
                (new Vector3(-4f, 0f, 68f), new Vector3(14f, 5.8f, 8.2f), 3f, true),
                (new Vector3(26f, 0f, 62f), new Vector3(16f, 6.6f, 9.2f), -6f, true),
                (new Vector3(58f, 0f, 56f), new Vector3(14f, 5.2f, 8.6f), 14f, false),
                (new Vector3(-72f, 0f, 24f), new Vector3(12f, 5.0f, 14f), 5f, true),
                (new Vector3(-70f, 0f, -14f), new Vector3(12f, 5.5f, 15f), -5f, false),
                (new Vector3(72f, 0f, 26f), new Vector3(13f, 5.8f, 14f), -8f, true),
                (new Vector3(70f, 0f, -16f), new Vector3(12f, 4.9f, 13f), 6f, false),
                (new Vector3(-48f, 0f, 86f), new Vector3(18f, 7.2f, 10f), 0f, true),
                (new Vector3(8f, 0f, 92f), new Vector3(20f, 7.8f, 11f), 4f, true),
                (new Vector3(54f, 0f, 84f), new Vector3(17f, 6.8f, 10f), -6f, false),
                (new Vector3(-56f, 0f, -66f), new Vector3(15f, 5.2f, 9f), 5f, false),
                (new Vector3(0f, 0f, -72f), new Vector3(18f, 5.6f, 10f), -2f, true),
                (new Vector3(58f, 0f, -64f), new Vector3(16f, 5.4f, 9f), 8f, false)
            };
            for (int i = 0; i < outerTownBlocks.Length; i++)
            {
                var b = outerTownBlocks[i];
                BuildComicChineseHouse($"OuterTownSilhouette_{i + 1}", horizonRoot, b.p, b.sz, b.yaw,
                    i % 2 == 0 ? plasterWallMat : plasterOchreMat, brickMat, roofMat, timberMat, curbStoneMat, windowMat, awningMat, b.dmg, false);
            }
            // 远景枯树丛与侧翼木桩铁丝网（对齐 CoH3 参考图右侧铁丝网与远景植被层次！）
            Vector3[] outerTrees =
            {
                new Vector3(-56f, 0f, 42f), new Vector3(-22f, 0f, 55f), new Vector3(34f, 0f, 52f),
                new Vector3(58f, 0f, 32f), new Vector3(-60f, 0f, -38f), new Vector3(60f, 0f, -38f),
                new Vector3(-16f, 0f, 74f), new Vector3(40f, 0f, 72f)
            };
            for (int i = 0; i < outerTrees.Length; i++)
            {
                PlaceDeadTree($"OuterDeadTree_{i + 1}", horizonRoot, deadTreePrefab, outerTrees[i], 0.56f + (i % 3) * 0.12f, i * 67f, deadBarkMat);
            }
            BuildBarbedWireLine("BarbedWire_EastRoad", horizonRoot, new Vector3(17.5f, 0f, -4.8f), 7.5f, 0f, timberMat, steelMat);
            BuildBarbedWireLine("BarbedWire_WestRoad", horizonRoot, new Vector3(-17.5f, 0f, 5.2f), 7.5f, 0f, timberMat, steelMat);

            // 清真寺广场对称石牌坊/残垣拱门（贴合广场东西出口，不再突兀插在路中）
            if (ruinArchPrefab != null)
            {
                PlaceRuinArch("PlazaEastArchway", townRoot, ruinArchPrefab, new Vector3(11.2f, 0f, 2f), 0f, new Vector3(1.1f, 0.90f, 1.05f), brickMat);
                PlaceRuinArch("PlazaWestArchway", townRoot, ruinArchPrefab, new Vector3(-11.2f, 0f, 2f), 180f, new Vector3(1.1f, 0.90f, 1.05f), brickMat);
            }

            // 7. 战场环境道具：风格化运河古树、反坦克拒马、木质电线杆
            var propsRoot = new GameObject("BattlefieldProps").transform;
            propsRoot.SetParent(mapRoot.transform, false);
            if (hedgehogMesh != null)
            {
                Vector3[] hedgehogPositions =
                {
                    new Vector3(30.2f, 0f, -4.6f),
                    new Vector3(30.2f, 0f, 4.6f),
                    new Vector3(20.0f, 0f, -5.6f),
                    new Vector3(-21.2f, 0f, 4.8f),
                    new Vector3(-30.6f, 0f, -5.0f),
                    new Vector3(6.2f, 0f, 14.5f)
                };
                for (int i = 0; i < hedgehogPositions.Length; i++)
                {
                    PlaceHedgehog($"AntiTankHedgehog_{i + 1}", propsRoot, hedgehogMesh, hedgehogPositions[i], i * 37f, steelMat);
                }
            }

            // 沿石板路缘整齐竖立的木电线杆（避开南岸国军初始防线正面视线）
            Vector3[] polePositions =
            {
                new Vector3(-6.2f, 0f, -21.5f),
                new Vector3(-6.2f, 0f, -9.8f),
                new Vector3(6.2f, 0f, 13.5f),
                new Vector3(6.2f, 0f, 27f),
                new Vector3(18.5f, 0f, 5.6f),
                new Vector3(-18.5f, 0f, -5.6f)
            };
            for (int i = 0; i < polePositions.Length; i++)
            {
                BuildTelegraphPole($"TelegraphPole_{i + 1}", propsRoot, polePositions[i], i == 2 ? 10f : 0f, timberMat);
            }

            // 真实 2K 高模街道瓦砾碎石堆（打破呆板直路边缘，还原参考图满街碎砖瓦砾的真实战场感！）
            if (rubblePrefab != null)
            {
                (Vector3 pos, float yaw, float sc)[] rubbles =
                {
                    (new Vector3(-9.2f, 0.02f, -8.8f), 18f, 0.72f),
                    (new Vector3(9.6f, 0.02f, -9.2f), 110f, 0.78f),
                    (new Vector3(-9.8f, 0.02f, 11.4f), 205f, 0.75f),
                    (new Vector3(9.4f, 0.02f, 11.8f), 312f, 0.70f),
                    (new Vector3(-19.5f, 0.02f, -6.2f), 45f, 0.68f),
                    (new Vector3(19.8f, 0.02f, 6.4f), 162f, 0.74f),
                    (new Vector3(-28.5f, 0.02f, 7.2f), 84f, 0.80f),
                    (new Vector3(28.5f, 0.02f, -7.8f), 240f, 0.76f),
                    (new Vector3(-6.8f, 0.02f, -18.5f), 130f, 0.62f),
                    (new Vector3(7.2f, 0.02f, 22.0f), 25f, 0.68f)
                };
                for (int i = 0; i < rubbles.Length; i++)
                {
                    var rInst = Object.Instantiate(rubblePrefab, propsRoot);
                    rInst.name = $"StreetRubble_{i + 1}";
                    rInst.transform.position = rubbles[i].pos;
                    rInst.transform.rotation = Quaternion.Euler(0f, rubbles[i].yaw, 0f);
                    rInst.transform.localScale = Vector3.one * rubbles[i].sc;
                    foreach (var c in rInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    rInst.isStatic = true;
                }
            }

            // 运河沿岸与城角真实高模战损枯枝树（使用 2,004 面 dead_tree_f，对齐参考图左上角写实枯树！）
            Vector3[] canalTrees =
            {
                new Vector3(-34f, 0f, -38.5f),
                new Vector3(-12f, 0f, -38.5f),
                new Vector3(15f, 0f, -38.5f),
                new Vector3(31f, 0f, -35.5f),
                new Vector3(31f, 0f, 34.0f),
                new Vector3(-34f, 0f, 31.0f)
            };
            for (int i = 0; i < canalTrees.Length; i++)
            {
                PlaceDeadTree($"WarTornTree_{i + 1}", propsRoot, deadTreePrefab, canalTrees[i], 0.42f + (i % 3) * 0.07f, i * 53f, deadBarkMat);
            }

            // 战场低空飘浮战尘薄烟 + 远景城镇燃烧火光与滚滚黑烟柱（对齐 CoH3 参考图右上角战火硝烟氛围！）
            if (visualLibrary != null && visualLibrary.BattleSmokeMaterial != null)
            {
                CreateAmbientBattleDust("DustHaze_Center", propsRoot, new Vector3(0f, 0.7f, 2f), visualLibrary.BattleSmokeMaterial);
                CreateAmbientBattleDust("DustHaze_West", propsRoot, new Vector3(-22f, 0.7f, -2f), visualLibrary.BattleSmokeMaterial);
                CreateAmbientBattleDust("DustHaze_East", propsRoot, new Vector3(22f, 0.7f, 2f), visualLibrary.BattleSmokeMaterial);
                CreateAmbientBattleDust("DustHaze_SouthRoad", propsRoot, new Vector3(0f, 0.6f, -20f), visualLibrary.BattleSmokeMaterial);

                // 远景外围建筑燃烧火光 + 升腾黑灰战烟柱（拉近至 38..54m 战区外沿并放大烟柱体积，确保地平线火光黑烟震撼可见！）
                CreateHorizonFireAndSmoke("HorizonBurn_NE", propsRoot, new Vector3(28f, 2.2f, 40f), 1.85f, visualLibrary.BattleSmokeMaterial, true);
                CreateHorizonFireAndSmoke("HorizonBurn_N", propsRoot, new Vector3(-6f, 2.2f, 46f), 2.15f, visualLibrary.BattleSmokeMaterial, true);
                CreateHorizonFireAndSmoke("HorizonBurn_NW", propsRoot, new Vector3(-36f, 2.0f, 38f), 1.75f, visualLibrary.BattleSmokeMaterial, true);
                CreateHorizonFireAndSmoke("HorizonBurn_E", propsRoot, new Vector3(46f, 1.8f, 16f), 1.55f, visualLibrary.BattleSmokeMaterial, true);
                CreateHorizonFireAndSmoke("HorizonBurn_W", propsRoot, new Vector3(-48f, 1.8f, 12f), 1.45f, visualLibrary.BattleSmokeMaterial, false);
            }

            // 8. 纯圆形径向羽化炮击弹坑（彻底替代会漏出菱形方框的投影贴花！）
            var cratersRoot = new GameObject("BattlefieldCraters").transform;
            cratersRoot.SetParent(mapRoot.transform, false);
            if (craterMesh != null && craterDiscMat != null)
            {
                (Vector3 pos, float size, float yaw)[] craters =
                {
                    (new Vector3(-4.2f, 0.055f, 3.8f), 3.6f, 20f),
                    (new Vector3(4.6f, 0.055f, -1.2f), 3.2f, 115f),
                    (new Vector3(-20.5f, 0.055f, 1.5f), 3.0f, 48f),
                    (new Vector3(20.8f, 0.055f, -1.8f), 3.4f, 205f),
                    (new Vector3(1.8f, 0.055f, -14.8f), 2.9f, 75f),
                    (new Vector3(-1.6f, 0.055f, 16.5f), 3.3f, 260f),
                    (new Vector3(25.5f, 0.055f, 12.8f), 3.5f, 88f),
                    (new Vector3(-25.8f, 0.055f, -13.2f), 3.2f, 190f)
                };
                for (int i = 0; i < craters.Length; i++)
                {
                    var cGo = new GameObject($"ComicShellCrater_{i + 1}");
                    cGo.transform.SetParent(cratersRoot, false);
                    cGo.transform.position = craters[i].pos;
                    cGo.transform.rotation = Quaternion.Euler(0f, craters[i].yaw, 0f);
                    cGo.transform.localScale = new Vector3(craters[i].size, 1f, craters[i].size);
                    cGo.AddComponent<MeshFilter>().sharedMesh = craterMesh;
                    var mr = cGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = craterDiscMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    cGo.isStatic = true;
                }
            }

            // 9. 写实美漫可破坏方向掩体（连续沙袋胸墙 / 青砖残垣 / 军用弹药箱堆）
            var coverRoot = new GameObject("TacticalCovers").transform;
            coverRoot.SetParent(mapRoot.transform, false);

            CreateRealisticCover("CenterSandbagSouth", coverRoot, new Vector3(0f, 0f, -6.5f), new Vector3(7.2f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterSandbagNorth", coverRoot, new Vector3(0f, 0f, 10.5f), new Vector3(7.2f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterRuinWest", coverRoot, new Vector3(-8.5f, 0f, 2f), new Vector3(1.1f, 1.30f, 5.5f), new Vector2(1f, 0f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterRuinEast", coverRoot, new Vector3(8.5f, 0f, 2f), new Vector3(1.1f, 1.30f, 5.5f), new Vector2(-1f, 0f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            CreateRealisticCover("WestGateBarricadeS", coverRoot, new Vector3(-26f, 0f, -9f), new Vector3(6.2f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("WestGateBarricadeN", coverRoot, new Vector3(-26f, 0f, 6f), new Vector3(6.2f, 1.25f, 1.1f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("WestCrateStack", coverRoot, new Vector3(-20f, 0f, -2f), new Vector3(1.4f, 0.95f, 3.8f), new Vector2(-1f, 0f), CoverLevel.Light, CoverVisualKind.AmmoCrates, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            CreateRealisticCover("EastBridgeSandbagS", coverRoot, new Vector3(24f, 0f, -8.5f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("EastBridgeSandbagN", coverRoot, new Vector3(26f, 0f, 8.5f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("EastCrateCover", coverRoot, new Vector3(19f, 0f, 1f), new Vector3(1.4f, 0.95f, 4.0f), new Vector2(1f, 0f), CoverLevel.Light, CoverVisualKind.AmmoCrates, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            CreateRealisticCover("RocForwardTrench", coverRoot, new Vector3(-7f, 0f, -25.5f), new Vector3(7.0f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("RocEastAtEmplacement", coverRoot, new Vector3(10f, 0f, -25.5f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("IjaNorthBarricade", coverRoot, new Vector3(-4f, 0f, 26.5f), new Vector3(7.2f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            // 10. 三处战略据点
            var sectorsRoot = new GameObject("VictorySectors").transform;
            sectorsRoot.SetParent(mapRoot.transform, false);
            CreateCapturePoint("Sector_WestGate", sectorsRoot, "西城门街垒", new Vector3(-26f, 0f, -2f), 7.5f, steelMat, curbStoneMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_CentralPlaza", sectorsRoot, "清真寺广场", new Vector3(0f, 0f, 2f), 8.2f, steelMat, curbStoneMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_EastBridge", sectorsRoot, "东门石桥口", new Vector3(26f, 0f, 0f), 7.5f, steelMat, curbStoneMat, neutralMat, ringMesh);

            // 11. 双阵营实体后勤补给站
            var depotsRoot = new GameObject("SupplyDepots").transform;
            depotsRoot.SetParent(mapRoot.transform, false);
            CreateSupplyDepot("Depot_ROC", depotsRoot, "国军运河辎重站", Faction.Nationalist, new Vector3(0f, 0f, -35.5f), sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, rocTentMat, timberMat, supplyRocMat, ringMesh);
            CreateSupplyDepot("Depot_IJA", depotsRoot, "日军北门兵站", Faction.ImperialJapan, new Vector3(0f, 0f, 35.5f), sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, ijaTentMat, timberMat, supplyIjaMat, ringMesh);

            // 12. 烘焙 NavMeshSurface
            var navSurface = floor.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.overrideVoxelSize = true;
            navSurface.voxelSize = 0.25f;
            navSurface.BuildNavMesh();

            // 13. Cinemachine 3.x 战术相机集群 + 主相机
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 44f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 380f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = 1 << 0;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<CinemachineBrain>();

            var rigGo = new GameObject("TacticalCameraRig");
            var rig = rigGo.AddComponent<TacticalCameraRig>();
            var impulseSource = rigGo.AddComponent<CinemachineImpulseSource>();

            var pivotGo = new GameObject("CameraFocusPivot");
            pivotGo.transform.SetParent(rigGo.transform, false);
            pivotGo.transform.position = new Vector3(0f, 0f, -12f);

            var cmCamGo = new GameObject("CM_TacticalCamera");
            cmCamGo.transform.SetParent(rigGo.transform, false);
            cmCamGo.transform.position = new Vector3(0f, 24f, -33f);
            var cmCam = cmCamGo.AddComponent<CinemachineCamera>();
            cmCam.Priority = 10;
            cmCam.Lens.FieldOfView = 44f;
            cmCam.Lens.NearClipPlane = 0.3f;
            cmCam.Lens.FarClipPlane = 380f;
            cmCam.Follow = pivotGo.transform;
            cmCam.LookAt = pivotGo.transform;

            var cmFollow = cmCamGo.AddComponent<CinemachineFollow>();
            cmFollow.FollowOffset = new Vector3(0f, 24f, -21f);
            cmFollow.TrackerSettings.PositionDamping = new Vector3(0.35f, 0.35f, 0.35f);

            var cmAim = cmCamGo.AddComponent<CinemachineRotationComposer>();
            cmAim.Damping = new Vector2(0.25f, 0.25f);
            cmCamGo.AddComponent<CinemachineImpulseListener>();

            rig.Configure(pivotGo.transform, cmCam, cmFollow, impulseSource);

            // 14. EventSystem + Audio + VFX + Controller + UI Toolkit HUD
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            var audioGo = new GameObject("BattlefieldAudio");
            audioGo.AddComponent<BattlefieldAudio>();

            var vfxGo = new GameObject("BattleVfxManager");
            var vfx = vfxGo.AddComponent<BattleVfxManager>();
            var vfxSo = new SerializedObject(vfx);
            vfxSo.FindProperty("_visualLibrary").objectReferenceValue = visualLibrary;
            vfxSo.ApplyModifiedPropertiesWithoutUndo();

            var ctrlGo = new GameObject("BattlefieldController");
            var ctrl = ctrlGo.AddComponent<BattlefieldController>();
            ctrl.VisualLibrary = visualLibrary;

            var panelSettings = EnsurePanelSettings();
            var hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            var uiGo = new GameObject("TacticalHud");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var so = new SerializedObject(uiDoc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            so.FindProperty("sourceAsset").objectReferenceValue = hudUxml;
            so.ApplyModifiedPropertiesWithoutUndo();
            uiGo.AddComponent<TacticalHudController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(UnitTestArenaBuilder.ArenaScenePath, true)
            };
            AssetDatabase.SaveAssets();

            var sb = new StringBuilder();
            sb.AppendLine(prefabLog);
            sb.AppendLine($"SceneSaved={ScenePath}");
            sb.AppendLine($"NavMeshBaked={navSurface.navMeshData != null}");
            sb.AppendLine($"CourtyardBlocks=4, Covers={coverRoot.childCount}, Craters={cratersRoot.childCount}, Sectors={sectorsRoot.childCount}");
            return sb.ToString();
        }

        private enum CoverVisualKind { Sandbag, BrickRuin, AmmoCrates }

        private static Material LoadComic(string fileName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{ComicMatDir}/{fileName}");
            return mat != null ? mat : BattlefieldMaterials.GetSolidLit(fileName, BattlefieldPalette.BrickRubble);
        }

        private static void CreatePavedRoadWithCurbs(
            string name,
            Transform parent,
            Vector3 center,
            Vector3 size,
            Material cobbleMat,
            Material curbMat,
            Vector2 tiling,
            bool curbNS,
            bool curbEW)
        {
            CreatePavedStrip(name, parent, center, size, cobbleMat, tiling);

            // 切石路缘石（让街道与泥地/四合院之间拥有清晰的城市空间边界！）
            if (curbEW)
            {
                CreateVisualBox($"{name}_CurbW", parent, new Vector3(center.x - size.x * 0.5f - 0.18f, 0.08f, center.z), new Vector3(0.36f, 0.16f, size.z), Vector3.zero, curbMat);
                CreateVisualBox($"{name}_CurbE", parent, new Vector3(center.x + size.x * 0.5f + 0.18f, 0.08f, center.z), new Vector3(0.36f, 0.16f, size.z), Vector3.zero, curbMat);
            }
            if (curbNS)
            {
                CreateVisualBox($"{name}_CurbN", parent, new Vector3(center.x, 0.08f, center.z + size.z * 0.5f + 0.18f), new Vector3(size.x, 0.16f, 0.36f), Vector3.zero, curbMat);
                CreateVisualBox($"{name}_CurbS", parent, new Vector3(center.x, 0.08f, center.z - size.z * 0.5f - 0.18f), new Vector3(size.x, 0.16f, 0.36f), Vector3.zero, curbMat);
            }
        }

        private static void CreatePavedStrip(string name, Transform parent, Vector3 localPos, Vector3 scale, Material baseMat, Vector2 tiling)
        {
            var matCopyPath = $"{ComicMatDir}/Inst_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matCopyPath);
            if (mat == null)
            {
                mat = new Material(baseMat);
                AssetDatabase.CreateAsset(mat, matCopyPath);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(baseMat);
            }
            mat.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(mat);
            CreateVisualBox(name, parent, localPos, scale, Vector3.zero, mat);
        }

        /// <summary>
        /// 规整的鲁南台儿庄连片四合院街区（主屋+耳房+围院青砖墙+青石院坪+庭院古树），
        /// 取代泥地里零散孤立的方盒子，带来真正的历史古镇街区秩序。
        /// </summary>
        private static void BuildCourtyardCompound(
            string name,
            Transform parent,
            Vector3 center,
            Vector3 footprint,
            bool warDamaged,
            Material plasterWallMat,
            Material brickMat,
            Material roofMat,
            Material timberMat,
            Material stoneMat,
            Material windowMat,
            Material cobbleMat,
            Material deadBarkMat,
            Material awningMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = center;
            root.isStatic = true;

            // 1. 院内青石地坪（略高于周围黄土，干净规整）
            CreatePavedStrip($"{name}_YardPaving", root.transform, new Vector3(0f, 0.025f, 0f), new Vector3(footprint.x, 0.05f, footprint.z), cobbleMat, new Vector2(3.5f, 3.2f));

            // 2. 四合院北向主屋（双层商铺/大厅，坐落院落内侧）
            float zDir = center.z < 0f ? -1f : 1f;
            float xDir = center.x < 0f ? -1f : 1f;
            BuildComicChineseHouse($"{name}_MainHall", root.transform,
                new Vector3(0f, 0f, zDir * 2.6f),
                new Vector3(10.6f, 4.5f, 6.2f),
                0f, plasterWallMat, brickMat, roofMat, timberMat, stoneMat, windowMat, awningMat, warDamaged, !warDamaged);

            // 3. 侧厢耳房（垂直围合院角，构成真正的中式合院空间！）
            BuildComicChineseHouse($"{name}_SideWing", root.transform,
                new Vector3(xDir * 4.2f, 0f, -zDir * 3.0f),
                new Vector3(5.0f, 3.3f, 5.2f),
                0f, plasterWallMat, brickMat, roofMat, timberMat, stoneMat, windowMat, awningMat, false, false);

            // 4. 青砖围院低墙 + 青瓦压顶（围合院落边界，消除房屋孤零零漂浮在泥地里的错乱感）
            float wallZ = -zDir * (footprint.z * 0.5f - 0.35f);
            float wallX = -xDir * (footprint.x * 0.5f - 0.35f);

            // 临街院墙（带中式门楼开口）
            BuildYardWallSegment($"{name}_WallStreet", root.transform, new Vector3(-xDir * 2.4f, 0f, wallZ), new Vector3(6.6f, 2.1f, 0.45f), brickMat, roofMat);
            // 临主干道侧院墙
            BuildYardWallSegment($"{name}_WallMainRoad", root.transform, new Vector3(wallX, 0f, -zDir * 0.6f), new Vector3(0.45f, 2.1f, 8.2f), brickMat, roofMat);

            // 院门朱木牌楼小顶
            CreateVisualBox($"{name}_GatePillarL", root.transform, new Vector3(xDir * 1.1f, 1.4f, wallZ), new Vector3(0.32f, 2.8f, 0.32f), Vector3.zero, timberMat);
            CreateVisualBox($"{name}_GatePillarR", root.transform, new Vector3(xDir * 3.1f, 1.4f, wallZ), new Vector3(0.32f, 2.8f, 0.32f), Vector3.zero, timberMat);
            CreateVisualBox($"{name}_GateRoof", root.transform, new Vector3(xDir * 2.1f, 2.95f, wallZ), new Vector3(2.8f, 0.24f, 1.35f), Vector3.zero, roofMat);

            // 5. 院中一株战损枯枝树（还原 1938 早春与参考图真实战场气质！）
            BuildWarTornTree($"{name}_CourtyardTree", root.transform, new Vector3(-xDir * 3.2f, 0f, -zDir * 2.6f), 0.85f, center.x * 9f, !warDamaged, deadBarkMat);
        }

        private static void BuildYardWallSegment(string name, Transform parent, Vector3 localPos, Vector3 size, Material brickMat, Material roofMat)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = new Vector3(localPos.x, size.y * 0.5f, localPos.z);
            wall.transform.localScale = size;
            wall.GetComponent<MeshRenderer>().sharedMaterial = brickMat;
            wall.isStatic = true;
            var mod = wall.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;

            // 青瓦小檐压顶
            CreateVisualBox($"{name}_Cap", parent, new Vector3(localPos.x, size.y + 0.12f, localPos.z), new Vector3(size.x + 0.25f, 0.22f, size.z + 0.25f), Vector3.zero, roofMat);
        }

        private static void BuildComicChineseHouse(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 size,
            float yawDeg,
            Material plasterWallMat,
            Material brickMat,
            Material roofMat,
            Material timberMat,
            Material stoneMat,
            Material windowMat,
            Material awningMat,
            bool warDamaged,
            bool addShopCanopy)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localEulerAngles = new Vector3(0f, yawDeg, 0f);
            root.isStatic = true;

            // 主体墙面：采用鲁南经典灰白抹面墙 + 下部青砖勒脚（告别全黑全灰单调盒子！）
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "HouseWallBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            body.transform.localScale = size;
            body.GetComponent<MeshRenderer>().sharedMaterial = plasterWallMat;
            body.isStatic = true;
            var mod = body.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;

            // 切石台基 + 实体 3D 青砖下墙勒脚（彻底杜绝 Cube 四面 UV 翻转，并增加真实立体凸起层次！）+ 朱褐木柱
            CreateVisualBox("StonePlinth", root.transform, new Vector3(0f, 0.24f, 0f), new Vector3(size.x + 0.36f, 0.48f, size.z + 0.36f), Vector3.zero, stoneMat);
            float wainscotH = size.y * 0.34f;
            CreateVisualBox("BrickWainscot3D", root.transform, new Vector3(0f, wainscotH * 0.5f + 0.20f, 0f), new Vector3(size.x + 0.10f, wainscotH, size.z + 0.10f), Vector3.zero, brickMat);
            CreateVisualBox("TimberBeamTop", root.transform, new Vector3(0f, size.y - 0.18f, 0f), new Vector3(size.x + 0.68f, 0.28f, size.z + 0.68f), Vector3.zero, timberMat);
            // 四角朱褐木立柱（勾勒鲜明美漫建筑骨架）
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    CreateVisualBox($"CornerPillar_{sx}_{sz}", root.transform,
                        new Vector3(sx * (size.x * 0.5f - 0.05f), size.y * 0.5f, sz * (size.z * 0.5f - 0.05f)),
                        new Vector3(0.28f, size.y, 0.28f), Vector3.zero, timberMat);
                }
            }

            // 南北立面朱木格窗与门洞
            int winCount = Mathf.Max(2, Mathf.RoundToInt(size.x / 3.1f));
            for (int side = -1; side <= 1; side += 2)
            {
                float zFace = side * (size.z * 0.5f + 0.03f);
                CreateVisualBox($"DoorFrame_{side}", root.transform, new Vector3(0f, 1.32f, zFace), new Vector3(1.58f, 2.30f, 0.14f), Vector3.zero, timberMat);
                CreateVisualBox($"DoorRecess_{side}", root.transform, new Vector3(0f, 1.24f, zFace + side * 0.03f), new Vector3(1.24f, 2.06f, 0.12f), Vector3.zero, windowMat);

                for (int w = 0; w < winCount; w++)
                {
                    float xOff = Mathf.Lerp(-size.x * 0.35f, size.x * 0.35f, winCount == 1 ? 0.5f : w / (float)(winCount - 1));
                    if (Mathf.Abs(xOff) < 1.35f) continue;
                    CreateVisualBox($"WinFrame_{side}_{w}", root.transform, new Vector3(xOff, 2.30f, zFace), new Vector3(1.28f, 1.26f, 0.14f), Vector3.zero, timberMat);
                    CreateVisualBox($"WinPane_{side}_{w}", root.transform, new Vector3(xOff, 2.30f, zFace + side * 0.03f), new Vector3(1.00f, 0.98f, 0.12f), Vector3.zero, windowMat);
                    CreateVisualBox($"WinLatticeV_{side}_{w}", root.transform, new Vector3(xOff, 2.30f, zFace + side * 0.06f), new Vector3(0.08f, 1.00f, 0.08f), Vector3.zero, timberMat);
                    CreateVisualBox($"WinLatticeH_{side}_{w}", root.transform, new Vector3(xOff, 2.30f, zFace + side * 0.06f), new Vector3(1.00f, 0.08f, 0.08f), Vector3.zero, timberMat);
                }
            }

            // 临街商铺旧帆布遮阳棚与木匾（呼应参考图街景层次感！）
            if (addShopCanopy)
            {
                float canopySide = localPos.z <= 0f ? 1f : -1f;
                CreateVisualBox("ShopCanopy", root.transform, new Vector3(0f, 2.62f, canopySide * (size.z * 0.5f + 0.68f)), new Vector3(size.x * 0.72f, 0.14f, 1.38f), new Vector3(canopySide * 20f, 0f, 0f), awningMat);
                CreateVisualBox("ShopSignboard", root.transform, new Vector3(0f, 3.35f, canopySide * (size.z * 0.5f + 0.12f)), new Vector3(2.8f, 0.52f, 0.12f), Vector3.zero, timberMat);
            }

            // 东西两侧硬山山墙（严格贴合屋坡下沿，绝不穿出屋瓦！）
            for (int side = -1; side <= 1; side += 2)
            {
                float xFace = side * (size.x * 0.5f - 0.10f);
                CreateVisualBox($"Gable_{side}", root.transform, new Vector3(xFace, size.y + 0.42f, 0f), new Vector3(0.24f, 0.84f, size.z * 0.46f), Vector3.zero, brickMat);
            }

            // 写实青灰瓦人字坡顶（南坡 -26° 向南落水、北坡 +26° 向北落水，彻底杜绝倒 V 屋顶！）
            float halfW = size.z * 0.36f;
            CreateVisualBox("RoofSlopeS", root.transform,
                new Vector3(0f, size.y + 0.88f, -halfW * 0.72f),
                new Vector3(size.x + 1.15f, 0.28f, size.z * 0.65f),
                new Vector3(-26f, 0f, 0f),
                roofMat);

            if (!warDamaged)
            {
                CreateVisualBox("RoofSlopeN", root.transform,
                    new Vector3(0f, size.y + 0.88f, halfW * 0.72f),
                    new Vector3(size.x + 1.15f, 0.28f, size.z * 0.65f),
                    new Vector3(26f, 0f, 0f),
                    roofMat);
                CreateVisualBox("RoofRidge", root.transform,
                    new Vector3(0f, size.y + 1.54f, 0f),
                    new Vector3(size.x + 1.25f, 0.32f, 0.42f),
                    Vector3.zero,
                    stoneMat);
                // 脊端翘吻装饰
                CreateVisualBox("RidgeFinialL", root.transform, new Vector3(-(size.x * 0.5f + 0.52f), size.y + 1.78f, 0f), new Vector3(0.30f, 0.45f, 0.44f), Vector3.zero, stoneMat);
                CreateVisualBox("RidgeFinialR", root.transform, new Vector3(size.x * 0.5f + 0.52f, size.y + 1.78f, 0f), new Vector3(0.30f, 0.45f, 0.44f), Vector3.zero, stoneMat);
            }
            else
            {
                CreateVisualBox("BrokenBeam1", root.transform, new Vector3(-size.x * 0.24f, size.y + 0.52f, halfW * 0.42f), new Vector3(0.24f, 0.24f, size.z * 0.56f), new Vector3(-22f, 9f, 0f), timberMat);
                CreateVisualBox("BrokenBeam2", root.transform, new Vector3(size.x * 0.18f, size.y + 0.46f, halfW * 0.48f), new Vector3(0.24f, 0.24f, size.z * 0.50f), new Vector3(-14f, -12f, 0f), timberMat);
                CreateVisualBox("RubblePile", root.transform, new Vector3(size.x * 0.20f, 0.30f, size.z * 0.56f), new Vector3(2.2f, 0.60f, 1.4f), new Vector3(0f, 18f, 0f), brickMat);
            }
        }

        private static void PlaceDeadTree(string name, Transform parent, GameObject deadTreePrefab, Vector3 localPos, float scale, float yawDeg, Material barkMat)
        {
            if (deadTreePrefab != null)
            {
                var inst = Object.Instantiate(deadTreePrefab, parent);
                inst.name = name;
                inst.transform.localPosition = localPos;
                inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                inst.transform.localScale = Vector3.one * scale;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = barkMat;
                inst.isStatic = true;
                return;
            }
            BuildWarTornTree(name, parent, localPos, scale * 2f, yawDeg, true, barkMat);
        }

        private static void PlaceRealisticHouse(string name, Transform parent, GameObject prefab, Vector3 pos, float yawDeg, float scale, Material overrideMat)
        {
            var inst = Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * scale;
            if (overrideMat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = overrideMat;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var box = inst.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2.5f, 0f);
            box.size = new Vector3(9.5f, 5.0f, 7.5f);
            var mod = inst.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;
            inst.isStatic = true;
        }

        private static void CreateAmbientBattleDust(string name, Transform parent, Vector3 pos, Material smokeMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startColor = new Color(0.84f, 0.79f, 0.70f, 0.14f);
            main.maxParticles = 18;
            var emission = ps.emission;
            emission.rateOverTime = 2.0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 1.2f, 10f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            vel.y = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
            vel.z = new ParticleSystem.MinMaxCurve(0.0f, 0.2f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.80f, 0.72f), 0f), new GradientColorKey(new Color(0.80f, 0.76f, 0.68f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.16f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = smokeMat;
        }

        private static void CreateHorizonFireAndSmoke(string name, Transform parent, Vector3 pos, float scale, Material smokeMat, bool withFlameCore)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            // 1. 滚滚升腾的深灰/暖褐战场浓烟柱（预热播放，远看如同《英雄连3》燃烧街区背景！）
            var smokeGo = new GameObject("SmokeColumn");
            smokeGo.transform.SetParent(root.transform, false);
            var ps = smokeGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f * scale, 5.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(5.5f * scale, 11.5f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 48;
            main.gravityModifier = -0.025f;
            var em = ps.emission;
            em.rateOverTime = 6.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 2.8f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.6f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(1f, 2.25f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.14f, 0.13f, 0.12f), 0f), new GradientColorKey(new Color(0.28f, 0.26f, 0.24f), 0.55f), new GradientColorKey(new Color(0.55f, 0.51f, 0.46f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.86f, 0.15f), new GradientAlphaKey(0.68f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = smokeGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = smokeMat;

            // 2. 燃烧屋顶炽热橙红火光团（对标参考图右上角废墟燃烧火光！）
            if (withFlameCore)
            {
                var fireGo = new GameObject("BurningFlameCore");
                fireGo.transform.SetParent(root.transform, false);
                var fps = fireGo.AddComponent<ParticleSystem>();
                var fmain = fps.main;
                fmain.loop = true;
                fmain.prewarm = true;
                fmain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                fmain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * scale, 3.6f * scale);
                fmain.startSize = new ParticleSystem.MinMaxCurve(2.6f * scale, 5.2f * scale);
                fmain.maxParticles = 18;
                var fem = fps.emission;
                fem.rateOverTime = 7.5f;
                var fshape = fps.shape;
                fshape.shapeType = ParticleSystemShapeType.Sphere;
                fshape.radius = 2.4f * scale;
                var fcol = fps.colorOverLifetime;
                fcol.enabled = true;
                var fgrad = new Gradient();
                fgrad.SetKeys(
                    new[] { new GradientColorKey(new Color(1.0f, 0.82f, 0.32f), 0f), new GradientColorKey(new Color(0.98f, 0.38f, 0.08f), 0.5f), new GradientColorKey(new Color(0.24f, 0.14f, 0.10f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
                fcol.color = fgrad;
                var fpr = fireGo.GetComponent<ParticleSystemRenderer>();
                fpr.sharedMaterial = smokeMat;
            }
        }

        private static void BuildBarbedWireLine(string name, Transform parent, Vector3 center, float length, float yawDeg, Material woodMat, Material metalMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = center;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.isStatic = true;
            int posts = Mathf.Max(3, Mathf.RoundToInt(length / 1.5f));
            for (int i = 0; i < posts; i++)
            {
                float x = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)(posts - 1));
                CreateVisualCylinder($"WirePostA_{i}", root.transform, new Vector3(x, 0.52f, 0f), new Vector3(0.06f, 0.65f, 0.06f), woodMat).transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
                CreateVisualCylinder($"WirePostB_{i}", root.transform, new Vector3(x, 0.52f, 0f), new Vector3(0.06f, 0.65f, 0.06f), woodMat).transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            }
            for (int w = 0; w < 3; w++)
            {
                CreateVisualBox($"WireStrand_{w}", root.transform, new Vector3(0f, 0.28f + w * 0.24f, (w - 1) * 0.14f), new Vector3(length, 0.025f, 0.025f), Vector3.zero, metalMat);
            }
        }

        private static void BuildWarTornTree(string name, Transform parent, Vector3 localPos, float scale, float yawDeg, bool variantA, Material barkMat)
        {
            var meshPath = variantA ? TaierzhuangHistoricalMeshAuthor.WarTornTreeAMeshPath : TaierzhuangHistoricalMeshAuthor.WarTornTreeBMeshPath;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.transform.localScale = Vector3.one * scale;
            root.isStatic = true;
            if (mesh != null)
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = barkMat;
            }
        }

        private static void PlaceRuinArch(string name, Transform parent, GameObject prefab, Vector3 pos, float yaw, Vector3 scale, Material brickMat)
        {
            var inst = Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = scale;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = brickMat;
            inst.isStatic = true;
        }

        private static void PlaceHedgehog(string name, Transform parent, Mesh mesh, Vector3 pos, float yaw, Material steelMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * 0.85f;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = steelMat;
            go.isStatic = true;
        }

        private static void BuildTelegraphPole(string name, Transform parent, Vector3 pos, float leanDeg, Material timberMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(leanDeg, 0f, leanDeg * 0.5f);
            root.isStatic = true;
            CreateVisualCylinder("Pole", root.transform, new Vector3(0f, 3.6f, 0f), new Vector3(0.20f, 3.6f, 0.20f), timberMat);
            CreateVisualBox("CrossbarTop", root.transform, new Vector3(0f, 6.6f, 0f), new Vector3(1.85f, 0.14f, 0.14f), Vector3.zero, timberMat);
            CreateVisualBox("CrossbarLow", root.transform, new Vector3(0f, 5.9f, 0f), new Vector3(1.55f, 0.12f, 0.12f), Vector3.zero, timberMat);
        }

        private static void CreateRealisticCover(
            string name,
            Transform parent,
            Vector3 pos,
            Vector3 size,
            Vector2 forwardNormal,
            CoverLevel level,
            CoverVisualKind kind,
            GameObject sandbagPrefab,
            GameObject ruinWallPrefab,
            GameObject ammoCratePrefab,
            Material sandbagMat,
            Material brickMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, 0f, pos.z);

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, size.y * 0.5f, 0f);
            obs.size = size;
            obs.carving = true;
            obs.carveOnlyStationary = true;

            var cover = root.AddComponent<CoverWallView>();
            cover.CoverLabel = kind == CoverVisualKind.Sandbag ? "沙袋街垒重掩体"
                : (kind == CoverVisualKind.BrickRuin ? "青砖残垣重掩体" : "军用弹药箱轻掩体");
            cover.CoverLevel = level;
            cover.HalfExtents = new Vector2(size.x * 0.5f, size.z * 0.5f);
            cover.ForwardNormal = forwardNormal;
            cover.MaxIntegrity = level >= CoverLevel.Heavy ? 180f : 90f;
            cover.DestroyedRubbleMaterial = brickMat;

            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z;

            if (kind == CoverVisualKind.Sandbag && sandbagPrefab != null)
            {
                int segments = Mathf.Max(3, Mathf.RoundToInt(length / 1.55f));
                for (int i = 0; i < segments; i++)
                {
                    float offset = Mathf.Lerp(-length * 0.38f, length * 0.38f, segments == 1 ? 0.5f : i / (float)(segments - 1));
                    var segHolder = new GameObject($"SandbagCluster_{i + 1}");
                    segHolder.transform.SetParent(root.transform, false);
                    segHolder.transform.localPosition = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
                    segHolder.transform.localRotation = Quaternion.Euler(0f, (alongX ? 0f : 90f) + (i % 2 == 0 ? 4f : 176f), 0f);

                    var bag = Object.Instantiate(sandbagPrefab, segHolder.transform);
                    Vector3 bagScale = new Vector3(0.76f, 1.40f, 0.48f);
                    bag.transform.localScale = bagScale;
                    bag.transform.localPosition = new Vector3(-1.08f * bagScale.x, 0.01f, -0.10f * bagScale.z);
                    foreach (var c in bag.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    if (sandbagMat != null)
                    {
                        foreach (var r in bag.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = sandbagMat;
                    }
                }
            }
            else if (kind == CoverVisualKind.BrickRuin && ruinWallPrefab != null)
            {
                var wallHolder = new GameObject("RuinWallVisual");
                wallHolder.transform.SetParent(root.transform, false);
                wallHolder.transform.localRotation = Quaternion.Euler(0f, alongX ? 90f : 0f, 0f);

                var wall = Object.Instantiate(ruinWallPrefab, wallHolder.transform);
                wall.transform.localPosition = Vector3.zero;
                wall.transform.localScale = new Vector3(2.2f, 0.30f, length / 5.0f);
                foreach (var c in wall.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in wall.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = brickMat;
            }
            else if (kind == CoverVisualKind.AmmoCrates && ammoCratePrefab != null)
            {
                int stacks = Mathf.Max(2, Mathf.RoundToInt(length / 1.35f));
                for (int i = 0; i < stacks; i++)
                {
                    float offset = Mathf.Lerp(-length * 0.35f, length * 0.35f, stacks == 1 ? 0.5f : i / (float)(stacks - 1));
                    for (int tier = 0; tier < 2; tier++)
                    {
                        var crate = Object.Instantiate(ammoCratePrefab, root.transform);
                        crate.name = $"CoverCrate_{i}_{tier}";
                        Vector3 posLocal = alongX
                            ? new Vector3(offset + (tier * 0.12f), tier * 0.42f, tier * 0.06f)
                            : new Vector3(tier * 0.08f, tier * 0.42f, offset + (tier * 0.12f));
                        crate.transform.localPosition = posLocal;
                        crate.transform.localRotation = Quaternion.Euler(0f, (alongX ? 90f : 0f) + (i * 11f - tier * 15f), 0f);
                        crate.transform.localScale = Vector3.one * (tier == 0 ? 1.15f : 0.96f);
                        foreach (var c in crate.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    }
                }
            }
        }

        private static void CreateCapturePoint(string name, Transform parent, string sectorName, Vector3 pos, float radius, Material poleMat, Material stoneMat, Material neutralMat, Mesh ringMesh)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var cp = root.AddComponent<CapturePointView>();
            cp.SectorName = sectorName;
            cp.CaptureRadius = radius;
            cp.InitialOwner = Faction.Neutral;

            CreateVisualBox("PlinthBase", root.transform, new Vector3(0f, 0.18f, 0f), new Vector3(1.4f, 0.36f, 1.4f), Vector3.zero, stoneMat);
            CreateVisualBox("PlinthTop", root.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.95f, 0.18f, 0.95f), Vector3.zero, stoneMat);
            CreateVisualCylinder("Pole", root.transform, new Vector3(0f, 3.1f, 0f), new Vector3(0.11f, 3.1f, 0.11f), poleMat);

            var flag = CreateVisualBox("SectorFlag", root.transform, new Vector3(0.95f, 2.2f, 0f), new Vector3(1.85f, 1.05f, 0.06f), Vector3.zero, neutralMat);
            flag.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            CreateHollowRingObject("SectorRing", root.transform, new Vector3(0f, 0.075f, 0f), radius * 2f, ringMesh, neutralMat);
        }

        private static void CreateSupplyDepot(
            string name, Transform parent, string depotName, Faction faction, Vector3 pos,
            GameObject sandbagPrefab, GameObject ammoCratePrefab, Material sandbagMat, Material tentCanvasMat, Material timberMat, Material ringMat, Mesh ringMesh)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var depot = root.AddComponent<SupplyDepotView>();
            depot.DepotName = depotName;
            depot.Faction = faction;
            depot.SupplyRadius = TacticalConstants.SupplyAuraRadius;

            float sideX = faction == Faction.Nationalist ? -6.8f : 6.8f;
            var campAnchor = new GameObject("DepotCamp").transform;
            campAnchor.SetParent(root.transform, false);
            campAnchor.localPosition = new Vector3(sideX, 0f, 0f);

            // 写实人字顶军用帆布指挥帐篷（正确向外下倾的人字坡顶 + 四角木柱 + 开口）
            CreateVisualBox("TentWallBack", campAnchor, new Vector3(0f, 0.85f, -1.75f), new Vector3(3.6f, 1.7f, 0.14f), Vector3.zero, tentCanvasMat);
            CreateVisualBox("TentWallL", campAnchor, new Vector3(-1.75f, 0.85f, -0.5f), new Vector3(0.14f, 1.7f, 2.6f), Vector3.zero, tentCanvasMat);
            CreateVisualBox("TentWallR", campAnchor, new Vector3(1.75f, 0.85f, -0.5f), new Vector3(0.14f, 1.7f, 2.6f), Vector3.zero, tentCanvasMat);
            CreateVisualBox("TentRoofS", campAnchor, new Vector3(0f, 2.02f, -1.24f), new Vector3(4.1f, 0.14f, 1.80f), new Vector3(-28f, 0f, 0f), tentCanvasMat);
            CreateVisualBox("TentRoofN", campAnchor, new Vector3(0f, 2.02f, 0.24f), new Vector3(4.1f, 0.14f, 1.80f), new Vector3(28f, 0f, 0f), tentCanvasMat);
            CreateVisualBox("TentRidgeBeam", campAnchor, new Vector3(0f, 2.46f, -0.5f), new Vector3(4.2f, 0.12f, 0.12f), Vector3.zero, timberMat);
            CreateVisualCylinder("TentPoleFL", campAnchor, new Vector3(-1.82f, 0.85f, 0.82f), new Vector3(0.10f, 0.85f, 0.10f), timberMat);
            CreateVisualCylinder("TentPoleFR", campAnchor, new Vector3(1.82f, 0.85f, 0.82f), new Vector3(0.10f, 0.85f, 0.10f), timberMat);

            if (ammoCratePrefab != null)
            {
                Vector3[] cratePositions =
                {
                    new Vector3(-1.8f, 0f, 1.4f), new Vector3(-0.9f, 0f, 1.8f), new Vector3(-1.5f, 0.42f, 1.55f),
                    new Vector3(1.8f, 0f, 1.3f), new Vector3(1.1f, 0f, 1.85f), new Vector3(1.5f, 0.42f, 1.5f)
                };
                for (int i = 0; i < cratePositions.Length; i++)
                {
                    var crate = Object.Instantiate(ammoCratePrefab, campAnchor);
                    crate.name = $"DepotAmmoCrate_{i + 1}";
                    crate.transform.localPosition = cratePositions[i];
                    crate.transform.localRotation = Quaternion.Euler(0f, i * 24f - 18f, 0f);
                    crate.transform.localScale = Vector3.one * 1.25f;
                    foreach (var c in crate.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                }
            }

            if (sandbagPrefab != null)
            {
                var bag = Object.Instantiate(sandbagPrefab, campAnchor);
                bag.name = "DepotSandbags";
                Vector3 s = new Vector3(0.95f, 1.35f, 0.46f);
                bag.transform.localScale = s;
                bag.transform.localPosition = new Vector3(-1.08f * s.x, 0.01f, 2.55f);
                foreach (var c in bag.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in bag.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = sandbagMat;
            }

            CreateHollowRingObject("SupplyRing", root.transform, new Vector3(0f, 0.07f, 0f), depot.SupplyRadius * 2f, ringMesh, ringMat);
        }

        private static Mesh ExtractSubMesh(string fbxPath, string meshName)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (a is Mesh m && m.name.ToLowerInvariant().Contains("hedgehog")) return m;
            }
            return null;
        }

        private static PanelSettings EnsurePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme != null) settings.themeStyleSheet = theme;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static Material SaveSolidUnlitMat(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpUnlitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveProceduralSkyboxMat(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var skyShader = Shader.Find("Skybox/Procedural");
            if (mat == null)
            {
                mat = new Material(skyShader != null ? skyShader : BattlefieldMaterials.GetUrpUnlitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_SkyTint")) mat.SetColor("_SkyTint", new Color(0.80f, 0.78f, 0.75f, 1f));
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", new Color(0.78f, 0.72f, 0.62f, 1f));
            if (mat.HasProperty("_AtmosphereThickness")) mat.SetFloat("_AtmosphereThickness", 0.78f);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1.18f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateStaticBox(string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool isObstacle)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            if (isObstacle && name != "BattlefieldGround")
            {
                var mod = go.AddComponent<NavMeshModifier>();
                mod.overrideArea = true;
                mod.area = 1;
            }
            return go;
        }

        private static Mesh EnsureRingMeshAsset()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RingMeshPath);
            if (mesh != null) return mesh;
            mesh = BattlefieldMaterials.BuildHollowRingMesh(0.92f, 56);
            AssetDatabase.CreateAsset(mesh, RingMeshPath);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        private static GameObject CreateVisualBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static GameObject CreateVisualCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static GameObject CreateVisualSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static GameObject CreateHollowRingObject(string name, Transform parent, Vector3 localPos, float diameter, Mesh ringMesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(diameter, 1f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }
    }
}
