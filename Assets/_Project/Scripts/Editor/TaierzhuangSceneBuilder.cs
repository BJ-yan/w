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
    /// 一键构建并烘焙 M1 台儿庄（1938 · 运河古城巷战）垂直切片场景：
    /// 持久化程序化材质、自定义天空盒、运河石桥、青砖民房街区、可破坏方向掩体、三处战略据点、双阵营补给站、
    /// 烘焙 NavMeshSurface、Cinemachine 3.x 战术镜头、URP 后处理与 UI Toolkit 战术 HUD。
    /// </summary>
    public static class TaierzhuangSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/BattlefieldSandbox.unity";
        private const string VolumeProfilePath = "Assets/_Project/Settings/BattlefieldVolumeProfile.asset";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string TexDir = "Assets/_Project/Art/Textures";
        private const string ModelDir = "Assets/_Project/Art/Models";
        private const string RingMeshPath = "Assets/_Project/Art/Models/Mesh_TacticalRing.asset";
        private const string PanelSettingsPath = "Assets/_Project/UI/TacticalPanelSettings.asset";
        private const string ThemePath = "Assets/_Project/UI/TacticalTheme.tss";
        private const string HudUxmlPath = "Assets/_Project/UI/TacticalHud.uxml";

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

            // 生成并持久化空心战术圆环 Mesh（据点圈/补给圈不遮挡地面石板）
            var ringMesh = EnsureRingMeshAsset();

            // 1. 生成并持久化所有 URP 材质与程序化纹理（保证 Player Build 零缺失、零 Default-Material）
            var groundMat = SaveTexturedLitMat("Mat_GroundEarth", BattlefieldPalette.TrenchEarth, BattlefieldPalette.GunsmokeShadow, 0, 22f, 0.14f);
            var roadMat = SaveTexturedLitMat("Mat_CobbleRoad", BattlefieldPalette.CobbleRoad, BattlefieldPalette.BrickRubble, 2, 16f, 0.20f);
            var canalMat = SaveTexturedLitMat("Mat_CanalWater", BattlefieldPalette.CanalWater, BattlefieldPalette.AmbientSky, 4, 14f, 0.62f);
            var brickMat = SaveTexturedLitMat("Mat_BrickWall", BattlefieldPalette.BrickRubble, BattlefieldPalette.CobbleRoad, 1, 2.5f, 0.18f);
            var roofMat = SaveSolidLitMat("Mat_TileRoof", BattlefieldPalette.TileRoof, 0.24f, 0.08f);
            var sandbagMat = SaveTexturedLitMat("Mat_Sandbag", BattlefieldPalette.SandbagTan, BattlefieldPalette.TrenchEarth, 3, 2.2f, 0.12f);
            var timberMat = SaveSolidLitMat("Mat_Timber", BattlefieldPalette.TimberWood, 0.22f, 0.02f);
            var craterMat = SaveSolidLitMat("Mat_CraterDirt", BattlefieldPalette.AmbientGround, 0.10f, 0f);
            var poleMat = SaveSolidLitMat("Mat_FlagPole", BattlefieldPalette.GunsmokeShadow, 0.4f, 0.6f);
            var supplyRocMat = SaveSolidUnlitMat("Mat_SupplyRocRing", BattlefieldPalette.SupplyCyan);
            var supplyIjaMat = SaveSolidUnlitMat("Mat_SupplyIjaRing", BattlefieldPalette.TracerAccent);
            var neutralMat = SaveSolidUnlitMat("Mat_SectorNeutral", BattlefieldPalette.NeutralBanner);
            var skyboxMat = SaveProceduralSkyboxMat("Mat_TaierzhuangSky");

            // 2. 配置 PC 桌面最高画质 + URP 阴影距离
            var qualityNames = QualitySettings.names;
            int pcIdx = System.Array.IndexOf(qualityNames, "PC");
            if (pcIdx < 0) pcIdx = qualityNames.Length - 1;
            QualitySettings.SetQualityLevel(pcIdx, true);
            if (UniversalRenderPipeline.asset != null)
            {
                UniversalRenderPipeline.asset.supportsHDR = true;
                UniversalRenderPipeline.asset.shadowDistance = 165f;
                EditorUtility.SetDirty(UniversalRenderPipeline.asset);
            }

            // 3. 创建新场景并设置天空盒/雾效/环境光
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = BattlefieldPalette.AmbientSky;
            RenderSettings.ambientEquatorColor = BattlefieldPalette.AmbientEquator;
            RenderSettings.ambientGroundColor = BattlefieldPalette.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(BattlefieldPalette.AmbientSky, BattlefieldPalette.AmbientEquator, 0.5f);
            RenderSettings.fogStartDistance = 78f;
            RenderSettings.fogEndDistance = 210f;

            // 4. 光影与全局后处理 Volume
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = BattlefieldPalette.KeySunlight;
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(42f, 315f, 0f);

            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            var volGo = new GameObject("Global Volume");
            volGo.layer = 0;
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // 5. 构建台儿庄地形、运河、石桥、古城街区、可破坏掩体、据点与补给站
            var mapRoot = new GameObject("TaierzhuangMap");

            // 主地表（110 x 110）
            var floor = CreateStaticBox("BattlefieldGround", mapRoot.transform, new Vector3(0f, -0.25f, 0f), new Vector3(110f, 0.5f, 110f), Vector3.zero, groundMat, true);

            // 南北主干道与东西城门石板街（视觉引导，不叠撞体）
            CreateVisualBox("MainRoadNS", mapRoot.transform, new Vector3(0f, 0.02f, 0f), new Vector3(10f, 0.04f, 92f), Vector3.zero, roadMat);
            CreateVisualBox("CrossStreetEW", mapRoot.transform, new Vector3(0f, 0.025f, 0f), new Vector3(84f, 0.04f, 9f), Vector3.zero, roadMat);
            CreateVisualBox("WestAlley", mapRoot.transform, new Vector3(-26f, 0.02f, 0f), new Vector3(7f, 0.04f, 64f), Vector3.zero, roadMat);
            CreateVisualBox("EastRoad", mapRoot.transform, new Vector3(26f, 0.02f, 0f), new Vector3(8f, 0.04f, 64f), Vector3.zero, roadMat);
            CreateVisualBox("CentralPlazaPaving", mapRoot.transform, new Vector3(0f, 0.03f, 2f), new Vector3(19f, 0.04f, 17f), Vector3.zero, roadMat);

            // 大运河水道（南北端装饰水道与石砌驳岸，主战区保持完整通行桥面）
            CreateVisualBox("SouthCanalWater", mapRoot.transform, new Vector3(0f, 0.03f, -45f), new Vector3(110f, 0.05f, 8f), Vector3.zero, canalMat);
            CreateStaticBox("SouthCanalBank", mapRoot.transform, new Vector3(0f, 0.35f, -41f), new Vector3(110f, 0.7f, 1.2f), Vector3.zero, brickMat, true);

            // 东门小支流装饰水道 + 宽阔石桥（不阻塞东门装甲大道）
            CreateVisualBox("EastStreamNorth", mapRoot.transform, new Vector3(36f, 0.03f, 22f), new Vector3(5.5f, 0.05f, 32f), Vector3.zero, canalMat);
            CreateVisualBox("EastStreamSouth", mapRoot.transform, new Vector3(36f, 0.03f, -22f), new Vector3(5.5f, 0.05f, 32f), Vector3.zero, canalMat);
            CreateVisualBox("EastStoneBridgeDeck", mapRoot.transform, new Vector3(36f, 0.05f, 0f), new Vector3(7.5f, 0.08f, 12f), Vector3.zero, roadMat);
            CreateStaticBox("EastBridgeParapetN", mapRoot.transform, new Vector3(36f, 0.65f, 6.2f), new Vector3(7.5f, 1.1f, 0.5f), Vector3.zero, brickMat, true);
            CreateStaticBox("EastBridgeParapetS", mapRoot.transform, new Vector3(36f, 0.65f, -6.2f), new Vector3(7.5f, 1.1f, 0.5f), Vector3.zero, brickMat, true);

            // 古城青砖瓦房街区（中式四合院与战损残楼，构建清晰三路巷战结构）
            var buildingsRoot = new GameObject("TownBuildings").transform;
            buildingsRoot.SetParent(mapRoot.transform, false);
            BuildChineseHouse("WestBarracks", buildingsRoot, new Vector3(-37f, 0f, -15f), new Vector3(10f, 4.4f, 8f), 0f, brickMat, roofMat, timberMat, false);
            BuildChineseHouse("WestRuinedShop", buildingsRoot, new Vector3(-36f, 0f, 14f), new Vector3(9f, 3.8f, 7f), 6f, brickMat, roofMat, timberMat, true);
            BuildChineseHouse("SouthwestCourtyard", buildingsRoot, new Vector3(-16f, 0f, -14f), new Vector3(8.5f, 4.2f, 6.5f), 0f, brickMat, roofMat, timberMat, false);
            BuildChineseHouse("NorthwestGranary", buildingsRoot, new Vector3(-16f, 0f, 15f), new Vector3(9f, 4.8f, 7f), 0f, brickMat, roofMat, timberMat, true);
            BuildChineseHouse("SoutheastInn", buildingsRoot, new Vector3(15f, 0f, -14f), new Vector3(8f, 4.0f, 6.5f), 0f, brickMat, roofMat, timberMat, true);
            BuildChineseHouse("NortheastHall", buildingsRoot, new Vector3(16f, 0f, 15f), new Vector3(9.5f, 4.6f, 7f), 0f, brickMat, roofMat, timberMat, false);
            BuildChineseHouse("EastWatchhouse", buildingsRoot, new Vector3(38f, 0f, 16f), new Vector3(7f, 5.2f, 6.5f), -4f, brickMat, roofMat, timberMat, false);
            BuildChineseHouse("SouthDockWarehouse", buildingsRoot, new Vector3(-24f, 0f, -35f), new Vector3(11f, 4.2f, 6.5f), 0f, brickMat, roofMat, timberMat, false);
            BuildChineseHouse("NorthGateHouse", buildingsRoot, new Vector3(24f, 0f, 36f), new Vector3(11f, 4.4f, 6.5f), 0f, brickMat, roofMat, timberMat, false);

            // 炮击弹坑装饰（增加战地焦土层次感）
            Vector3[] craters =
            {
                new Vector3(-7f, 0.03f, -5f),
                new Vector3(9f, 0.03f, 7f),
                new Vector3(-21f, 0.03f, 5f),
                new Vector3(21f, 0.03f, -6f),
                new Vector3(3f, 0.03f, -16f)
            };
            for (int i = 0; i < craters.Length; i++)
            {
                CreateVisualCylinder($"ShellCrater_{i + 1}", mapRoot.transform, craters[i], new Vector3(3.4f, 0.03f, 3.4f), craterMat);
            }

            // 可破坏方向性掩体（英雄连核心战术骨架：重掩体沙袋/砖墙 + 轻掩体木箱堆）
            var coverRoot = new GameObject("TacticalCovers").transform;
            coverRoot.SetParent(mapRoot.transform, false);

            // 清真寺中线广场掩体群（南北对峙）
            CreateCoverWall("CenterSandbagSouth", coverRoot, new Vector3(0f, 0f, -6.5f), new Vector3(7.2f, 1.15f, 1.1f), new Vector2(0f, 1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("CenterSandbagNorth", coverRoot, new Vector3(0f, 0f, 10.5f), new Vector3(7.2f, 1.15f, 1.1f), new Vector2(0f, -1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("CenterRuinWest", coverRoot, new Vector3(-8.5f, 0f, 2f), new Vector3(1.1f, 1.25f, 5.5f), new Vector2(1f, 0f), CoverLevel.Heavy, brickMat);
            CreateCoverWall("CenterRuinEast", coverRoot, new Vector3(8.5f, 0f, 2f), new Vector3(1.1f, 1.25f, 5.5f), new Vector2(-1f, 0f), CoverLevel.Heavy, brickMat);

            // 西城门街垒掩体
            CreateCoverWall("WestGateBarricadeS", coverRoot, new Vector3(-26f, 0f, -9f), new Vector3(6.2f, 1.15f, 1.0f), new Vector2(0f, 1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("WestGateBarricadeN", coverRoot, new Vector3(-26f, 0f, 6f), new Vector3(6.2f, 1.15f, 1.0f), new Vector2(0f, -1f), CoverLevel.Heavy, brickMat);
            CreateCoverWall("WestCrateStack", coverRoot, new Vector3(-20f, 0f, -2f), new Vector3(1.4f, 0.95f, 3.8f), new Vector2(-1f, 0f), CoverLevel.Light, timberMat);

            // 东门石桥装甲大道掩体（供 37mm 战防炮伏击）
            CreateCoverWall("EastBridgeSandbagS", coverRoot, new Vector3(24f, 0f, -8.5f), new Vector3(6.5f, 1.15f, 1.1f), new Vector2(0f, 1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("EastBridgeSandbagN", coverRoot, new Vector3(26f, 0f, 8.5f), new Vector3(6.5f, 1.15f, 1.1f), new Vector2(0f, -1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("EastCrateCover", coverRoot, new Vector3(19f, 0f, 1f), new Vector3(1.4f, 0.95f, 4.0f), new Vector2(1f, 0f), CoverLevel.Light, timberMat);

            // 前线二道阻击掩体（南岸/北岸）
            CreateCoverWall("RocForwardTrench", coverRoot, new Vector3(-7f, 0f, -21f), new Vector3(7.5f, 1.1f, 1.0f), new Vector2(0f, 1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("RocEastAtEmplacement", coverRoot, new Vector3(10f, 0f, -22f), new Vector3(6.5f, 1.1f, 1.0f), new Vector2(0f, 1f), CoverLevel.Heavy, sandbagMat);
            CreateCoverWall("IjaNorthBarricade", coverRoot, new Vector3(-4f, 0f, 22f), new Vector3(7.5f, 1.1f, 1.0f), new Vector2(0f, -1f), CoverLevel.Heavy, sandbagMat);

            // 三处战略据点
            var sectorsRoot = new GameObject("VictorySectors").transform;
            sectorsRoot.SetParent(mapRoot.transform, false);
            CreateCapturePoint("Sector_WestGate", sectorsRoot, "西城门街垒", new Vector3(-26f, 0f, -2f), 7.5f, poleMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_CentralPlaza", sectorsRoot, "清真寺广场", new Vector3(0f, 0f, 2f), 8.2f, poleMat, neutralMat, ringMesh);
            CreateCapturePoint("Sector_EastBridge", sectorsRoot, "东门石桥口", new Vector3(26f, 0f, 0f), 7.5f, poleMat, neutralMat, ringMesh);

            // 双方实体后勤补给站（断剑式实体补给点）
            var depotsRoot = new GameObject("SupplyDepots").transform;
            depotsRoot.SetParent(mapRoot.transform, false);
            CreateSupplyDepot("Depot_ROC", depotsRoot, "国军运河辎重站", Faction.Nationalist, new Vector3(0f, 0f, -36f), sandbagMat, timberMat, supplyRocMat, ringMesh);
            CreateSupplyDepot("Depot_IJA", depotsRoot, "日军北门兵站", Faction.ImperialJapan, new Vector3(0f, 0f, 36f), sandbagMat, timberMat, supplyIjaMat, ringMesh);

            // 6. 烘焙 NavMeshSurface（仅使用物理碰撞体，自动绕开建筑与可破坏掩体）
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
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 380f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = 1 << 0;
            camGo.AddComponent<CinemachineBrain>();

            var rigGo = new GameObject("TacticalCameraRig");
            var rig = rigGo.AddComponent<TacticalCameraRig>();
            var impulseSource = rigGo.AddComponent<CinemachineImpulseSource>();

            var pivotGo = new GameObject("CameraFocusPivot");
            pivotGo.transform.SetParent(rigGo.transform, false);
            pivotGo.transform.position = new Vector3(0f, 0f, -12f);

            var cmCamGo = new GameObject("CM_TacticalCamera");
            cmCamGo.transform.SetParent(rigGo.transform, false);
            cmCamGo.transform.position = new Vector3(0f, 26f, -34f);
            var cmCam = cmCamGo.AddComponent<CinemachineCamera>();
            cmCam.Priority = 10;
            cmCam.Lens.FieldOfView = 45f;
            cmCam.Lens.NearClipPlane = 0.3f;
            cmCam.Lens.FarClipPlane = 380f;
            cmCam.Follow = pivotGo.transform;
            cmCam.LookAt = pivotGo.transform;

            var cmFollow = cmCamGo.AddComponent<CinemachineFollow>();
            cmFollow.FollowOffset = new Vector3(0f, 26f, -22f);
            cmFollow.TrackerSettings.PositionDamping = new Vector3(0.35f, 0.35f, 0.35f);

            var cmAim = cmCamGo.AddComponent<CinemachineRotationComposer>();
            cmAim.Damping = new Vector2(0.25f, 0.25f);
            cmCamGo.AddComponent<CinemachineImpulseListener>();

            rig.Configure(pivotGo.transform, cmCam, cmFollow, impulseSource);

            // 8. EventSystem（Input System UI 模块，保证鼠标点击 UI 面板不穿透到 3D 战场）
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 9. 战场音频、VFX 与主控器
            var audioGo = new GameObject("BattlefieldAudio");
            audioGo.AddComponent<BattlefieldAudio>();

            var vfxGo = new GameObject("BattleVfxManager");
            vfxGo.AddComponent<BattleVfxManager>();

            var ctrlGo = new GameObject("BattlefieldController");
            ctrlGo.AddComponent<BattlefieldController>();

            // 10. UI Toolkit 战术 HUD（UIDocument + 持久化 PanelSettings + Theme）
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
            sb.AppendLine($"SceneSaved={ScenePath}");
            sb.AppendLine($"NavMeshBaked={navSurface.navMeshData != null}");
            sb.AppendLine($"Covers={coverRoot.childCount}, Sectors={sectorsRoot.childCount}, Depots={depotsRoot.childCount}");
            sb.AppendLine($"Skybox={RenderSettings.skybox?.name}, PanelSettings={panelSettings != null}, UXML={hudUxml != null}");
            return sb.ToString();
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
            if (theme != null)
            {
                settings.themeStyleSheet = theme;
            }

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
            if (mat.HasProperty("_SkyTint")) mat.SetColor("_SkyTint", BattlefieldPalette.AmbientSky);
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", BattlefieldPalette.TrenchEarth);
            if (mat.HasProperty("_AtmosphereThickness")) mat.SetFloat("_AtmosphereThickness", 1.15f);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 0.95f);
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
                mod.area = 1; // Not Walkable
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

        private static void BuildChineseHouse(
            string name,
            Transform parent,
            Vector3 basePos,
            Vector3 size,
            float yawDeg,
            Material brickMat,
            Material roofMat,
            Material timberMat,
            bool warDamaged)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.eulerAngles = new Vector3(0f, yawDeg, 0f);
            root.isStatic = true;

            // 青砖主体（参与 NavMesh 阻挡）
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

            // 勒脚与木檐装饰带（消除粗糙单盒观感）
            CreateVisualBox("PlinthTrim", root.transform, new Vector3(0f, 0.35f, 0f), new Vector3(size.x + 0.35f, 0.7f, size.z + 0.35f), Vector3.zero, roofMat);
            CreateVisualBox("TimberEave", root.transform, new Vector3(0f, size.y - 0.15f, 0f), new Vector3(size.x + 0.5f, 0.25f, size.z + 0.5f), Vector3.zero, timberMat);

            // 中式人字坡青瓦屋顶（战损房屋仅保留半边斜顶并裸露断梁）
            float halfW = size.z * 0.36f;
            CreateVisualBox("RoofSlopeS", root.transform,
                new Vector3(0f, size.y + 0.85f, -halfW * 0.75f),
                new Vector3(size.x + 0.8f, 0.35f, size.z * 0.62f),
                new Vector3(26f, 0f, 0f),
                roofMat);

            if (!warDamaged)
            {
                CreateVisualBox("RoofSlopeN", root.transform,
                    new Vector3(0f, size.y + 0.85f, halfW * 0.75f),
                    new Vector3(size.x + 0.8f, 0.35f, size.z * 0.62f),
                    new Vector3(-26f, 0f, 0f),
                    roofMat);
                CreateVisualBox("RoofRidge", root.transform,
                    new Vector3(0f, size.y + 1.52f, 0f),
                    new Vector3(size.x + 0.9f, 0.32f, 0.42f),
                    Vector3.zero,
                    brickMat);
            }
            else
            {
                // 战损露梁与破损瓦砾
                CreateVisualBox("BrokenBeam1", root.transform, new Vector3(-size.x * 0.25f, size.y + 0.5f, halfW * 0.4f), new Vector3(0.28f, 0.28f, size.z * 0.55f), new Vector3(-18f, 8f, 0f), timberMat);
                CreateVisualBox("BrokenBeam2", root.transform, new Vector3(size.x * 0.22f, size.y + 0.45f, halfW * 0.45f), new Vector3(0.26f, 0.26f, size.z * 0.48f), new Vector3(-12f, -10f, 0f), timberMat);
            }
        }

        private static void CreateCoverWall(
            string name,
            Transform parent,
            Vector3 pos,
            Vector3 size,
            Vector2 forwardNormal,
            CoverLevel level,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, size.y * 0.5f, pos.z);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // 动态掩体使用 NavMeshObstacle（carving=true），被炮火炸毁后可实时取消阻挡
            var obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.carving = true;
            obs.carveOnlyStationary = true;

            var cover = go.AddComponent<CoverWallView>();
            cover.CoverLabel = level >= CoverLevel.Heavy ? "沙袋/砖石重掩体" : "木箱轻掩体";
            cover.CoverLevel = level;
            cover.HalfExtents = new Vector2(size.x * 0.5f, size.z * 0.5f);
            cover.ForwardNormal = forwardNormal;
            cover.MaxIntegrity = level >= CoverLevel.Heavy ? 180f : 90f;
        }

        private static void CreateCapturePoint(
            string name,
            Transform parent,
            string sectorName,
            Vector3 pos,
            float radius,
            Material poleMat,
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

            // 旗杆底座与细杆
            CreateVisualBox("Plinth", root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(1.2f, 0.4f, 1.2f), Vector3.zero, poleMat);
            CreateVisualCylinder("Pole", root.transform, new Vector3(0f, 3.0f, 0f), new Vector3(0.14f, 3.0f, 0.14f), poleMat);

            // 升降旗帜
            var flag = CreateVisualBox("SectorFlag", root.transform, new Vector3(0.95f, 2.0f, 0f), new Vector3(1.8f, 1.0f, 0.08f), Vector3.zero, neutralMat);
            flag.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 空心战略圈标示
            CreateHollowRingObject("SectorRing", root.transform, new Vector3(0f, 0.07f, 0f), radius * 2f, ringMesh, neutralMat);
        }

        private static void CreateSupplyDepot(
            string name,
            Transform parent,
            string depotName,
            Faction faction,
            Vector3 pos,
            Material sandbagMat,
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

            // 辎重补给站箱堆 + 帐篷 + 空心光环
            CreateVisualBox("CrateA", root.transform, new Vector3(-2.1f, 0.5f, 0f), new Vector3(1.4f, 1.0f, 1.4f), new Vector3(0f, 12f, 0f), timberMat);
            CreateVisualBox("CrateB", root.transform, new Vector3(2.1f, 0.45f, 0.5f), new Vector3(1.2f, 0.9f, 1.2f), new Vector3(0f, -15f, 0f), timberMat);
            CreateVisualBox("SupplyTent", root.transform, new Vector3(0f, 1.15f, -1.5f), new Vector3(3.6f, 2.3f, 2.8f), Vector3.zero, sandbagMat);

            CreateHollowRingObject("SupplyRing", root.transform, new Vector3(0f, 0.065f, 0f), depot.SupplyRadius * 2f, ringMesh, ringMat);
        }
    }
}
