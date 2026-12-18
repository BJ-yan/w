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
    /// 双单位数值对测与模型检视场场景构建器（Assets/_Project/Scenes/UnitTestArena.unity）：
    /// 与台儿庄主战场共享同一套 CoH3 暖阳战尘 PBR 光照、石板路面、战损老屋背景与自由俯仰相机，
    /// 方便近距离检视任意兵种模型细节与调整双边对抗数值。
    /// </summary>
    public static class UnitTestArenaBuilder
    {
        public const string ArenaScenePath = "Assets/_Project/Scenes/UnitTestArena.unity";
        private const string MainScenePath = "Assets/_Project/Scenes/BattlefieldSandbox.unity";
        private const string ComicMatDir = "Assets/_Project/Art/Materials/Comic";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string VolumeProfilePath = "Assets/_Project/Settings/Rendering/BattlefieldVolumeProfile.asset";
        private const string LibraryPath = "Assets/_Project/Data/BattlefieldVisualLibrary.asset";
        private const string PanelSettingsPath = "Assets/_Project/UI/TacticalPanelSettings.asset";
        private const string SandbagModelPath = "Assets/ThirdParty/Props/Bags/Bags - Props for Interior/models/prefab/bags_1.prefab";
        private const string RubbleBigPrefabPath = "Assets/ThirdParty/Environment/RubbleAndDebrisSample/Prefabs/Rubble_Big_Sample.prefab";
        private const string DeadTreePrefabPath = "Assets/ThirdParty/Environment/PolylisedDesert/Prefabs/prefab_trees/dead_tree_f.prefab";

        [MenuItem("W/Build & Open Unit Test Arena")]
        public static void BuildAndOpenMenu()
        {
            Debug.Log(BuildArenaScene(openAfterBuild: true));
        }

        [MenuItem("W/Open Taierzhuang Main Battle")]
        public static void OpenMainBattleMenu()
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        public static string BuildArenaScene(bool openAfterBuild = false)
        {
            var prevScene = EditorSceneManager.GetActiveScene().path;
            var visualLibrary = AssetDatabase.LoadAssetAtPath<BattlefieldVisualLibrary>(LibraryPath);
            if (visualLibrary == null)
            {
                visualLibrary = TaierzhuangPrefabBuilder.BuildAllPrefabsAndLibrary(out _);
            }

            var cobbleMat = LoadMat("Comic_Cobble.mat");
            var earthMat = LoadMat("Comic_BattlefieldEarth.mat");
            var brickMat = LoadMat("Comic_GrayBrick.mat");
            var plasterMat = LoadMat("Comic_PlasterWall.mat");
            var ochreMat = LoadMat("Comic_PlasterWall_Ochre.mat");
            var roofMat = LoadMat("Comic_ChineseRoof.mat");
            var timberMat = LoadMat("Comic_ChineseTimber.mat");
            var curbMat = LoadMat("Comic_StoneCurb.mat");
            var windowMat = LoadMat("Comic_DarkWindow.mat");
            var sandbagMat = LoadMat("Comic_Sandbag.mat");
            var deadBarkMat = LoadMat("Mat_1938_DeadBark.mat");
            var skyboxMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Mat_TaierzhuangSky.mat");

            var sandbagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SandbagModelPath);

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

            // 主光与参考图一致：24° 低角暖金阳光 + 清晰接地阴影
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
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // 场地地表与无边界外延黄土 + 青石测试广场
            var mapRoot = new GameObject("UnitTestArenaMap").transform;
            var floor = CreateBox("ArenaGround", mapRoot, new Vector3(0f, -0.25f, 0f), new Vector3(110f, 0.5f, 90f), Vector3.zero, earthMat, keepCollider: true);
            CreateBox("ArenaOuterPlain", mapRoot, new Vector3(0f, -0.28f, 0f), new Vector3(420f, 0.5f, 420f), Vector3.zero, earthMat, keepCollider: false);

            var plazaMatPath = $"{ComicMatDir}/Inst_ArenaPlaza.mat";
            var plazaMat = AssetDatabase.LoadAssetAtPath<Material>(plazaMatPath);
            if (plazaMat == null)
            {
                plazaMat = new Material(cobbleMat);
                AssetDatabase.CreateAsset(plazaMat, plazaMatPath);
            }
            else
            {
                plazaMat.CopyPropertiesFromMaterial(cobbleMat);
            }
            plazaMat.SetTextureScale("_BaseMap", new Vector2(14f, 9f));
            EditorUtility.SetDirty(plazaMat);
            CreateBox("ArenaCobbleCourt", mapRoot, new Vector3(0f, 0.02f, 0f), new Vector3(58f, 0.04f, 36f), Vector3.zero, plazaMat, keepCollider: false);

            // 距离刻度线（0m 中线 + ±5m/±10m/±15m/±20m，方便直观测评步枪/机枪/坦克射程！）
            for (int x = -20; x <= 20; x += 5)
            {
                float thickness = x == 0 ? 0.22f : 0.11f;
                CreateBox($"RangeLine_{x}m", mapRoot, new Vector3(x, 0.05f, 0f), new Vector3(thickness, 0.02f, 22f), Vector3.zero, curbMat, keepCollider: false);
            }

            // 北侧背景两栋鲁南风化老屋与围墙+战损枯树（提供与正式战局完全一致的参照尺度与背景氛围！）
            BuildBackdropHouse("BackdropHouse_W", mapRoot, new Vector3(-13f, 0f, 21f), new Vector3(12f, 4.4f, 6.8f), plasterMat, brickMat, roofMat, timberMat, curbMat, windowMat);
            BuildBackdropHouse("BackdropHouse_E", mapRoot, new Vector3(13f, 0f, 21f), new Vector3(11.5f, 4.2f, 6.8f), ochreMat, brickMat, roofMat, timberMat, curbMat, windowMat);
            CreateBox("BackdropWallCenter", mapRoot, new Vector3(0f, 1.05f, 18.2f), new Vector3(14f, 2.1f, 0.45f), Vector3.zero, brickMat, keepCollider: false);
            CreateBox("BackdropWallCap", mapRoot, new Vector3(0f, 2.20f, 18.2f), new Vector3(14.3f, 0.22f, 0.70f), Vector3.zero, roofMat, keepCollider: false);

            PlaceBackdropTree("BackdropTree_L", mapRoot, new Vector3(-24f, 0f, 15.5f), 0.48f, 25f, true, deadBarkMat);
            PlaceBackdropTree("BackdropTree_R", mapRoot, new Vector3(24f, 0f, 16.0f), 0.44f, 140f, false, deadBarkMat);

            // 写实高模碎石瓦砾堆点缀背景墙角，与主战场同款写实 PBR 氛围
            var rubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RubbleBigPrefabPath);
            if (rubblePrefab != null)
            {
                Vector3[] rPos = { new(-18f, 0.02f, 15.5f), new(18f, 0.02f, 15.8f), new(-25f, 0.02f, -12f), new(25f, 0.02f, -12f) };
                for (int i = 0; i < rPos.Length; i++)
                {
                    var ri = Object.Instantiate(rubblePrefab, mapRoot);
                    ri.name = $"ArenaRubble_{i + 1}";
                    ri.transform.position = rPos[i];
                    ri.transform.rotation = Quaternion.Euler(0f, i * 75f, 0f);
                    ri.transform.localScale = Vector3.one * 0.72f;
                    foreach (var c in ri.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    ri.isStatic = true;
                }
            }

            // 动态可开关掩体（左右各一组重掩体沙袋 + 轻掩体弹药箱，默认关闭由测试场 UI 一键切换！）
            var coverRoot = new GameObject("DynamicArenaCovers").transform;
            coverRoot.SetParent(mapRoot, false);
            var covAHeavy = CreateArenaCover("CoverA_HeavySandbag", coverRoot, new Vector3(-6.5f, 0f, 0f), new Vector2(1f, 0f), CoverLevel.Heavy, sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            var covALight = CreateArenaCover("CoverA_LightCrates", coverRoot, new Vector3(-6.5f, 0f, 0f), new Vector2(1f, 0f), CoverLevel.Light, sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            var covBHeavy = CreateArenaCover("CoverB_HeavySandbag", coverRoot, new Vector3(6.5f, 0f, 0f), new Vector2(-1f, 0f), CoverLevel.Heavy, sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            var covBLight = CreateArenaCover("CoverB_LightCrates", coverRoot, new Vector3(6.5f, 0f, 0f), new Vector2(-1f, 0f), CoverLevel.Light, sandbagPrefab, visualLibrary.AmmoCratePrefab, sandbagMat, brickMat);
            covAHeavy.SetActive(false); covALight.SetActive(false);
            covBHeavy.SetActive(false); covBLight.SetActive(false);

            // 烘焙 NavMesh
            var navSurface = floor.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();

            // Cinemachine 自由俯仰/旋转/贴近缩放相机
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = 1 << 0;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<CinemachineBrain>();

            var rigGo = new GameObject("TacticalCameraRig");
            var rig = rigGo.AddComponent<TacticalCameraRig>();
            var impulse = rigGo.AddComponent<CinemachineImpulseSource>();
            var pivot = new GameObject("CameraFocusPivot").transform;
            pivot.SetParent(rigGo.transform, false);
            pivot.position = new Vector3(0f, 0.9f, 0f);

            var cmGo = new GameObject("CM_ArenaCamera");
            cmGo.transform.SetParent(rigGo.transform, false);
            cmGo.transform.position = new Vector3(0f, 10f, -16f);
            var cmCam = cmGo.AddComponent<CinemachineCamera>();
            cmCam.Priority = 10;
            cmCam.Lens.FieldOfView = 42f;
            cmCam.Follow = pivot;
            cmCam.LookAt = pivot;
            var cmFollow = cmGo.AddComponent<CinemachineFollow>();
            cmFollow.FollowOffset = new Vector3(0f, 9f, -16f);
            cmFollow.TrackerSettings.PositionDamping = new Vector3(0.25f, 0.25f, 0.25f);
            var cmAim = cmGo.AddComponent<CinemachineRotationComposer>();
            cmAim.Damping = new Vector2(0.18f, 0.18f);
            cmGo.AddComponent<CinemachineImpulseListener>();
            rig.Configure(pivot, cmCam, cmFollow, impulse);

            // EventSystem + Audio + VFX + Arena Controller + UI Toolkit HUD
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            new GameObject("BattlefieldAudio").AddComponent<BattlefieldAudio>();
            var vfxGo = new GameObject("BattleVfxManager");
            var vfx = vfxGo.AddComponent<BattleVfxManager>();
            var vfxSo = new SerializedObject(vfx);
            vfxSo.FindProperty("_visualLibrary").objectReferenceValue = visualLibrary;
            vfxSo.ApplyModifiedPropertiesWithoutUndo();

            var ctrlGo = new GameObject("UnitTestArenaController");
            var ctrl = ctrlGo.AddComponent<UnitTestArenaController>();
            ctrl.VisualLibrary = visualLibrary;
            ctrl.CoverAHeavy = covAHeavy;
            ctrl.CoverALight = covALight;
            ctrl.CoverBHeavy = covBHeavy;
            ctrl.CoverBLight = covBLight;

            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            var uiGo = new GameObject("UnitTestArenaHud");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var uiSo = new SerializedObject(uiDoc);
            uiSo.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            uiSo.ApplyModifiedPropertiesWithoutUndo();
            uiGo.AddComponent<UnitTestArenaHud>();

            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            // 确保两个场景均加入 Build Settings（支持游戏内一键切换！）
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true),
                new EditorBuildSettingsScene(ArenaScenePath, true)
            };
            AssetDatabase.SaveAssets();

            if (!openAfterBuild && !string.IsNullOrEmpty(prevScene) && prevScene != ArenaScenePath)
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            return $"ArenaSceneSaved={ArenaScenePath}, BuildScenes=2";
        }

        private static GameObject CreateArenaCover(
            string name, Transform parent, Vector3 pos, Vector2 fwd, CoverLevel level,
            GameObject sandbagPrefab, GameObject ammoCratePrefab, Material sandbagMat, Material brickMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var cw = root.AddComponent<CoverWallView>();
            cw.CoverLabel = level == CoverLevel.Heavy ? "沙袋重掩体" : "弹药箱轻掩体";
            cw.CoverLevel = level;
            cw.HalfExtents = new Vector2(0.65f, 3.2f);
            cw.ForwardNormal = fwd;
            cw.MaxIntegrity = level == CoverLevel.Heavy ? 240f : 120f;
            cw.DestroyedRubbleMaterial = brickMat;

            if (level == CoverLevel.Heavy && sandbagPrefab != null)
            {
                for (int i = -1; i <= 1; i++)
                {
                    var holder = new GameObject($"Bag_{i}");
                    holder.transform.SetParent(root.transform, false);
                    holder.transform.localPosition = new Vector3(0f, 0f, i * 1.9f);
                    holder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    var bag = Object.Instantiate(sandbagPrefab, holder.transform);
                    Vector3 s = new Vector3(0.76f, 1.38f, 0.48f);
                    bag.transform.localScale = s;
                    bag.transform.localPosition = new Vector3(-1.08f * s.x, 0.01f, -0.10f * s.z);
                    foreach (var c in bag.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    foreach (var r in bag.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = sandbagMat;
                }
            }
            else if (ammoCratePrefab != null)
            {
                for (int i = -1; i <= 1; i++)
                {
                    var crate = Object.Instantiate(ammoCratePrefab, root.transform);
                    crate.transform.localPosition = new Vector3(0f, 0f, i * 1.65f);
                    crate.transform.localScale = Vector3.one * 1.15f;
                    foreach (var c in crate.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                }
            }
            return root;
        }

        private static void BuildBackdropHouse(
            string name, Transform parent, Vector3 pos, Vector3 size,
            Material plasterMat, Material brickMat, Material roofMat, Material timberMat, Material stoneMat, Material windowMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.isStatic = true;

            CreateBox("Wall", root.transform, new Vector3(0f, size.y * 0.5f, 0f), size, Vector3.zero, plasterMat, false);
            CreateBox("Plinth", root.transform, new Vector3(0f, 0.24f, 0f), new Vector3(size.x + 0.34f, 0.48f, size.z + 0.34f), Vector3.zero, stoneMat, false);
            CreateBox("BrickWainscot3D", root.transform, new Vector3(0f, size.y * 0.17f + 0.20f, 0f), new Vector3(size.x + 0.10f, size.y * 0.34f, size.z + 0.10f), Vector3.zero, brickMat, false);
            CreateBox("BeamTop", root.transform, new Vector3(0f, size.y - 0.16f, 0f), new Vector3(size.x + 0.6f, 0.24f, size.z + 0.6f), Vector3.zero, timberMat, false);
            float zFace = -(size.z * 0.5f + 0.04f);
            CreateBox("Door", root.transform, new Vector3(0f, 1.25f, zFace), new Vector3(1.4f, 2.2f, 0.14f), Vector3.zero, windowMat, false);
            CreateBox("WinL", root.transform, new Vector3(-size.x * 0.30f, 2.3f, zFace), new Vector3(1.2f, 1.2f, 0.14f), Vector3.zero, windowMat, false);
            CreateBox("WinR", root.transform, new Vector3(size.x * 0.30f, 2.3f, zFace), new Vector3(1.2f, 1.2f, 0.14f), Vector3.zero, windowMat, false);
            CreateBox("RoofS", root.transform, new Vector3(0f, size.y + 0.85f, -size.z * 0.26f), new Vector3(size.x + 1.1f, 0.26f, size.z * 0.64f), new Vector3(26f, 0f, 0f), roofMat, false);
            CreateBox("RoofN", root.transform, new Vector3(0f, size.y + 0.85f, size.z * 0.26f), new Vector3(size.x + 1.1f, 0.26f, size.z * 0.64f), new Vector3(-26f, 0f, 0f), roofMat, false);
            CreateBox("Ridge", root.transform, new Vector3(0f, size.y + 1.50f, 0f), new Vector3(size.x + 1.2f, 0.30f, 0.40f), Vector3.zero, stoneMat, false);
        }

        private static void PlaceBackdropTree(string name, Transform parent, Vector3 pos, float scale, float yaw, bool variantA, Material barkMat)
        {
            var deadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DeadTreePrefabPath);
            if (deadPrefab != null)
            {
                var inst = Object.Instantiate(deadPrefab, parent);
                inst.name = name;
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = Vector3.one * scale;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = barkMat;
                inst.isStatic = true;
                return;
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(variantA ? TaierzhuangHistoricalMeshAuthor.WarTornTreeAMeshPath : TaierzhuangHistoricalMeshAuthor.WarTornTreeBMeshPath);
            if (mesh == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * (scale * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = barkMat;
            go.isStatic = true;
        }

        private static Material LoadMat(string fileName) => AssetDatabase.LoadAssetAtPath<Material>($"{ComicMatDir}/{fileName}");

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }
    }
}
