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
    /// 一键构建并烘焙 1938 台儿庄（运河古城巷战）写实垂直切片场景：
    /// 2K 历史考据 PBR 材质（弹孔青砖/青瓦/石板街/黄土焦泥/粗麻沙袋）、写实 3D 沙袋掩体、断壁残垣、
    /// 战损古民居、传统中式石桥、反坦克拒马、12 处 URP 法线弹坑贴花、实体弹药箱补给站、
    /// 52 骨骼写实步兵与三色迷彩九五式轻坦资产库、NavMeshSurface 烘焙与 ACES 电影级后处理。
    /// </summary>
    public static class TaierzhuangSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/BattlefieldSandbox.unity";
        private const string VolumeProfilePath = "Assets/_Project/Settings/BattlefieldVolumeProfile.asset";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string PbrMatDir = "Assets/_Project/Art/Materials/PBR";
        private const string TexDir = "Assets/_Project/Art/Textures";
        private const string ModelDir = "Assets/_Project/Art/Models";
        private const string RingMeshPath = "Assets/_Project/Art/Models/Mesh_TacticalRing.asset";
        private const string PanelSettingsPath = "Assets/_Project/UI/TacticalPanelSettings.asset";
        private const string ThemePath = "Assets/_Project/UI/TacticalTheme.tss";
        private const string HudUxmlPath = "Assets/_Project/UI/TacticalHud.uxml";

        private const string SandbagModelPath = "Assets/Bags - Props for Interior/Bags - Props for Interior/models/prefab/bags_1.prefab";
        private const string RuinWallModelPath = "Assets/EmbersStorm – Mediterranean Ruins Building Kit/Prefabs/Walls/Ruins_BrokenWall_A.prefab";
        private const string RuinArchModelPath = "Assets/EmbersStorm – Mediterranean Ruins Building Kit/Prefabs/Walls/Ruins_Arch_A.prefab";
        private const string DestroyedHousePath = "Assets/World War 1 Pack/Prefabs/Destroyed_House_V1.prefab";
        private const string ChineseBridgePath = "Assets/Erbeilo3D Built_in RP/3D Model/Bridge/Model/Bridge.fbx";
        private const string DefensivePropsFbxPath = "Assets/Defensive_props/models/Defensive_props.fbx";

        [MenuItem("W/Rebuild Taierzhuang M1 Scene")]
        public static void RebuildMenu()
        {
            Debug.Log(BuildAndBakeScene());
        }

        public static string BuildAndBakeScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(ModelDir);

            // 0. 构建/刷新所有 1938 写实 3D 预制体与 BattlefieldVisualLibrary
            var visualLibrary = TaierzhuangPrefabBuilder.BuildAllPrefabsAndLibrary(out string prefabLog);

            // 生成并持久化空心战术圆环 Mesh
            var ringMesh = EnsureRingMeshAsset();

            // 1. 加载 2K PBR 写实材质（含法线/粗糙度/AO）
            var groundMat = LoadPbrOrFallback("PBR_BattlefieldMud.mat", "Mat_GroundEarth", BattlefieldPalette.TrenchEarth, BattlefieldPalette.GunsmokeShadow, 0, 22f, 0.14f);
            var roadMat = LoadPbrOrFallback("PBR_TaierzhuangCobble.mat", "Mat_CobbleRoad", BattlefieldPalette.CobbleRoad, BattlefieldPalette.BrickRubble, 2, 16f, 0.22f);
            var brickMat = LoadPbrOrFallback("PBR_TaierzhuangBrick.mat", "Mat_BrickWall", BattlefieldPalette.BrickRubble, BattlefieldPalette.CobbleRoad, 1, 2.2f, 0.16f);
            var roofMat = LoadPbrOrFallback("PBR_ChineseRoofTile.mat", "Mat_TileRoof", BattlefieldPalette.TileRoof, BattlefieldPalette.GunsmokeShadow, 1, 2.2f, 0.24f);
            var sandbagMat = LoadPbrOrFallback("PBR_BurlapSandbag.mat", "Mat_Sandbag", BattlefieldPalette.SandbagTan, BattlefieldPalette.TrenchEarth, 3, 2.0f, 0.10f);
            var rocTentMat = LoadPbrOrFallback("PBR_RocUniformOlive.mat", "Mat_RocTent", BattlefieldPalette.NationalistOlive, BattlefieldPalette.TrenchEarth, 0, 1.8f, 0.12f);
            var ijaTentMat = LoadPbrOrFallback("PBR_IjaUniformKhaki.mat", "Mat_IjaTent", BattlefieldPalette.ImperialKhaki, BattlefieldPalette.TrenchEarth, 0, 1.8f, 0.12f);
            var timberMat = LoadPbrOrFallback("PBR_RifleWood.mat", "Mat_Timber", BattlefieldPalette.TimberWood, BattlefieldPalette.GunsmokeShadow, 0, 1f, 0.24f);
            var steelMat = LoadPbrOrFallback("PBR_GunMetal.mat", "Mat_FlagPole", BattlefieldPalette.GunsmokeShadow, BattlefieldPalette.GunsmokeShadow, 0, 1f, 0.45f);
            var craterDecalMat = AssetDatabase.LoadAssetAtPath<Material>($"{PbrMatDir}/PBR_ShellCraterDecal.mat");

            var canalMat = SaveTexturedLitMat("Mat_CanalWater", new Color(0.18f, 0.27f, 0.29f, 1f), new Color(0.28f, 0.38f, 0.40f, 1f), 4, 18f, 0.78f);
            var darkWindowMat = SaveSolidLitMat("Mat_DarkWindow", new Color(0.09f, 0.10f, 0.11f, 1f), 0.35f, 0.05f);
            var plasterTrimMat = SaveSolidLitMat("Mat_WeatheredStone", new Color(0.46f, 0.44f, 0.40f, 1f), 0.14f, 0.02f);
            var supplyRocMat = SaveSolidUnlitMat("Mat_SupplyRocRing", BattlefieldPalette.SupplyCyan);
            var supplyIjaMat = SaveSolidUnlitMat("Mat_SupplyIjaRing", BattlefieldPalette.TracerAccent);
            var neutralMat = SaveSolidUnlitMat("Mat_SectorNeutral", BattlefieldPalette.NeutralBanner);
            var skyboxMat = SaveProceduralSkyboxMat("Mat_TaierzhuangSky");

            // 加载写实场景模型资源
            var sandbagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SandbagModelPath);
            var ruinWallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RuinWallModelPath);
            var ruinArchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RuinArchModelPath);
            var destroyedHousePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DestroyedHousePath);
            var chineseBridgeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ChineseBridgePath);
            var hedgehogMesh = ExtractSubMesh(DefensivePropsFbxPath, "Antitank_hedgehog");

            // 2. 配置 PC 最高画质
            var qualityNames = QualitySettings.names;
            int pcIdx = System.Array.IndexOf(qualityNames, "PC");
            if (pcIdx < 0) pcIdx = qualityNames.Length - 1;
            QualitySettings.SetQualityLevel(pcIdx, true);

            // 3. 创建新场景并设定 1938 春末华北尘雾光影氛围（参考 CoH3 "Pretty & Gritty" 与 Robert Capa 战地影调）
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.71f, 0.77f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.61f, 0.52f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.26f, 0.21f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.60f, 0.54f, 1f);
            RenderSettings.fogStartDistance = 72f;
            RenderSettings.fogEndDistance = 205f;

            // 4. 主日光（低角度 38° 午后侧逆光拉出青砖弹孔与战车长投影）+ 修复后的 ACES 全局后处理 Volume
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.95f, 0.86f, 1f);
            dirLight.intensity = 1.85f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.80f;
            dirLight.shadowBias = 0.035f;
            dirLight.shadowNormalBias = 0.30f;
            lightGo.transform.rotation = Quaternion.Euler(38f, 314f, 0f);

            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            var volGo = new GameObject("Global Volume");
            volGo.layer = 0;
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // 5. 构建台儿庄写实古镇战区
            var mapRoot = new GameObject("TaierzhuangMap");

            // 主地表（110 x 110 战地焦土黄泥）
            var floor = CreateStaticBox("BattlefieldGround", mapRoot.transform, new Vector3(0f, -0.25f, 0f), new Vector3(110f, 0.5f, 110f), Vector3.zero, groundMat, true);

            // 南北主干道与东西石板街（独立定制 UV 比例，彻底消除拉伸）
            CreatePavedStrip("MainRoadNS", mapRoot.transform, new Vector3(0f, 0.02f, 0f), new Vector3(10.5f, 0.04f, 92f), roadMat, new Vector2(2.6f, 22f));
            CreatePavedStrip("CrossStreetEW", mapRoot.transform, new Vector3(0f, 0.024f, 0f), new Vector3(86f, 0.04f, 9.2f), roadMat, new Vector2(21f, 2.4f));
            CreatePavedStrip("WestAlley", mapRoot.transform, new Vector3(-26f, 0.02f, 0f), new Vector3(7.2f, 0.04f, 64f), roadMat, new Vector2(1.8f, 16f));
            CreatePavedStrip("EastRoad", mapRoot.transform, new Vector3(26f, 0.02f, 0f), new Vector3(8.4f, 0.04f, 64f), roadMat, new Vector2(2.1f, 16f));
            CreatePavedStrip("CentralPlazaPaving", mapRoot.transform, new Vector3(0f, 0.03f, 2f), new Vector3(20f, 0.04f, 18f), roadMat, new Vector2(5f, 4.5f));

            // 南端大运河与青砖驳岸
            CreateVisualBox("SouthCanalWater", mapRoot.transform, new Vector3(0f, 0.03f, -45f), new Vector3(110f, 0.05f, 8f), Vector3.zero, canalMat);
            CreateStaticBox("SouthCanalBank", mapRoot.transform, new Vector3(0f, 0.35f, -41f), new Vector3(110f, 0.7f, 1.2f), Vector3.zero, brickMat, true);

            // 东门支流运河 + 31K 面传统中式石拱桥（视觉地标，平顺通行）
            CreateVisualBox("EastStreamNorth", mapRoot.transform, new Vector3(36f, 0.03f, 23f), new Vector3(6.0f, 0.05f, 34f), Vector3.zero, canalMat);
            CreateVisualBox("EastStreamSouth", mapRoot.transform, new Vector3(36f, 0.03f, -23f), new Vector3(6.0f, 0.05f, 34f), Vector3.zero, canalMat);
            CreatePavedStrip("EastStoneBridgeDeck", mapRoot.transform, new Vector3(36f, 0.045f, 0f), new Vector3(8.5f, 0.07f, 11.5f), roadMat, new Vector2(2.2f, 3.0f));
            if (chineseBridgeFbx != null)
            {
                var bridgeRoot = new GameObject("EastChineseCanalBridge");
                bridgeRoot.transform.SetParent(mapRoot.transform, false);
                bridgeRoot.transform.position = new Vector3(36f, 0f, 0f);
                bridgeRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var bridgeInst = Object.Instantiate(chineseBridgeFbx, bridgeRoot.transform);
                bridgeInst.name = "BridgeMesh";
                // 实测 Bridge.fbx size=(3.43,2.89,9.04) center=(-2.96,1.43,0)；居中并缩放覆盖桥口
                bridgeInst.transform.localScale = new Vector3(1.85f, 0.85f, 1.05f);
                bridgeInst.transform.localPosition = new Vector3(2.96f * 1.85f, -0.05f, 0f);
                foreach (var c in bridgeInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in bridgeInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.sharedMaterial != null)
                    {
                        r.sharedMaterial.SetColor("_BaseColor", new Color(0.92f, 0.88f, 0.82f, 1f));
                        EditorUtility.SetDirty(r.sharedMaterial);
                    }
                }
                bridgeInst.isStatic = true;
            }
            CreateStaticBox("EastBridgeParapetN", mapRoot.transform, new Vector3(36f, 0.65f, 6.2f), new Vector3(8.0f, 1.05f, 0.55f), Vector3.zero, brickMat, true);
            CreateStaticBox("EastBridgeParapetS", mapRoot.transform, new Vector3(36f, 0.65f, -6.2f), new Vector3(8.0f, 1.05f, 0.55f), Vector3.zero, brickMat, true);

            // 台儿庄古镇青砖瓦房街区 + 写实战损废墟 + 断壁拱门
            var buildingsRoot = new GameObject("TownBuildings").transform;
            buildingsRoot.SetParent(mapRoot.transform, false);
            BuildDetailedChineseHouse("WestBarracks", buildingsRoot, new Vector3(-37f, 0f, -15f), new Vector3(10f, 4.4f, 8f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);
            BuildDetailedChineseHouse("WestRuinedShop", buildingsRoot, new Vector3(-36f, 0f, 14f), new Vector3(9f, 3.8f, 7f), 5f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, true);
            BuildDetailedChineseHouse("SouthwestCourtyard", buildingsRoot, new Vector3(-16f, 0f, -14f), new Vector3(8.5f, 4.2f, 6.5f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);
            BuildDetailedChineseHouse("NorthwestGranary", buildingsRoot, new Vector3(-16f, 0f, 15f), new Vector3(9f, 4.6f, 7f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, true);
            BuildDetailedChineseHouse("SoutheastInn", buildingsRoot, new Vector3(15f, 0f, -14f), new Vector3(8.2f, 4.1f, 6.5f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, true);
            BuildDetailedChineseHouse("NortheastHall", buildingsRoot, new Vector3(16f, 0f, 15f), new Vector3(9.5f, 4.6f, 7f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);
            BuildDetailedChineseHouse("EastWatchhouse", buildingsRoot, new Vector3(38f, 0f, 16f), new Vector3(7.4f, 5.0f, 6.5f), -4f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);
            BuildDetailedChineseHouse("SouthDockWarehouse", buildingsRoot, new Vector3(-24f, 0f, -34f), new Vector3(11f, 4.2f, 6.5f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);
            BuildDetailedChineseHouse("NorthGateHouse", buildingsRoot, new Vector3(24f, 0f, 35f), new Vector3(11f, 4.4f, 6.5f), 0f, brickMat, roofMat, timberMat, plasterTrimMat, darkWindowMat, false);

            // 嵌入写实战损断屋与残垣拱门（贴附台儿庄弹孔青砖 PBR，凸显惨烈巷战氛围）
            if (destroyedHousePrefab != null)
            {
                PlaceDestroyedHouse("RuinedCornerSW", buildingsRoot, destroyedHousePrefab, new Vector3(-37f, 0f, -31f), 90f, 0.72f, brickMat);
                PlaceDestroyedHouse("RuinedCornerNE", buildingsRoot, destroyedHousePrefab, new Vector3(38f, 0f, -16f), -90f, 0.70f, brickMat);
            }
            if (ruinArchPrefab != null)
            {
                PlaceRuinProp("MosquePlazaArchW", buildingsRoot, ruinArchPrefab, new Vector3(-11.8f, 0f, 8.8f), 0f, new Vector3(1.2f, 0.92f, 0.95f), brickMat);
                PlaceRuinProp("MosquePlazaArchE", buildingsRoot, ruinArchPrefab, new Vector3(11.8f, 0f, -5.8f), 180f, new Vector3(1.2f, 0.92f, 0.95f), brickMat);
            }

            // 钢制反坦克拒马（部署于东门石桥与西城门路肩，真实二战防御工事感）
            var propsRoot = new GameObject("BattlefieldProps").transform;
            propsRoot.SetParent(mapRoot.transform, false);
            if (hedgehogMesh != null)
            {
                Vector3[] hedgehogPositions =
                {
                    new Vector3(29.8f, 0f, -4.8f),
                    new Vector3(29.8f, 0f, 4.8f),
                    new Vector3(19.5f, 0f, -5.6f),
                    new Vector3(-21.5f, 0f, 4.8f),
                    new Vector3(-30.5f, 0f, -5.2f),
                    new Vector3(6.2f, 0f, 16.5f)
                };
                for (int i = 0; i < hedgehogPositions.Length; i++)
                {
                    PlaceHedgehog($"AntiTankHedgehog_{i + 1}", propsRoot, hedgehogMesh, hedgehogPositions[i], i * 37f, steelMat);
                }
            }

            // 1938 街边木质电线杆（拉长午后斜影与纵深层次）
            Vector3[] polePositions =
            {
                new Vector3(-6.2f, 0f, -26f),
                new Vector3(-6.2f, 0f, -10f),
                new Vector3(6.2f, 0f, 12f),
                new Vector3(6.2f, 0f, 26f),
                new Vector3(18f, 0f, 5.8f),
                new Vector3(-18f, 0f, -5.8f)
            };
            for (int i = 0; i < polePositions.Length; i++)
            {
                BuildTelegraphPole($"TelegraphPole_{i + 1}", propsRoot, polePositions[i], i == 2 ? 12f : 0f, timberMat);
            }

            // 12 处真实 URP DecalProjector 炮击弹坑与焦土弹痕（无缝贴合青石街道与泥地，带法线凹凸！）
            var decalsRoot = new GameObject("BattlefieldDecals").transform;
            decalsRoot.SetParent(mapRoot.transform, false);
            if (craterDecalMat != null)
            {
                (Vector3 pos, float size, float yaw)[] craters =
                {
                    (new Vector3(-6.8f, 0.5f, -4.6f), 4.2f, 15f),
                    (new Vector3(8.5f, 0.5f, 6.8f), 4.6f, 112f),
                    (new Vector3(-21.2f, 0.5f, 4.8f), 3.8f, 48f),
                    (new Vector3(21.4f, 0.5f, -5.8f), 4.4f, 205f),
                    (new Vector3(2.8f, 0.5f, -15.6f), 3.6f, 75f),
                    (new Vector3(-1.8f, 0.5f, 1.5f), 3.5f, 265f),
                    (new Vector3(13.2f, 0.5f, 1.8f), 3.4f, 140f),
                    (new Vector3(-13.5f, 0.5f, -1.5f), 3.9f, 32f),
                    (new Vector3(26.5f, 0.5f, 14.5f), 4.8f, 88f),
                    (new Vector3(-26.8f, 0.5f, -14.2f), 4.1f, 190f),
                    (new Vector3(-4.5f, 0.5f, 19.5f), 4.5f, 240f),
                    (new Vector3(14.5f, 0.5f, 22.0f), 4.2f, 55f)
                };

                for (int i = 0; i < craters.Length; i++)
                {
                    var dGo = new GameObject($"ShellCraterDecal_{i + 1}");
                    dGo.transform.SetParent(decalsRoot, false);
                    dGo.transform.position = craters[i].pos;
                    dGo.transform.rotation = Quaternion.Euler(90f, craters[i].yaw, 0f);
                    var dp = dGo.AddComponent<DecalProjector>();
                    dp.material = craterDecalMat;
                    dp.size = new Vector3(craters[i].size, craters[i].size, 2.2f);
                    dp.fadeFactor = 0.94f;
                    dp.drawDistance = 165f;
                }
            }

            // 写实可破坏方向性掩体（雕塑感沙袋堆 + 弹孔残垣 + PBR 军用弹药箱堆）
            var coverRoot = new GameObject("TacticalCovers").transform;
            coverRoot.SetParent(mapRoot.transform, false);

            // 清真寺中线广场掩体群
            CreateRealisticCover("CenterSandbagSouth", coverRoot, new Vector3(0f, 0f, -6.5f), new Vector3(7.2f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterSandbagNorth", coverRoot, new Vector3(0f, 0f, 10.5f), new Vector3(7.2f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterRuinWest", coverRoot, new Vector3(-8.5f, 0f, 2f), new Vector3(1.1f, 1.30f, 5.5f), new Vector2(1f, 0f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("CenterRuinEast", coverRoot, new Vector3(8.5f, 0f, 2f), new Vector3(1.1f, 1.30f, 5.5f), new Vector2(-1f, 0f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            // 西城门街垒掩体
            CreateRealisticCover("WestGateBarricadeS", coverRoot, new Vector3(-26f, 0f, -9f), new Vector3(6.2f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("WestGateBarricadeN", coverRoot, new Vector3(-26f, 0f, 6f), new Vector3(6.2f, 1.25f, 1.1f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.BrickRuin, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("WestCrateStack", coverRoot, new Vector3(-20f, 0f, -2f), new Vector3(1.4f, 0.95f, 3.8f), new Vector2(-1f, 0f), CoverLevel.Light, CoverVisualKind.AmmoCrates, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            // 东门石桥装甲大道掩体
            CreateRealisticCover("EastBridgeSandbagS", coverRoot, new Vector3(24f, 0f, -8.5f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("EastBridgeSandbagN", coverRoot, new Vector3(26f, 0f, 8.5f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("EastCrateCover", coverRoot, new Vector3(19f, 0f, 1f), new Vector3(1.4f, 0.95f, 4.0f), new Vector2(1f, 0f), CoverLevel.Light, CoverVisualKind.AmmoCrates, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            // 前线二道阻击掩体
            CreateRealisticCover("RocForwardTrench", coverRoot, new Vector3(-7f, 0f, -21f), new Vector3(7.5f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("RocEastAtEmplacement", coverRoot, new Vector3(10f, 0f, -22f), new Vector3(6.5f, 1.15f, 1.2f), new Vector2(0f, 1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            CreateRealisticCover("IjaNorthBarricade", coverRoot, new Vector3(-4f, 0f, 22f), new Vector3(7.5f, 1.15f, 1.2f), new Vector2(0f, -1f), CoverLevel.Heavy, CoverVisualKind.Sandbag, sandbagPrefab, ruinWallPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);

            // 三处战略据点
            var sectorsRoot = new GameObject("VictorySectors").transform;
            sectorsRoot.SetParent(mapRoot.transform, false);
            CreateCapturePoint("Sector_WestGate", sectorsRoot, "西城门街垒", new Vector3(-26f, 0f, -2f), 7.5f, steelMat, plasterTrimMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_CentralPlaza", sectorsRoot, "清真寺广场", new Vector3(0f, 0f, 2f), 8.2f, steelMat, plasterTrimMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_EastBridge", sectorsRoot, "东门石桥口", new Vector3(26f, 0f, 0f), 7.5f, steelMat, plasterTrimMat, neutralMat, ringMesh);

            // 双阵营实体后勤补给站（写实弹药箱堆 + 沙袋掩体 + 野战帆布指挥帐篷 + 补给光环）
            var depotsRoot = new GameObject("SupplyDepots").transform;
            depotsRoot.SetParent(mapRoot.transform, false);
            CreateSupplyDepot("Depot_ROC", depotsRoot, "国军运河辎重站", Faction.Nationalist, new Vector3(0f, 0f, -36f), sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, rocTentMat, timberMat, supplyRocMat, ringMesh);
            CreateSupplyDepot("Depot_IJA", depotsRoot, "日军北门兵站", Faction.ImperialJapan, new Vector3(0f, 0f, 36f), sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, ijaTentMat, timberMat, supplyIjaMat, ringMesh);

            // 6. 烘焙 NavMeshSurface
            var navSurface = floor.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.overrideVoxelSize = true;
            navSurface.voxelSize = 0.25f;
            navSurface.BuildNavMesh();

            // 7. Cinemachine 3.x 战术相机集群 + 主相机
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

            // 8. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 9. 战场音频、写实 VFX、与总控器（直接序列化绑定 BattlefieldVisualLibrary）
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

            // 10. UI Toolkit 战术 HUD
            var panelSettings = EnsurePanelSettings();
            var hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            var uiGo = new GameObject("TacticalHud");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var so = new SerializedObject(uiDoc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            so.FindProperty("sourceAsset").objectReferenceValue = hudUxml;
            so.ApplyModifiedPropertiesWithoutUndo();
            uiGo.AddComponent<TacticalHudController>();

            // 11. 保存场景与 Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();

            var sb = new StringBuilder();
            sb.AppendLine(prefabLog);
            sb.AppendLine($"SceneSaved={ScenePath}");
            sb.AppendLine($"NavMeshBaked={navSurface.navMeshData != null}");
            sb.AppendLine($"Covers={coverRoot.childCount}, Sectors={sectorsRoot.childCount}, Depots={depotsRoot.childCount}, Decals={decalsRoot.childCount}");
            sb.AppendLine($"VisualLibraryLinked={ctrl.VisualLibrary != null}, BridgePlaced={chineseBridgeFbx != null}");
            return sb.ToString();
        }

        private enum CoverVisualKind
        {
            Sandbag,
            BrickRuin,
            AmmoCrates
        }

        private static Material LoadPbrOrFallback(string pbrFile, string fallbackName, Color baseCol, Color accentCol, int mode, float tiling, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{PbrMatDir}/{pbrFile}");
            if (mat != null) return mat;
            return SaveTexturedLitMat(fallbackName, baseCol, accentCol, mode, tiling, smoothness);
        }

        private static Mesh ExtractSubMesh(string fbxPath, string meshName)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is Mesh m && m.name.Equals(meshName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return m;
                }
            }
            foreach (var a in assets)
            {
                if (a is Mesh m && m.name.ToLowerInvariant().Contains("hedgehog"))
                {
                    return m;
                }
            }
            return null;
        }

        private static void CreatePavedStrip(string name, Transform parent, Vector3 localPos, Vector3 scale, Material baseMat, Vector2 tiling)
        {
            var matCopyPath = $"{PbrMatDir}/Inst_{name}.mat";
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
            if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", tiling);
            if (mat.HasProperty("_MetallicGlossMap")) mat.SetTextureScale("_MetallicGlossMap", tiling);
            if (mat.HasProperty("_OcclusionMap")) mat.SetTextureScale("_OcclusionMap", tiling);
            EditorUtility.SetDirty(mat);

            CreateVisualBox(name, parent, localPos, scale, Vector3.zero, mat);
        }

        private static void PlaceDestroyedHouse(string name, Transform parent, GameObject prefab, Vector3 pos, float yaw, float scale, Material brickMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.isStatic = true;

            var inst = Object.Instantiate(prefab, root.transform);
            inst.name = "DestroyedHouseMesh";
            inst.transform.localScale = Vector3.one * scale;
            // 实测 Destroyed_House_V1 minY=-4.35, centerZ=2.39；校正落地并居中
            inst.transform.localPosition = new Vector3(0f, 4.35f * scale, -2.39f * scale);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = brickMat;
            }
            inst.isStatic = true;

            // NavMesh 碰撞阻挡块
            var block = new GameObject("NavBlocker");
            block.transform.SetParent(root.transform, false);
            block.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var box = block.AddComponent<BoxCollider>();
            box.size = new Vector3(13.5f * scale, 3f, 5.0f * scale);
            var mod = block.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;
            block.isStatic = true;
        }

        private static void PlaceRuinProp(string name, Transform parent, GameObject prefab, Vector3 pos, float yaw, Vector3 scale, Material brickMat)
        {
            var inst = Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = scale;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = brickMat;
            }
            inst.isStatic = true;
        }

        private static void PlaceHedgehog(string name, Transform parent, Mesh mesh, Vector3 pos, float yaw, Material steelMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * 0.85f;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = steelMat;
            go.isStatic = true;
        }

        private static void BuildTelegraphPole(string name, Transform parent, Vector3 pos, float leanDeg, Material timberMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(leanDeg, 0f, leanDeg * 0.6f);
            root.isStatic = true;

            CreateVisualCylinder("Pole", root.transform, new Vector3(0f, 3.6f, 0f), new Vector3(0.22f, 3.6f, 0.22f), timberMat);
            CreateVisualBox("CrossbarTop", root.transform, new Vector3(0f, 6.6f, 0f), new Vector3(1.85f, 0.14f, 0.14f), Vector3.zero, timberMat);
            CreateVisualBox("CrossbarLow", root.transform, new Vector3(0f, 5.9f, 0f), new Vector3(1.55f, 0.12f, 0.12f), Vector3.zero, timberMat);
        }

        private static void BuildDetailedChineseHouse(
            string name,
            Transform parent,
            Vector3 basePos,
            Vector3 size,
            float yawDeg,
            Material brickMat,
            Material roofMat,
            Material timberMat,
            Material stoneMat,
            Material windowMat,
            bool warDamaged)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.eulerAngles = new Vector3(0f, yawDeg, 0f);
            root.isStatic = true;

            // 青砖主体（含 NavMesh 阻挡）
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "BrickBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            body.transform.localScale = size;
            body.GetComponent<MeshRenderer>().sharedMaterial = brickMat;
            body.isStatic = true;
            var mod = body.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;

            // 石砌台基勒脚 + 屋檐双层木檩条
            CreateVisualBox("StonePlinth", root.transform, new Vector3(0f, 0.32f, 0f), new Vector3(size.x + 0.36f, 0.64f, size.z + 0.36f), Vector3.zero, stoneMat);
            CreateVisualBox("TimberEaveMain", root.transform, new Vector3(0f, size.y - 0.16f, 0f), new Vector3(size.x + 0.65f, 0.26f, size.z + 0.65f), Vector3.zero, timberMat);
            CreateVisualBox("BrickCornice", root.transform, new Vector3(0f, size.y - 0.42f, 0f), new Vector3(size.x + 0.25f, 0.22f, size.z + 0.25f), Vector3.zero, stoneMat);

            // 南北立面传统木格窗与门洞（破除纯矩形盒感）
            int winCount = Mathf.Max(2, Mathf.RoundToInt(size.x / 3.0f));
            for (int side = -1; side <= 1; side += 2)
            {
                float zFace = side * (size.z * 0.5f + 0.03f);
                // 中央木门框 + 暗色门洞
                CreateVisualBox($"DoorFrame_{side}", root.transform, new Vector3(0f, 1.35f, zFace), new Vector3(1.55f, 2.35f, 0.14f), Vector3.zero, timberMat);
                CreateVisualBox($"DoorRecess_{side}", root.transform, new Vector3(0f, 1.25f, zFace + side * 0.03f), new Vector3(1.22f, 2.10f, 0.12f), Vector3.zero, windowMat);

                for (int w = 0; w < winCount; w++)
                {
                    float xOff = Mathf.Lerp(-size.x * 0.36f, size.x * 0.36f, winCount == 1 ? 0.5f : w / (float)(winCount - 1));
                    if (Mathf.Abs(xOff) < 1.35f) continue;
                    CreateVisualBox($"WinFrame_{side}_{w}", root.transform, new Vector3(xOff, 2.25f, zFace), new Vector3(1.25f, 1.25f, 0.14f), Vector3.zero, timberMat);
                    CreateVisualBox($"WinPane_{side}_{w}", root.transform, new Vector3(xOff, 2.25f, zFace + side * 0.03f), new Vector3(0.98f, 0.98f, 0.12f), Vector3.zero, windowMat);
                    CreateVisualBox($"WinSill_{side}_{w}", root.transform, new Vector3(xOff, 1.56f, zFace + side * 0.05f), new Vector3(1.40f, 0.14f, 0.22f), Vector3.zero, stoneMat);
                }
            }

            // 东西两侧山墙砖垛（紧贴青瓦坡檐下沿，不穿出屋面）
            for (int side = -1; side <= 1; side += 2)
            {
                float xFace = side * (size.x * 0.5f - 0.06f);
                CreateVisualBox($"GableWall_{side}", root.transform, new Vector3(xFace, size.y + 0.42f, 0f), new Vector3(0.24f, 0.84f, size.z * 0.46f), Vector3.zero, brickMat);
            }

            // 北方传统硬山人字坡青瓦屋顶
            float halfW = size.z * 0.36f;
            CreateVisualBox("RoofSlopeS", root.transform,
                new Vector3(0f, size.y + 0.88f, -halfW * 0.72f),
                new Vector3(size.x + 1.05f, 0.30f, size.z * 0.64f),
                new Vector3(26f, 0f, 0f),
                roofMat);

            if (!warDamaged)
            {
                CreateVisualBox("RoofSlopeN", root.transform,
                    new Vector3(0f, size.y + 0.88f, halfW * 0.72f),
                    new Vector3(size.x + 1.05f, 0.30f, size.z * 0.64f),
                    new Vector3(-26f, 0f, 0f),
                    roofMat);
                CreateVisualBox("RoofRidge", root.transform,
                    new Vector3(0f, size.y + 1.54f, 0f),
                    new Vector3(size.x + 1.15f, 0.34f, 0.44f),
                    Vector3.zero,
                    stoneMat);
            }
            else
            {
                // 战损炮击破洞：折断焦木梁 + 塌落青砖碎瓦堆
                CreateVisualBox("BrokenBeam1", root.transform, new Vector3(-size.x * 0.24f, size.y + 0.55f, halfW * 0.42f), new Vector3(0.26f, 0.26f, size.z * 0.58f), new Vector3(-22f, 9f, 0f), timberMat);
                CreateVisualBox("BrokenBeam2", root.transform, new Vector3(size.x * 0.18f, size.y + 0.48f, halfW * 0.48f), new Vector3(0.24f, 0.24f, size.z * 0.50f), new Vector3(-14f, -12f, 0f), timberMat);
                CreateVisualBox("BrokenBeam3", root.transform, new Vector3(0f, size.y + 0.62f, halfW * 0.30f), new Vector3(0.24f, 0.24f, size.z * 0.44f), new Vector3(-28f, 4f, 0f), timberMat);
                CreateVisualBox("RubblePile1", root.transform, new Vector3(size.x * 0.22f, 0.35f, size.z * 0.58f), new Vector3(2.4f, 0.70f, 1.5f), new Vector3(0f, 18f, 0f), brickMat);
                CreateVisualBox("RubblePile2", root.transform, new Vector3(-size.x * 0.18f, 0.26f, size.z * 0.62f), new Vector3(1.8f, 0.52f, 1.2f), new Vector3(0f, -14f, 0f), roofMat);
            }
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

            // 动态掩体寻路障碍（炮火炸毁后实时取消切割）
            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, size.y * 0.5f, 0f);
            obs.size = size;
            obs.carving = true;
            obs.carveOnlyStationary = true;

            var cover = root.AddComponent<CoverWallView>();
            cover.CoverLabel = kind == CoverVisualKind.Sandbag ? "沙袋街垒重掩体"
                : (kind == CoverVisualKind.BrickRuin ? "弹孔残垣重掩体" : "军用弹药箱轻掩体");
            cover.CoverLevel = level;
            cover.HalfExtents = new Vector2(size.x * 0.5f, size.z * 0.5f);
            cover.ForwardNormal = forwardNormal;
            cover.MaxIntegrity = level >= CoverLevel.Heavy ? 180f : 90f;
            cover.DestroyedRubbleMaterial = brickMat;

            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z;

            if (kind == CoverVisualKind.Sandbag && sandbagPrefab != null)
            {
                // 沿掩体长度紧密交错排列写实沙袋堆，构成连续厚实的二战防御胸墙
                int segments = Mathf.Max(3, Mathf.RoundToInt(length / 1.55f));
                for (int i = 0; i < segments; i++)
                {
                    float offset = Mathf.Lerp(-length * 0.38f, length * 0.38f, segments == 1 ? 0.5f : i / (float)(segments - 1));
                    var segHolder = new GameObject($"SandbagCluster_{i + 1}");
                    segHolder.transform.SetParent(root.transform, false);
                    segHolder.transform.localPosition = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
                    segHolder.transform.localRotation = Quaternion.Euler(0f, (alongX ? 0f : 90f) + (i % 2 == 0 ? 4f : 176f), 0f);

                    var bag = Object.Instantiate(sandbagPrefab, segHolder.transform);
                    // 实测 bags_1 size=(3.64,0.76,3.88), center=(1.08,0.37,0.10)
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
                // 实测 Ruins_BrokenWall_A size=(0.40, 5.00, 5.00), minY=0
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
            else
            {
                CreateVisualBox("FallbackCoverVisual", root.transform, new Vector3(0f, size.y * 0.5f, 0f), size, Vector3.zero, sandbagMat);
            }
        }

        private static void CreateCapturePoint(
            string name,
            Transform parent,
            string sectorName,
            Vector3 pos,
            float radius,
            Material poleMat,
            Material stoneMat,
            Material neutralMat,
            Mesh ringMesh)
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

            CreateHollowRingObject("SectorRing", root.transform, new Vector3(0f, 0.07f, 0f), radius * 2f, ringMesh, neutralMat);
        }

        private static void CreateSupplyDepot(
            string name,
            Transform parent,
            string depotName,
            Faction faction,
            Vector3 pos,
            GameObject sandbagPrefab,
            GameObject ammoCratePrefab,
            Material sandbagMat,
            Material tentCanvasMat,
            Material timberMat,
            Material ringMat,
            Mesh ringMesh)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var depot = root.AddComponent<SupplyDepotView>();
            depot.DepotName = depotName;
            depot.Faction = faction;
            depot.SupplyRadius = TacticalConstants.SupplyAuraRadius;

            // 将野战指挥帐篷与弹药箱堆布置于石板主道侧畔（让出主干道，同时用军用帆布取代麻袋接缝）
            float sideX = faction == Faction.Nationalist ? -6.2f : 6.2f;
            var campAnchor = new GameObject("DepotCamp").transform;
            campAnchor.SetParent(root.transform, false);
            campAnchor.localPosition = new Vector3(sideX, 0f, 0f);

            CreateVisualBox("TentWalls", campAnchor, new Vector3(0f, 0.85f, -0.5f), new Vector3(3.6f, 1.7f, 2.6f), Vector3.zero, tentCanvasMat);
            CreateVisualBox("TentRoofS", campAnchor, new Vector3(0f, 2.02f, -1.20f), new Vector3(4.0f, 0.14f, 1.72f), new Vector3(28f, 0f, 0f), tentCanvasMat);
            CreateVisualBox("TentRoofN", campAnchor, new Vector3(0f, 2.02f, 0.20f), new Vector3(4.0f, 0.14f, 1.72f), new Vector3(-28f, 0f, 0f), tentCanvasMat);
            CreateVisualBox("TentRidgeBeam", campAnchor, new Vector3(0f, 2.42f, -0.5f), new Vector3(4.1f, 0.12f, 0.12f), Vector3.zero, timberMat);
            CreateVisualCylinder("TentPoleL", campAnchor, new Vector3(-1.82f, 1.1f, 0.85f), new Vector3(0.09f, 1.1f, 0.09f), timberMat);
            CreateVisualCylinder("TentPoleR", campAnchor, new Vector3(1.82f, 1.1f, 0.85f), new Vector3(0.09f, 1.1f, 0.09f), timberMat);

            // 写实弹药箱堆
            if (ammoCratePrefab != null)
            {
                Vector3[] cratePositions =
                {
                    new Vector3(-1.8f, 0f, 1.4f),
                    new Vector3(-0.9f, 0f, 1.8f),
                    new Vector3(-1.5f, 0.42f, 1.55f),
                    new Vector3(1.8f, 0f, 1.3f),
                    new Vector3(1.1f, 0f, 1.85f),
                    new Vector3(1.5f, 0.42f, 1.5f)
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

            // 前沿弧形沙袋护墙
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

            CreateHollowRingObject("SupplyRing", root.transform, new Vector3(0f, 0.065f, 0f), depot.SupplyRadius * 2f, ringMesh, ringMat);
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

        private static Material SaveSolidLitMat(string name, Color color, float smoothness, float metallic)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpLitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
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

        private static Material SaveTexturedLitMat(string name, Color baseCol, Color accentCol, int patternMode, float tiling, float smoothness)
        {
            string texPath = $"{TexDir}/Tex_{name}.png";
            var runtimeTex = BattlefieldMaterials.BuildProceduralTexture(name, baseCol, accentCol, patternMode);
            File.WriteAllBytes(texPath, runtimeTex.EncodeToPNG());
            Object.DestroyImmediate(runtimeTex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            var texAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpLitShader());
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", texAsset);
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0.02f);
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
            if (mat.HasProperty("_SkyTint")) mat.SetColor("_SkyTint", new Color(0.55f, 0.60f, 0.66f, 1f));
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", new Color(0.32f, 0.28f, 0.23f, 1f));
            if (mat.HasProperty("_AtmosphereThickness")) mat.SetFloat("_AtmosphereThickness", 1.30f);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 0.92f);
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

        private static GameObject CreateHollowRingObject(string name, Transform parent, Vector3 localPos, float diameter, Mesh ringMesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(diameter, 1f, diameter);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = ringMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }
    }
}
