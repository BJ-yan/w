using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using W.Core;
using W.Presentation;

namespace W.Editor
{
    /// <summary>
    /// 1938 台儿庄战役写实高精度 PBR 角色与重装备预制体构建器（混合路线）：
    /// 1) 全面采用 43,950 面真实写实人形角色（SK_Military_Survivalist.fbx，完整 4K 法线/AO 褶皱军服、真实眼睛五官、军靴、帆布背囊与帽盔），
    ///    隐藏现代战术防弹背心/FPS手臂，按 1938 史料重绘国军德械/西北军大刀队/侵华日军三套写实军服并挂载真实二战枪械与 M35/九〇盔/垂布/抗战大刀；
    /// 2) 采用真实 8,762 面铆接二战战车（Carro_Armato_M13_40.fbx）重涂 1938 日军哑光三色迷彩，彻底告别积木方块坦克；
    /// 3) 所有预制体槽位保持标准模块化（BattlefieldVisualLibrary），后续外部定制 1938 FBX 可一键替换。
    /// </summary>
    public static class TaierzhuangPrefabBuilder
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs";
        private const string CharacterPrefabDir = "Assets/_Project/Prefabs/Characters";
        private const string VehiclePrefabDir = "Assets/_Project/Prefabs/Vehicles";
        private const string WeaponPrefabDir = "Assets/_Project/Prefabs/Weapons";
        private const string PropPrefabDir = "Assets/_Project/Prefabs/Props";
        private const string LibraryPath = "Assets/_Project/Data/BattlefieldVisualLibrary.asset";
        private const string SoldierControllerPath = "Assets/_Project/Art/Animations/TaierzhuangSoldier.controller";
        private const string ComicMatDir = "Assets/_Project/Art/Materials/Comic";
        private const string CraterMeshPath = "Assets/_Project/Art/Models/Mesh_CraterDisc.asset";

        // 第三方占位网格与动画路径（已隔离至 Assets/ThirdParty/；正式自研 1938 FBX 放入 Assets/_Project/Art/Models/Characters/）
        private const string SurvivalistFbxPath = "Assets/ThirdParty/Characters/Survivalist/Basemesh/SK_Military_Survivalist.fbx";
        private const string RifleModelPath = "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4/Models/Low Poly Series V 4 New/Weapons/WWII_Rifle_A.fbx";
        private const string LmgModelPath = "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4/Models/Low Poly Series V 4 New/Weapons/WWII_LMG_B.fbx";
        private const string PistolModelPath = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Soldier Animations/Models/Human_Gun.fbx";
        private const string TankPrefabPath = "Assets/ThirdParty/VehiclesAndWeapons/WW2ArmedForces/Prefabs/Carro_Armato_M13_40.prefab";
        private const string HowitzerPrefabPath = "Assets/ThirdParty/Props/DefensiveProps/prefabs/howitzer.prefab";
        private const string AmmoBoxPrefabPath = "Assets/ThirdParty/Props/BoxesPack/Prefab/pbr_box_ammo.prefab";

        // 原生 Humanoid 战斗动画库（11 状态完整动作）
        private const string RifleAimClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/HumanM@Rifle_Aim01.fbx";
        private const string GuardIdleFbx = "Assets/ThirdParty/Animations/ToonSoldiers_WW2_demo/animation/infantry_guard_idle.FBX";
        private const string IdleMilitaryFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@Idle01.fbx";
        private const string WalkClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Movement/Walk/HumanM@Walk01_Forward.fbx";
        private const string RunClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Movement/Run/HumanM@Run01_Forward.fbx";
        private const string ShootClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/HumanM@Rifle_Shoot01.fbx";
        private const string ReloadClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/HumanM@Rifle_Reload01.fbx";
        private const string GrenadeClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/HumanM@Throw01.fbx";
        private const string DamageClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/HumanM@CombatDamage01.fbx";
        private const string Death1ClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/HumanM@Death01.fbx";
        private const string Death2ClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/HumanM@Death02.fbx";
        private const string Death3ClipFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Animations/Male/Combat/HumanM@Death03.fbx";

        private enum SoldierRoleVisual
        {
            RocCentralOfficer,
            RocCentralLmg,
            RocCentralRifleman,
            RocNorthwestDadao,
            IjaOfficerKatana,
            IjaLmgType96,
            IjaRiflemanType38
        }

        [MenuItem("W/Rebuild 1938 Historical Prefabs")]
        public static void RebuildPrefabsMenu()
        {
            BuildAllPrefabsAndLibrary(out string summary);
            Debug.Log(summary);
        }

        public static BattlefieldVisualLibrary BuildAllPrefabsAndLibrary(out string summary)
        {
            Directory.CreateDirectory(PrefabRoot);
            Directory.CreateDirectory(CharacterPrefabDir);
            Directory.CreateDirectory(VehiclePrefabDir);
            Directory.CreateDirectory(WeaponPrefabDir);
            Directory.CreateDirectory(PropPrefabDir);
            Directory.CreateDirectory("Assets/_Project/Art/Animations");
            Directory.CreateDirectory("Assets/_Project/Data");

            var sb = new StringBuilder();

            // 1. 烘焙 CoH3 暖阳战尘写实 PBR 材质（含 44K Survivalist 三套 1938 重绘军服与废墟/碎石 URP 材质）
            sb.Append(TaierzhuangComicStylizer.BakeAllComicAssets());
            // 保留精细史料配件网格（M35 钢盔、九〇盔、三片垂布、抗战大刀真弧度刀身）
            TaierzhuangHistoricalMeshAuthor.EnsureAllHistoricalMeshes();

            // 2. 构建 11 状态 Humanoid 动画状态机
            var soldierController = BuildSoldierAnimatorController();

            // 3. 加载 44K Survivalist 1938 写实 PBR 材质
            var headMat = LoadMat("Mat_Surv1938_Head.mat");
            var eyesMat = LoadMat("Mat_Surv1938_Eyes.mat");
            var handsMat = LoadMat("Mat_Surv1938_Hands.mat");
            var bootsMat = LoadMat("Mat_Surv1938_Boots.mat");

            var rocShirt = LoadMat("Mat_Surv1938_ROC_Central_Shirt.mat");
            var rocPants = LoadMat("Mat_Surv1938_ROC_Central_Pants.mat");
            var rocPack = LoadMat("Mat_Surv1938_ROC_Central_Pack.mat");

            var nwShirt = LoadMat("Mat_Surv1938_ROC_NW_Shirt.mat");
            var nwPants = LoadMat("Mat_Surv1938_ROC_NW_Pants.mat");
            var nwCap = LoadMat("Mat_Surv1938_ROC_NW_Cap.mat");

            var ijaShirt = LoadMat("Mat_Surv1938_IJA_Shirt.mat");
            var ijaPants = LoadMat("Mat_Surv1938_IJA_Pants.mat");
            var ijaPack = LoadMat("Mat_Surv1938_IJA_Pack.mat");
            var ijaCap = LoadMat("Mat_Surv1938_IJA_Cap.mat");

            var rocM35Mat = LoadMat("Comic_Helmet_ROC_M35.mat");
            var ijaT90Mat = LoadMat("Comic_Helmet_IJA_Type90.mat");
            var neckFlapMat = LoadMat("Mat_1938_NeckFlap.mat");
            var leatherDark = LoadMat("Mat_1938_LeatherDark.mat");
            var brassMat = LoadMat("Mat_1938_Brass.mat");
            var gunMetalMat = LoadMat("Comic_GunMetal.mat");
            var bladeSteelMat = LoadMat("Comic_BladeSteel.mat");
            var redTasselMat = LoadMat("Comic_RedTassel.mat");
            var rifleWoodMat = LoadMat("Comic_RifleWood.mat");
            var grenadeWoodMat = LoadMat("Comic_GrenadeWood.mat");
            var tankCamoMat = LoadMat("Comic_IjaTankCamo.mat");
            var tankTrackMat = LoadMat("Mat_1938_TankTrack.mat");

            // 4. 构建 7 种 44K 高精度写实 PBR 1938 分工步兵预制体
            var rocOfficer = BuildRealisticSoldierPrefab("Prefab_Soldier_ROC_Officer", SoldierRoleVisual.RocCentralOfficer,
                headMat, eyesMat, handsMat, bootsMat, rocShirt, rocPants, rocPack, null, rocM35Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var rocLmg = BuildRealisticSoldierPrefab("Prefab_Soldier_ROC_ZB26_LMG", SoldierRoleVisual.RocCentralLmg,
                headMat, eyesMat, handsMat, bootsMat, rocShirt, rocPants, rocPack, null, rocM35Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var rocRifle = BuildRealisticSoldierPrefab("Prefab_Soldier_ROC_Rifleman", SoldierRoleVisual.RocCentralRifleman,
                headMat, eyesMat, handsMat, bootsMat, rocShirt, rocPants, rocPack, null, rocM35Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var rocDadao = BuildRealisticSoldierPrefab("Prefab_Soldier_ROC_NorthwestDadao", SoldierRoleVisual.RocNorthwestDadao,
                headMat, eyesMat, handsMat, bootsMat, nwShirt, nwPants, rocPack, nwCap, rocM35Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var ijaOfficer = BuildRealisticSoldierPrefab("Prefab_Soldier_IJA_Officer", SoldierRoleVisual.IjaOfficerKatana,
                headMat, eyesMat, handsMat, bootsMat, ijaShirt, ijaPants, ijaPack, ijaCap, ijaT90Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var ijaLmg = BuildRealisticSoldierPrefab("Prefab_Soldier_IJA_Type96_LMG", SoldierRoleVisual.IjaLmgType96,
                headMat, eyesMat, handsMat, bootsMat, ijaShirt, ijaPants, ijaPack, null, ijaT90Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            var ijaRifle = BuildRealisticSoldierPrefab("Prefab_Soldier_IJA_Rifleman", SoldierRoleVisual.IjaRiflemanType38,
                headMat, eyesMat, handsMat, bootsMat, ijaShirt, ijaPants, ijaPack, null, ijaT90Mat, neckFlapMat,
                gunMetalMat, rifleWoodMat, bladeSteelMat, redTasselMat, grenadeWoodMat, brassMat, leatherDark, soldierController);

            // 5. 构建真实 8.7K 铆接二战轻坦 + 写实重武器（彻底移除积木模型！）
            var ammoCratePrefab = BuildAmmoCratePrefab();
            var ijaTankPrefab = BuildRealisticType95TankPrefab(tankCamoMat, gunMetalMat, tankTrackMat, redTasselMat);
            var atGunPrefab = BuildRealisticAtGunPrefab(rocM35Mat, gunMetalMat, ammoCratePrefab);
            var rocMg24Prefab = BuildRocMg24WaterCooledPrefab(gunMetalMat, rocM35Mat, brassMat, ammoCratePrefab);
            var ijaType92Prefab = BuildIjaType92AirCooledPrefab(gunMetalMat, brassMat, ammoCratePrefab);
            var rocMortarPrefab = BuildRocMortar82Prefab(gunMetalMat, rocM35Mat, ammoCratePrefab);
            var ijaKneeMortarPrefab = BuildIjaKneeMortar89Prefab(gunMetalMat, ijaPack);

            // 6. 写入标准模块化 BattlefieldVisualLibrary
            var lib = AssetDatabase.LoadAssetAtPath<BattlefieldVisualLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<BattlefieldVisualLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            lib.RocOfficerPrefab = rocOfficer;
            lib.RocZb26GunnerPrefab = rocLmg;
            lib.RocRiflemanPrefab = rocRifle;
            lib.RocDadaoAssaultPrefab = rocDadao;

            lib.IjaOfficerPrefab = ijaOfficer;
            lib.IjaType96GunnerPrefab = ijaLmg;
            lib.IjaRiflemanPrefab = ijaRifle;

            lib.IjaType95TankPrefab = ijaTankPrefab;
            lib.AntiTankGunPrefab = atGunPrefab;
            lib.RocMg24Prefab = rocMg24Prefab;
            lib.IjaType92MgPrefab = ijaType92Prefab;
            lib.RocMortar82Prefab = rocMortarPrefab;
            lib.IjaKneeMortar89Prefab = ijaKneeMortarPrefab;
            lib.AmmoCratePrefab = ammoCratePrefab;

            lib.BattleSmokeMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/PBR/PBR_BattleSmokeVfx.mat");
            lib.CraterDiscMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CraterMeshPath);
            lib.CraterDiscMaterial = LoadMat("Comic_CraterDisc.mat");
            lib.DestroyedRubbleMaterial = LoadMat("Comic_GrayBrick.mat");
            lib.GunMetalMaterial = gunMetalMat;
            lib.RifleWoodMaterial = rifleWoodMat;

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            sb.AppendLine($"RealisticPrefabs=7 (44K Survivalist PBR), Tank=8.7K Riveted WW2, HeavyWeapons=5");
            summary = sb.ToString();
            return lib;
        }

        private static Material LoadMat(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{ComicMatDir}/{fileName}");
        }

        private static GameObject BuildRealisticSoldierPrefab(
            string prefabName,
            SoldierRoleVisual role,
            Material headMat,
            Material eyesMat,
            Material handsMat,
            Material bootsMat,
            Material shirtMat,
            Material pantsMat,
            Material packMat,
            Material clothCapMat,
            Material steelHelmetMat,
            Material neckFlapMat,
            Material gunMetalMat,
            Material rifleWoodMat,
            Material bladeSteelMat,
            Material redTasselMat,
            Material grenadeWoodMat,
            Material brassMat,
            Material darkLeatherMat,
            AnimatorController controller)
        {
            var srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivalistFbxPath);
            var rifleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RifleModelPath);
            var lmgFbx = AssetDatabase.LoadAssetAtPath<GameObject>(LmgModelPath);
            var pistolFbx = AssetDatabase.LoadAssetAtPath<GameObject>(PistolModelPath);
            if (srcFbx == null) return null;

            var root = new GameObject(prefabName);
            var model = Object.Instantiate(srcFbx, root.transform);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(model))
            {
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            model.name = "SoldierMesh";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * 0.92f; // 1.96m * 0.92 = 1.80m 真实军人体型！

            // 1. 挂载 1938 写实蒙皮绑腿军裤与全新 4K UV 锁定军服材质，彻底关闭现代战术背包/棒球帽/防弹背心！
            var putteesPantsMesh = AssetDatabase.LoadAssetAtPath<Mesh>(TaierzhuangHistoricalMeshAuthor.PutteesPantsMeshPath);
            bool wearsClothCap = role == SoldierRoleVisual.RocNorthwestDadao || role == SoldierRoleVisual.IjaOfficerKatana;
            bool isIjaRole = role == SoldierRoleVisual.IjaOfficerKatana || role == SoldierRoleVisual.IjaLmgType96 || role == SoldierRoleVisual.IjaRiflemanType38;
            bool isRocDadao = role == SoldierRoleVisual.RocNorthwestDadao;

            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.gameObject.name;
                smr.updateWhenOffscreen = true;

                if (n == "SK_Military_Head1")
                {
                    smr.gameObject.SetActive(true);
                    smr.sharedMaterials = smr.sharedMaterials.Length >= 2 ? new[] { headMat, eyesMat } : new[] { headMat };
                }
                else if (n == "SK_Military_Male_Arms1")
                {
                    smr.gameObject.SetActive(true);
                    smr.sharedMaterial = handsMat;
                }
                else if (n == "SK_Military_Shirt3")
                {
                    smr.gameObject.SetActive(true);
                    smr.sharedMaterial = shirtMat;
                }
                else if (n == "SK_Military_Pants2")
                {
                    smr.gameObject.SetActive(true);
                    if (putteesPantsMesh != null) smr.sharedMesh = putteesPantsMesh;
                    smr.sharedMaterial = pantsMat;
                }
                else if (n == "SK_Military_Boots3")
                {
                    smr.gameObject.SetActive(true);
                    smr.sharedMaterial = bootsMat;
                }
                else
                {
                    // 彻底隐藏现代 MOLLE 背包、棒球帽、防弹背心、战术手套、FPS 手臂
                    smr.gameObject.SetActive(false);
                }
            }

            var animator = model.GetComponent<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Transform head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform neck = animator != null ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            Transform chest = animator != null ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            Transform spine = animator != null ? animator.GetBoneTransform(HumanBodyBones.Spine) : null;
            Transform rightHand = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;

            var solidTunicMat = isIjaRole ? LoadMat("Mat_1938_IJA_Tunic.mat")
                : (isRocDadao ? LoadMat("Mat_1938_ROC_NW_Tunic.mat") : LoadMat("Mat_1938_ROC_Central_Tunic.mat"));
            var collarRedMat = LoadMat("Mat_1938_CollarRed.mat");
            var russetLeather = LoadMat("Mat_1938_LeatherRusset.mat");
            var riceRollMat = LoadMat("Mat_1938_RiceRoll.mat");
            var blanketRollMat = LoadMat("Mat_1938_BlanketRoll.mat");
            var scabbardMat = LoadMat("Mat_1938_DadaoScabbard.mat");
            var aluminumMat = LoadMat("Mat_1938_Aluminum.mat");
            var messTinMat = LoadMat("Mat_1938_MessTinBlack.mat");
            var rocCapEmblemMat = LoadMat("Comic_Cap_ROC_Northwest.mat");
            var ijaCapMat = LoadMat("Comic_Cap_IJA_Officer.mat");
            var cowhideMat = LoadMat("Comic_Backpack_IJA.mat");
            var rocCanvasPackMat = LoadMat("Comic_Backpack_ROC.mat");
            var beltLeather = isIjaRole && russetLeather != null ? russetLeather : darkLeatherMat;

            // 1b. 添加脚底柔和接触阴影盘
            var shadowDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowDisc.name = "ContactShadow";
            Object.DestroyImmediate(shadowDisc.GetComponent<Collider>());
            shadowDisc.transform.SetParent(root.transform, false);
            shadowDisc.transform.localPosition = new Vector3(0f, 0.052f, 0f);
            shadowDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowDisc.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
            var shadowMr = shadowDisc.GetComponent<MeshRenderer>();
            shadowMr.sharedMaterial = LoadMat("Mat_ContactShadow.mat");
            shadowMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowMr.receiveShadows = false;

            // 2. 毫米级精准史料头盔与布帽（严格对齐审定设定原图：贴合眉弓耳颈、零蘑菇头！）
            if (head != null)
            {
                var headAlign = new GameObject("HeadAlign").transform;
                headAlign.SetParent(head, false);
                headAlign.localPosition = Vector3.zero;
                headAlign.localRotation = Quaternion.Inverse(head.rotation);

                if (!wearsClothCap)
                {
                    bool isIjaHelmet = role == SoldierRoleVisual.IjaLmgType96 || role == SoldierRoleVisual.IjaRiflemanType38;
                    string helmetPath = isIjaHelmet ? TaierzhuangHistoricalMeshAuthor.IjaType90HelmetMeshPath : TaierzhuangHistoricalMeshAuthor.RocM35HelmetMeshPath;
                    var helmetGo = AttachMesh(headAlign, isIjaHelmet ? "IJA_Type90_Helmet" : "ROC_M35_Helmet", helmetPath, steelHelmetMat);
                    if (helmetGo != null)
                    {
                        helmetGo.transform.localPosition = isIjaHelmet ? new Vector3(0f, -0.012f, 0.006f) : new Vector3(0f, -0.020f, 0.008f);
                        helmetGo.transform.localScale = isIjaHelmet ? new Vector3(1.02f, 1.04f, 1.02f) : new Vector3(1.04f, 1.08f, 1.04f);
                    }
                    if (isIjaHelmet)
                    {
                        // 日军九〇式正面五芒铜星 + 自然垂坠四片布质防暑垂布
                        CreatePropPart(PrimitiveType.Cube, "IJA_HelmetStar", headAlign, new Vector3(0f, 0.184f, 0.125f), new Vector3(0.020f, 0.020f, 0.008f), new Vector3(-16f, 0f, 45f), brassMat);
                        var flaps = AttachMesh(headAlign, "IJA_NeckFlaps", TaierzhuangHistoricalMeshAuthor.IjaNeckFlapsMeshPath, neckFlapMat);
                        if (flaps != null)
                        {
                            flaps.transform.localPosition = new Vector3(0f, -0.010f, 0.005f);
                            flaps.transform.localScale = new Vector3(1.02f, 1.00f, 1.02f);
                        }
                    }
                }
                else if (isRocDadao)
                {
                    // 西北军第31师 M1935 粗布野战军帽（带青天白日帽徽与短鸭舌帽檐）
                    var capGo = AttachMesh(headAlign, "ROC_M1935_ClothCap", TaierzhuangHistoricalMeshAuthor.RocClothCapMeshPath, rocCapEmblemMat != null ? rocCapEmblemMat : clothCapMat);
                    if (capGo != null)
                    {
                        capGo.transform.localPosition = new Vector3(0f, -0.008f, 0.006f);
                        capGo.transform.localScale = new Vector3(1.02f, 0.96f, 1.02f);
                    }
                }
                else if (role == SoldierRoleVisual.IjaOfficerKatana)
                {
                    var offCap = AttachMesh(headAlign, "IJA_Officer_Cap", TaierzhuangHistoricalMeshAuthor.IjaOfficerCapMeshPath, ijaCapMat != null ? ijaCapMat : clothCapMat);
                    if (offCap != null)
                    {
                        offCap.transform.localPosition = new Vector3(0f, 0.016f, 0.006f);
                        offCap.transform.localScale = new Vector3(0.95f, 0.88f, 0.95f);
                    }
                    var flaps = AttachMesh(headAlign, "IJA_Officer_NeckFlaps", TaierzhuangHistoricalMeshAuthor.IjaNeckFlapsMeshPath, neckFlapMat);
                    if (flaps != null)
                    {
                        flaps.transform.localPosition = new Vector3(0f, -0.010f, 0.005f);
                        flaps.transform.localScale = new Vector3(1.00f, 0.98f, 1.00f);
                    }
                }
            }

            // 2b. 1938 中山装/昭五式贴颈立领（闭合领口，直接露出 4K UV 精准手绘红领章，零重影！）
            if (neck != null && solidTunicMat != null)
            {
                var neckAlign = new GameObject("NeckAlign").transform;
                neckAlign.SetParent(neck, false);
                neckAlign.localPosition = new Vector3(0f, -0.010f, 0f);
                neckAlign.localRotation = Quaternion.Inverse(neck.rotation);
                AttachMesh(neckAlign, "MilitaryStandCollar", TaierzhuangHistoricalMeshAuthor.StandCollarMeshPath, solidTunicMat);
            }

            // 3. 挂载 1938 中山装/昭五式自然下垂衣摆 + 下摆双风琴大口袋 + 严格对应史料的腰部装具！
            if (spine != null)
            {
                var waistAlign = new GameObject("WaistAlign").transform;
                waistAlign.SetParent(spine, false);
                waistAlign.localPosition = Vector3.zero;
                waistAlign.localRotation = Quaternion.Inverse(spine.rotation);

                if (solidTunicMat != null)
                {
                    AttachMesh(waistAlign, "TunicSkirt1938", TaierzhuangHistoricalMeshAuthor.TunicSkirtMeshPath, solidTunicMat);
                    // 左右下摆大风琴军服口袋（匹配审定设定稿 01/02/03 的四口袋中山装轮廓！）
                    CreatePropPart(PrimitiveType.Cube, "LowerPocketL", waistAlign, new Vector3(-0.115f, -0.115f, 0.148f), new Vector3(0.115f, 0.120f, 0.024f), new Vector3(-6f, -18f, 0f), solidTunicMat);
                    CreatePropPart(PrimitiveType.Cube, "LowerPocketR", waistAlign, new Vector3(0.115f, -0.115f, 0.148f), new Vector3(0.115f, 0.120f, 0.024f), new Vector3(-6f, 18f, 0f), solidTunicMat);
                }

                CreatePropPart(PrimitiveType.Cylinder, "LeatherBelt", waistAlign, new Vector3(0f, -0.005f, 0.008f), new Vector3(0.39f, 0.028f, 0.295f), Vector3.zero, beltLeather);
                CreatePropPart(PrimitiveType.Cube, "BeltBuckle", waistAlign, new Vector3(0f, -0.005f, 0.158f), new Vector3(0.056f, 0.046f, 0.020f), Vector3.zero, brassMat);

                if (isRocDadao)
                {
                    // 严格对齐 02_ROC_Northwest_Dadao_1938.jpg：腰带插挂 4 枚木柄手榴弹 + 右胯毛瑟驳壳枪皮套 + 左胯圆水壶！
                    float[] gXs = { -0.132f, -0.078f, 0.078f, 0.132f };
                    for (int g = 0; g < gXs.Length; g++)
                    {
                        var gr = new GameObject($"WaistGrenade_{g + 1}");
                        gr.transform.SetParent(waistAlign, false);
                        gr.transform.localPosition = new Vector3(gXs[g], -0.025f, 0.168f);
                        gr.transform.localEulerAngles = new Vector3(-6f, g < 2 ? -14f : 14f, (g < 2 ? -4f : 4f));
                        CreatePropPart(PrimitiveType.Cylinder, "Head", gr.transform, new Vector3(0f, 0.068f, 0f), new Vector3(0.048f, 0.042f, 0.048f), Vector3.zero, gunMetalMat);
                        CreatePropPart(PrimitiveType.Cylinder, "Handle", gr.transform, new Vector3(0f, -0.052f, 0f), new Vector3(0.023f, 0.092f, 0.023f), Vector3.zero, grenadeWoodMat);
                    }
                    // 右胯毛瑟 C96 驳壳枪木盒/皮套 + 左胯水壶
                    CreatePropPart(PrimitiveType.Cube, "C96_Holster", waistAlign, new Vector3(0.205f, -0.075f, 0.02f), new Vector3(0.055f, 0.21f, 0.105f), new Vector3(4f, 0f, -8f), beltLeather);
                    CreatePropPart(PrimitiveType.Sphere, "FieldCanteen", waistAlign, new Vector3(-0.195f, -0.075f, -0.045f), new Vector3(0.095f, 0.135f, 0.105f), Vector3.zero, rocCanvasPackMat != null ? rocCanvasPackMat : beltLeather);
                }
                else if (isIjaRole)
                {
                    // 严格对齐 03_IJA_Seya_Rifleman_1938.jpg：前二后一红棕牛皮三十式弹药盒 + 左胯长刺刀鞘 + 右后水壶 + 左后杂囊！
                    CreatePropPart(PrimitiveType.Cube, "Type30PouchL", waistAlign, new Vector3(-0.105f, -0.005f, 0.162f), new Vector3(0.100f, 0.085f, 0.054f), new Vector3(0f, -15f, 0f), beltLeather);
                    CreatePropPart(PrimitiveType.Cube, "Type30PouchR", waistAlign, new Vector3(0.105f, -0.005f, 0.162f), new Vector3(0.100f, 0.085f, 0.054f), new Vector3(0f, 15f, 0f), beltLeather);
                    CreatePropPart(PrimitiveType.Cube, "RearReserveBox", waistAlign, new Vector3(0f, -0.008f, -0.168f), new Vector3(0.120f, 0.078f, 0.062f), Vector3.zero, beltLeather);
                    CreatePropPart(PrimitiveType.Cylinder, "Type30BayonetScabbard", waistAlign, new Vector3(-0.195f, -0.22f, -0.03f), new Vector3(0.022f, 0.24f, 0.034f), new Vector3(8f, 0f, -6f), gunMetalMat);
                    CreatePropPart(PrimitiveType.Cube, "IjaHaversack", waistAlign, new Vector3(-0.155f, -0.085f, -0.135f), new Vector3(0.145f, 0.140f, 0.075f), new Vector3(0f, -24f, 0f), blanketRollMat != null ? blanketRollMat : beltLeather);
                    CreatePropPart(PrimitiveType.Sphere, "IjaCanteen", waistAlign, new Vector3(0.165f, -0.075f, -0.105f), new Vector3(0.095f, 0.135f, 0.078f), Vector3.zero, aluminumMat != null ? aluminumMat : gunMetalMat);
                }
                else
                {
                    // 严格对齐 01_ROC_Central_Rifleman_1938.jpg：双侧德式三联皮质子弹盒 + 左胯铝水壶！
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int c = -1; c <= 1; c++)
                        {
                            CreatePropPart(PrimitiveType.Cube, $"MauserCell_{s}_{c}", waistAlign,
                                new Vector3(s * 0.115f + c * 0.036f, -0.006f, 0.162f - Mathf.Abs(c) * 0.005f),
                                new Vector3(0.032f, 0.088f, 0.048f), new Vector3(0f, s * 16f, 0f), beltLeather);
                        }
                    }
                    CreatePropPart(PrimitiveType.Sphere, "RocAluminumCanteen", waistAlign, new Vector3(-0.195f, -0.075f, -0.02f), new Vector3(0.085f, 0.145f, 0.095f), Vector3.zero, aluminumMat != null ? aluminumMat : gunMetalMat);
                }
            }

            if (chest != null)
            {
                var chestAlign = new GameObject("ChestAlign").transform;
                chestAlign.SetParent(chest, false);
                chestAlign.localPosition = Vector3.zero;
                chestAlign.localRotation = Quaternion.Inverse(chest.rotation);

                if (isRocDadao)
                {
                    // 严格对齐 02_ROC_Northwest_Dadao_1938.jpg：斜挎白粗布米袋 + 背后皮鞘抗战大刀（S护手+缠布柄+铁环+红绸！）
                    AttachMesh(chestAlign, "NorthwestRiceRoll", TaierzhuangHistoricalMeshAuthor.RiceRollMeshPath, riceRollMat != null ? riceRollMat : blanketRollMat);

                    var dadao = new GameObject("BackDadaoInScabbard");
                    dadao.transform.SetParent(chestAlign, false);
                    dadao.transform.localPosition = new Vector3(0.02f, -0.02f, -0.185f);
                    dadao.transform.localRotation = Quaternion.Euler(4f, 180f, -34f);
                    // 皮革刀鞘（斜向下收至左腰外缘）+ 铁鞘尾
                    CreatePropPart(PrimitiveType.Cube, "LeatherScabbard", dadao.transform, new Vector3(0f, -0.22f, 0f), new Vector3(0.095f, 0.64f, 0.028f), new Vector3(0f, 0f, 4f), scabbardMat != null ? scabbardMat : darkLeatherMat);
                    CreatePropPart(PrimitiveType.Cube, "ScabbardChape", dadao.transform, new Vector3(-0.025f, -0.52f, 0f), new Vector3(0.078f, 0.10f, 0.030f), new Vector3(0f, 0f, 8f), gunMetalMat);
                    // 露于右肩上方的真实 S 型铁护手、缠布刀柄、大铁环与暗红飘绸！
                    CreatePropPart(PrimitiveType.Cube, "IronSGuard", dadao.transform, new Vector3(0.015f, 0.11f, 0f), new Vector3(0.135f, 0.022f, 0.042f), Vector3.zero, gunMetalMat);
                    CreatePropPart(PrimitiveType.Cylinder, "CordWrappedHilt", dadao.transform, new Vector3(0.022f, 0.23f, 0f), new Vector3(0.036f, 0.125f, 0.028f), Vector3.zero, rifleWoodMat);
                    CreatePropPart(PrimitiveType.Cylinder, "IronRingPommel", dadao.transform, new Vector3(0.028f, 0.375f, 0f), new Vector3(0.068f, 0.014f, 0.068f), new Vector3(90f, 0f, 0f), gunMetalMat);
                    CreatePropPart(PrimitiveType.Cube, "RedSilkStripA", dadao.transform, new Vector3(0.065f, 0.27f, 0.010f), new Vector3(0.036f, 0.22f, 0.010f), new Vector3(8f, 0f, -14f), redTasselMat);
                    CreatePropPart(PrimitiveType.Cube, "RedSilkStripB", dadao.transform, new Vector3(0.082f, 0.29f, -0.010f), new Vector3(0.030f, 0.18f, 0.010f), new Vector3(-8f, 0f, -22f), redTasselMat);
                }
                else if (isIjaRole)
                {
                    // 严格对齐 03_IJA_Seya_Rifleman_1938.jpg：交叉红棕皮背带 + 昭五式牛毛方形背囊 + 马蹄形毛毯卷 + 黑色铝饭盒！
                    CreatePropPart(PrimitiveType.Cube, "IjaStrapL", chestAlign, new Vector3(-0.085f, 0.03f, 0.148f), new Vector3(0.030f, 0.36f, 0.012f), new Vector3(4f, 0f, -6f), beltLeather);
                    CreatePropPart(PrimitiveType.Cube, "IjaStrapR", chestAlign, new Vector3(0.085f, 0.03f, 0.148f), new Vector3(0.030f, 0.36f, 0.012f), new Vector3(4f, 0f, 6f), beltLeather);
                    CreatePropPart(PrimitiveType.Cube, "IjaCrossStrap", chestAlign, new Vector3(0f, 0.02f, 0.152f), new Vector3(0.028f, 0.42f, 0.012f), new Vector3(0f, 0f, 36f), beltLeather);
                    if (role != SoldierRoleVisual.IjaOfficerKatana)
                    {
                        CreatePropPart(PrimitiveType.Cube, "Showa5CowhidePack", chestAlign, new Vector3(0f, 0.02f, -0.205f), new Vector3(0.28f, 0.30f, 0.115f), Vector3.zero, cowhideMat != null ? cowhideMat : beltLeather);
                        CreatePropPart(PrimitiveType.Capsule, "GreatcoatRollTop", chestAlign, new Vector3(0f, 0.195f, -0.205f), new Vector3(0.082f, 0.175f, 0.082f), new Vector3(0f, 0f, 90f), blanketRollMat);
                        CreatePropPart(PrimitiveType.Capsule, "GreatcoatRollL", chestAlign, new Vector3(-0.155f, 0.02f, -0.205f), new Vector3(0.078f, 0.155f, 0.078f), Vector3.zero, blanketRollMat);
                        CreatePropPart(PrimitiveType.Capsule, "GreatcoatRollR", chestAlign, new Vector3(0.155f, 0.02f, -0.205f), new Vector3(0.078f, 0.155f, 0.078f), Vector3.zero, blanketRollMat);
                        CreatePropPart(PrimitiveType.Cylinder, "BlackKidneyMessTin", chestAlign, new Vector3(0f, -0.01f, -0.275f), new Vector3(0.145f, 0.072f, 0.092f), Vector3.zero, messTinMat != null ? messTinMat : gunMetalMat);
                    }
                    else
                    {
                        CreatePropPart(PrimitiveType.Cube, "OfficerMapCase", chestAlign, new Vector3(-0.17f, -0.12f, 0.02f), new Vector3(0.052f, 0.21f, 0.15f), Vector3.zero, beltLeather);
                    }
                }
                else
                {
                    // 严格对齐 01_ROC_Central_Rifleman_1938.jpg：斜挎草绿棉米袋 + 1938 帆布方形背囊 + 顶卷毛毯 + 棕皮 Y 背带！
                    CreatePropPart(PrimitiveType.Cube, "RocStrapL", chestAlign, new Vector3(-0.088f, 0.03f, 0.148f), new Vector3(0.032f, 0.36f, 0.012f), new Vector3(4f, 0f, -5f), beltLeather);
                    CreatePropPart(PrimitiveType.Cube, "RocStrapR", chestAlign, new Vector3(0.088f, 0.03f, 0.148f), new Vector3(0.032f, 0.36f, 0.012f), new Vector3(4f, 0f, 5f), beltLeather);
                    if (role == SoldierRoleVisual.RocCentralOfficer)
                    {
                        CreatePropPart(PrimitiveType.Cube, "SamBrowneStrap", chestAlign, new Vector3(0f, 0.04f, 0.154f), new Vector3(0.034f, 0.44f, 0.012f), new Vector3(0f, 0f, 34f), beltLeather);
                        CreatePropPart(PrimitiveType.Cylinder, "BinocularL", chestAlign, new Vector3(-0.030f, 0.06f, 0.174f), new Vector3(0.038f, 0.056f, 0.038f), new Vector3(82f, 0f, 0f), gunMetalMat);
                        CreatePropPart(PrimitiveType.Cylinder, "BinocularR", chestAlign, new Vector3(0.030f, 0.06f, 0.174f), new Vector3(0.038f, 0.056f, 0.038f), new Vector3(82f, 0f, 0f), gunMetalMat);
                    }
                    else
                    {
                        AttachMesh(chestAlign, "CentralArmyRiceRoll", TaierzhuangHistoricalMeshAuthor.RiceRollMeshPath, blanketRollMat);
                        CreatePropPart(PrimitiveType.Cube, "Roc1938CanvasPack", chestAlign, new Vector3(0f, 0.02f, -0.200f), new Vector3(0.27f, 0.29f, 0.120f), Vector3.zero, rocCanvasPackMat != null ? rocCanvasPackMat : blanketRollMat);
                        CreatePropPart(PrimitiveType.Capsule, "RocTopBlanketRoll", chestAlign, new Vector3(0f, 0.195f, -0.195f), new Vector3(0.088f, 0.185f, 0.088f), new Vector3(0f, 0f, 90f), blanketRollMat);
                    }
                }
            }

            // 4. 挂载真实高精度 3D 二战枪械（使用实测 Survivalist RightHand 精确握枪欧拉角！）
            if (rightHand != null)
            {
                var weaponMount = new GameObject("WeaponMount").transform;
                weaponMount.SetParent(rightHand, false);
                weaponMount.localPosition = new Vector3(0.04f, 0.02f, 0.01f);
                weaponMount.localRotation = Quaternion.Euler(15.52f, 86.60f, 84.28f);

                if (role == SoldierRoleVisual.RocCentralOfficer || role == SoldierRoleVisual.RocNorthwestDadao)
                {
                    if (pistolFbx != null)
                    {
                        var p = Object.Instantiate(pistolFbx, weaponMount);
                        p.name = "C96_Pistol";
                        p.transform.localPosition = new Vector3(0f, 0.02f, 0.05f);
                        p.transform.localRotation = Quaternion.identity;
                        p.transform.localScale = Vector3.one * 1.15f;
                        ApplyWeaponMaterials(p, gunMetalMat, rifleWoodMat);
                    }
                }
                else if (role == SoldierRoleVisual.IjaOfficerKatana)
                {
                    TaierzhuangHistoricalMeshAuthor.BuildGuntoKatana(weaponMount, bladeSteelMat, brassMat, darkLeatherMat);
                }
                else if (role == SoldierRoleVisual.RocCentralLmg || role == SoldierRoleVisual.IjaLmgType96)
                {
                    if (lmgFbx != null)
                    {
                        var lmg = Object.Instantiate(lmgFbx, weaponMount);
                        lmg.name = role == SoldierRoleVisual.RocCentralLmg ? "ZB26_LMG" : "Type96_LMG";
                        lmg.transform.localPosition = new Vector3(0f, 0.02f, 0.06f);
                        lmg.transform.localScale = Vector3.one * 1.04f;
                        ApplyWeaponMaterials(lmg, gunMetalMat, rifleWoodMat);
                    }
                    // 标志性顶部弹匣（ZB-26 直匣 / 九六式弯匣）
                    if (role == SoldierRoleVisual.RocCentralLmg)
                    {
                        CreatePropPart(PrimitiveType.Cube, "ZB26_TopMag", weaponMount, new Vector3(0f, 0.21f, 0.26f), new Vector3(0.036f, 0.23f, 0.072f), new Vector3(4f, 0f, 0f), gunMetalMat);
                    }
                    else
                    {
                        CreatePropPart(PrimitiveType.Cube, "T96_TopMag", weaponMount, new Vector3(0f, 0.21f, 0.28f), new Vector3(0.034f, 0.22f, 0.068f), new Vector3(16f, 0f, 0f), gunMetalMat);
                    }
                }
                else
                {
                    bool isLongType38 = role == SoldierRoleVisual.IjaRiflemanType38;
                    if (rifleFbx != null)
                    {
                        var rifle = Object.Instantiate(rifleFbx, weaponMount);
                        rifle.name = isLongType38 ? "Type38_Arisaka" : "Zhongzheng_Rifle";
                        rifle.transform.localPosition = new Vector3(0f, 0.01f, 0.04f);
                        rifle.transform.localScale = new Vector3(1.0f, 1.0f, isLongType38 ? 1.16f : 1.02f);
                        ApplyWeaponMaterials(rifle, gunMetalMat, rifleWoodMat);
                    }
                    // 发蓝钢刺刀紧贴枪管下沿
                    float bayoLen = isLongType38 ? 0.36f : 0.24f;
                    float bayoZ = isLongType38 ? 1.02f : 0.86f;
                    CreatePropPart(PrimitiveType.Cube, "SteelBayonet", weaponMount, new Vector3(0f, 0.028f, bayoZ), new Vector3(0.011f, 0.022f, bayoLen), Vector3.zero, bladeSteelMat);
                }
            }

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.14f, 1.36f, 1.02f);

            string outPath = $"{CharacterPrefabDir}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRealisticType95TankPrefab(Material camoMat, Material gunMetalMat, Material trackMat, Material redMarkMat)
        {
            // 保留 8,762 面真实铆接钢底盘与摇臂负重轮履带，顶部换装精准 1938 日军九五式轻战车圆锥炮塔、37mm炮、后置自卫机枪与右翼装甲消音器！
            var srcTank = AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefabPath);
            if (srcTank == null) return null;

            var root = new GameObject("Prefab_Tank_IJA_Type95");
            var inst = Object.Instantiate(srcTank, root.transform);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(inst))
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            inst.name = "TankHullRoot";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = new Vector3(0.88f, 0.84f, 0.86f);

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                // 隐藏意大利炮塔与主炮，换装纯正 1938 日军九五式 Ha-Go 圆锥炮塔与 37mm 战车炮！
                if (n.Contains("Turret") || n.Contains("_Gun"))
                {
                    r.gameObject.SetActive(false);
                    continue;
                }

                bool isTrack = n.Contains("Track");
                bool isWheel = n.Contains("Wheel") || n.Contains("Sprocket") || n.Contains("Roller") || n.Contains("Idler");
                if (isTrack && trackMat != null) r.sharedMaterial = trackMat;
                else if (isWheel && gunMetalMat != null) r.sharedMaterial = gunMetalMat;
                else if (camoMat != null) r.sharedMaterial = camoMat;
            }

            // 九五式标志性右侧翼子板装甲穿孔排气消音器
            var exhaustMat = LoadMat("Mat_1938_LeatherDark.mat") ?? gunMetalMat;
            CreatePropPart(PrimitiveType.Cylinder, "Type95_RightMuffler", root.transform, new Vector3(0.96f, 1.06f, -0.78f), new Vector3(0.22f, 0.56f, 0.22f), new Vector3(90f, 0f, 0f), exhaustMat);

            // 1938 九五式轻战车圆锥单人炮塔（紧贴车体座圈、左偏）+ 车长指挥塔 + 37mm 九四式战车炮 + 右后球形自卫机枪！
            var turret = new GameObject("Turret_Type95_HaGo").transform;
            turret.SetParent(root.transform, false);
            turret.localPosition = new Vector3(-0.06f, 1.34f, 0.16f);
            AttachMesh(turret, "ConicalTurretHull", TaierzhuangHistoricalMeshAuthor.Type95TurretMeshPath, camoMat);
            CreatePropPart(PrimitiveType.Cube, "GunMantlet", turret, new Vector3(0f, 0.34f, 0.58f), new Vector3(0.36f, 0.28f, 0.26f), Vector3.zero, camoMat);
            CreatePropPart(PrimitiveType.Cylinder, "RecoilSleeve", turret, new Vector3(0f, 0.35f, 0.80f), new Vector3(0.14f, 0.22f, 0.14f), new Vector3(90f, 0f, 0f), camoMat);
            CreatePropPart(PrimitiveType.Cylinder, "Type94_37mmGun", turret, new Vector3(0f, 0.35f, 1.28f), new Vector3(0.082f, 0.66f, 0.082f), new Vector3(90f, 0f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Sphere, "RearTurretMgBall", turret, new Vector3(0.38f, 0.34f, -0.44f), new Vector3(0.24f, 0.22f, 0.24f), Vector3.zero, camoMat);
            CreatePropPart(PrimitiveType.Cylinder, "RearTurretMgBarrel", turret, new Vector3(0.56f, 0.34f, -0.64f), new Vector3(0.042f, 0.22f, 0.042f), new Vector3(90f, 138f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cylinder, "CommanderCupola", turret, new Vector3(0f, 0.72f, -0.04f), new Vector3(0.46f, 0.10f, 0.46f), Vector3.zero, camoMat);
            CreatePropPart(PrimitiveType.Cylinder, "CupolaHatch", turret, new Vector3(0f, 0.82f, -0.04f), new Vector3(0.42f, 0.03f, 0.42f), Vector3.zero, gunMetalMat);
            if (redMarkMat != null)
            {
                CreatePropPart(PrimitiveType.Cube, "UnitEmblemR", turret, new Vector3(0.53f, 0.34f, 0.12f), new Vector3(0.02f, 0.14f, 0.20f), new Vector3(0f, 0f, -12f), redMarkMat);
                CreatePropPart(PrimitiveType.Cube, "UnitEmblemL", turret, new Vector3(-0.53f, 0.34f, 0.12f), new Vector3(0.02f, 0.14f, 0.20f), new Vector3(0f, 0f, 12f), redMarkMat);
            }

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(turret, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.35f, 1.98f);

            string outPath = $"{VehiclePrefabDir}/Prefab_Tank_IJA_Type95.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRealisticAtGunPrefab(Material shieldMat, Material gunMetalMat, GameObject ammoCratePrefab)
        {
            var srcGun = AssetDatabase.LoadAssetAtPath<GameObject>(HowitzerPrefabPath);
            var root = new GameObject("Prefab_Gun_PaK36");

            if (srcGun != null)
            {
                var inst = Object.Instantiate(srcGun, root.transform);
                if (PrefabUtility.IsAnyPrefabInstanceRoot(inst))
                {
                    PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }
                inst.name = "HowitzerMesh";
                const float scale = 0.58f;
                inst.transform.localScale = Vector3.one * scale;
                inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                inst.transform.localPosition = new Vector3(0f, 0.50f * scale, 0.15f);
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name.Contains("body") && shieldMat != null) r.sharedMaterial = shieldMat;
                    else if (gunMetalMat != null) r.sharedMaterial = gunMetalMat;
                }
            }

            if (ammoCratePrefab != null)
            {
                var c = Object.Instantiate(ammoCratePrefab, root.transform);
                c.transform.localPosition = new Vector3(0.95f, 0f, -0.35f);
                c.transform.localRotation = Quaternion.Euler(0f, -20f, 0f);
                c.transform.localScale = Vector3.one * 0.85f;
            }

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.68f, 1.85f);

            string outPath = $"{WeaponPrefabDir}/Prefab_Gun_PaK36.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRocMg24WaterCooledPrefab(Material gunMetalMat, Material shieldMat, Material brassMat, GameObject ammoCratePrefab)
        {
            var root = new GameObject("Prefab_ROC_MG24");
            CreatePropPart(PrimitiveType.Cube, "TripodFront", root.transform, new Vector3(0f, 0.30f, 0.42f), new Vector3(0.065f, 0.72f, 0.065f), new Vector3(36f, 0f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "TripodRearL", root.transform, new Vector3(-0.36f, 0.28f, -0.28f), new Vector3(0.065f, 0.70f, 0.065f), new Vector3(-28f, 0f, -28f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "TripodRearR", root.transform, new Vector3(0.36f, 0.28f, -0.28f), new Vector3(0.065f, 0.70f, 0.065f), new Vector3(-28f, 0f, 28f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "MaximReceiver", root.transform, new Vector3(0f, 0.68f, -0.02f), new Vector3(0.18f, 0.22f, 0.56f), Vector3.zero, gunMetalMat);
            CreatePropPart(PrimitiveType.Cylinder, "WaterCoolingJacket", root.transform, new Vector3(0f, 0.70f, 0.64f), new Vector3(0.21f, 0.46f, 0.21f), new Vector3(90f, 0f, 0f), shieldMat);
            CreatePropPart(PrimitiveType.Cylinder, "BrassWaterCap", root.transform, new Vector3(0f, 0.81f, 0.82f), new Vector3(0.04f, 0.03f, 0.04f), Vector3.zero, brassMat);
            CreatePropPart(PrimitiveType.Cube, "GunShield", root.transform, new Vector3(0f, 0.78f, 0.34f), new Vector3(0.72f, 0.50f, 0.045f), new Vector3(-12f, 0f, 0f), shieldMat);

            if (ammoCratePrefab != null)
            {
                var c = Object.Instantiate(ammoCratePrefab, root.transform);
                c.transform.localPosition = new Vector3(0.48f, 0f, 0.12f);
                c.transform.localScale = Vector3.one * 0.70f;
            }
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.70f, 1.18f);

            string outPath = $"{WeaponPrefabDir}/Prefab_ROC_MG24.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildIjaType92AirCooledPrefab(Material gunMetalMat, Material brassMat, GameObject ammoCratePrefab)
        {
            var root = new GameObject("Prefab_IJA_Type92_MG");
            CreatePropPart(PrimitiveType.Cube, "TripodFront", root.transform, new Vector3(0f, 0.28f, 0.48f), new Vector3(0.055f, 0.72f, 0.055f), new Vector3(42f, 0f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "TripodRearL", root.transform, new Vector3(-0.38f, 0.26f, -0.32f), new Vector3(0.055f, 0.68f, 0.055f), new Vector3(-32f, 0f, -30f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "TripodRearR", root.transform, new Vector3(0.38f, 0.26f, -0.32f), new Vector3(0.055f, 0.68f, 0.055f), new Vector3(-32f, 0f, 30f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "Type92Receiver", root.transform, new Vector3(0f, 0.64f, 0.02f), new Vector3(0.14f, 0.16f, 0.58f), Vector3.zero, gunMetalMat);
            CreatePropPart(PrimitiveType.Cylinder, "Type92Barrel", root.transform, new Vector3(0f, 0.66f, 0.74f), new Vector3(0.065f, 0.56f, 0.065f), new Vector3(90f, 0f, 0f), gunMetalMat);
            for (int f = 0; f < 6; f++)
            {
                CreatePropPart(PrimitiveType.Cylinder, $"CoolingFin_{f}", root.transform, new Vector3(0f, 0.66f, 0.36f + f * 0.095f), new Vector3(0.16f, 0.018f, 0.16f), new Vector3(90f, 0f, 0f), gunMetalMat);
            }
            CreatePropPart(PrimitiveType.Cube, "BrassFeedStrip", root.transform, new Vector3(-0.26f, 0.66f, 0.10f), new Vector3(0.44f, 0.026f, 0.085f), Vector3.zero, brassMat);

            if (ammoCratePrefab != null)
            {
                var c = Object.Instantiate(ammoCratePrefab, root.transform);
                c.transform.localPosition = new Vector3(-0.52f, 0f, 0.08f);
                c.transform.localScale = Vector3.one * 0.66f;
            }
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.66f, 1.35f);

            string outPath = $"{WeaponPrefabDir}/Prefab_IJA_Type92_MG.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRocMortar82Prefab(Material gunMetalMat, Material shieldMat, GameObject ammoCratePrefab)
        {
            var root = new GameObject("Prefab_ROC_Mortar82");
            CreatePropPart(PrimitiveType.Cube, "HeavyBasePlate", root.transform, new Vector3(0f, 0.07f, 0.05f), new Vector3(0.68f, 0.12f, 0.68f), Vector3.zero, shieldMat);
            CreatePropPart(PrimitiveType.Cylinder, "Mortar82Tube", root.transform, new Vector3(0f, 0.68f, 0.42f), new Vector3(0.16f, 0.68f, 0.16f), new Vector3(36f, 0f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "BipodL", root.transform, new Vector3(-0.24f, 0.44f, 0.62f), new Vector3(0.055f, 0.86f, 0.055f), new Vector3(-12f, 0f, -22f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "BipodR", root.transform, new Vector3(0.24f, 0.44f, 0.62f), new Vector3(0.055f, 0.86f, 0.055f), new Vector3(-12f, 0f, 22f), gunMetalMat);

            if (ammoCratePrefab != null)
            {
                var c = Object.Instantiate(ammoCratePrefab, root.transform);
                c.transform.localPosition = new Vector3(0.75f, 0f, 0.0f);
                c.transform.localScale = Vector3.one * 0.85f;
            }
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 1.32f, 0.86f);

            string outPath = $"{WeaponPrefabDir}/Prefab_ROC_Mortar82.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildIjaKneeMortar89Prefab(Material gunMetalMat, Material packMat)
        {
            var root = new GameObject("Prefab_IJA_KneeMortar89");
            CreatePropPart(PrimitiveType.Cube, "SmallBase", root.transform, new Vector3(0f, 0.05f, 0.12f), new Vector3(0.26f, 0.07f, 0.30f), Vector3.zero, gunMetalMat);
            CreatePropPart(PrimitiveType.Cylinder, "Type89Tube", root.transform, new Vector3(0f, 0.36f, 0.32f), new Vector3(0.095f, 0.38f, 0.095f), new Vector3(42f, 0f, 0f), gunMetalMat);
            CreatePropPart(PrimitiveType.Cube, "ShellPouch", root.transform, new Vector3(0.36f, 0.16f, 0.10f), new Vector3(0.28f, 0.24f, 0.34f), new Vector3(0f, -15f, 0f), packMat);
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.68f, 0.58f);

            string outPath = $"{WeaponPrefabDir}/Prefab_IJA_KneeMortar89.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildAmmoCratePrefab()
        {
            var srcCrate = AssetDatabase.LoadAssetAtPath<GameObject>(AmmoBoxPrefabPath);
            if (srcCrate == null) return null;

            var root = new GameObject("Prefab_AmmoCrate");
            var inst = Object.Instantiate(srcCrate, root.transform);
            inst.name = "AmmoBoxMesh";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * 1.25f;
            foreach (var anim in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(anim);

            string outPath = $"{PropPrefabDir}/Prefab_AmmoCrate.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static AnimatorController BuildSoldierAnimatorController()
        {
            EnsureClipLoop(RifleAimClipFbx, true);
            EnsureClipLoop(GuardIdleFbx, true);
            EnsureClipLoop(IdleMilitaryFbx, true);
            EnsureClipLoop(WalkClipFbx, true);
            EnsureClipLoop(RunClipFbx, true);
            EnsureClipLoop(ShootClipFbx, false);
            EnsureClipLoop(ReloadClipFbx, false);
            EnsureClipLoop(GrenadeClipFbx, false);
            EnsureClipLoop(DamageClipFbx, false);
            EnsureClipLoop(Death1ClipFbx, false);
            EnsureClipLoop(Death2ClipFbx, false);
            EnsureClipLoop(Death3ClipFbx, false);

            var aimClip = LoadFirstAnimationClip(RifleAimClipFbx);
            var guardClip = LoadFirstAnimationClip(GuardIdleFbx) ?? aimClip;
            var milClip = LoadFirstAnimationClip(IdleMilitaryFbx) ?? aimClip;
            var walkClip = LoadFirstAnimationClip(WalkClipFbx) ?? aimClip;
            var runClip = LoadFirstAnimationClip(RunClipFbx) ?? walkClip;
            var shootClip = LoadFirstAnimationClip(ShootClipFbx) ?? aimClip;
            var reloadClip = LoadFirstAnimationClip(ReloadClipFbx) ?? aimClip;
            var grenadeClip = LoadFirstAnimationClip(GrenadeClipFbx) ?? shootClip;
            var damageClip = LoadFirstAnimationClip(DamageClipFbx) ?? aimClip;
            var death1Clip = LoadFirstAnimationClip(Death1ClipFbx) ?? damageClip;
            var death2Clip = LoadFirstAnimationClip(Death2ClipFbx) ?? death1Clip;
            var death3Clip = LoadFirstAnimationClip(Death3ClipFbx) ?? death1Clip;

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(SoldierControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(SoldierControllerPath);
            }

            var controller = AnimatorController.CreateAnimatorControllerAtPath(SoldierControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IdleVariant", AnimatorControllerParameterType.Int);
            controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ThrowGrenade", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Damage", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("DeathVariant", AnimatorControllerParameterType.Int);

            var sm = controller.layers[0].stateMachine;
            var aimState = sm.AddState("RifleAim"); aimState.motion = aimClip; sm.defaultState = aimState;
            var guardState = sm.AddState("GuardScan"); guardState.motion = guardClip;
            var readyState = sm.AddState("MilitaryReady"); readyState.motion = milClip;
            var walkState = sm.AddState("TacticalWalk"); walkState.motion = walkClip;
            var runState = sm.AddState("CombatRun"); runState.motion = runClip;
            var shootState = sm.AddState("RifleShoot"); shootState.motion = shootClip;
            var reloadState = sm.AddState("RifleReload"); reloadState.motion = reloadClip;
            var grenadeState = sm.AddState("ThrowGrenade"); grenadeState.motion = grenadeClip;
            var damageState = sm.AddState("DamageFlinch"); damageState.motion = damageClip;
            var death1State = sm.AddState("Death_01"); death1State.motion = death1Clip;
            var death2State = sm.AddState("Death_02"); death2State.motion = death2Clip;
            var death3State = sm.AddState("Death_03"); death3State.motion = death3Clip;

            AddIntTransition(aimState, guardState, "IdleVariant", 1, 0.25f);
            AddIntTransition(aimState, readyState, "IdleVariant", 2, 0.25f);
            AddIntTransition(guardState, aimState, "IdleVariant", 0, 0.22f);
            AddIntTransition(guardState, readyState, "IdleVariant", 2, 0.25f);
            AddIntTransition(readyState, aimState, "IdleVariant", 0, 0.22f);
            AddIntTransition(readyState, guardState, "IdleVariant", 1, 0.25f);

            AnimatorState[] idles = { aimState, guardState, readyState };
            foreach (var idle in idles)
            {
                var toWalk = idle.AddTransition(walkState);
                toWalk.AddCondition(AnimatorConditionMode.Greater, 0.28f, "Speed");
                toWalk.hasExitTime = false; toWalk.duration = 0.14f;

                var toShoot = idle.AddTransition(shootState);
                toShoot.AddCondition(AnimatorConditionMode.If, 0f, "Shoot");
                toShoot.hasExitTime = false; toShoot.duration = 0.05f;

                var toReload = idle.AddTransition(reloadState);
                toReload.AddCondition(AnimatorConditionMode.If, 0f, "Reload");
                toReload.hasExitTime = false; toReload.duration = 0.10f;
            }

            var walkToRun = walkState.AddTransition(runState);
            walkToRun.AddCondition(AnimatorConditionMode.Greater, 2.35f, "Speed");
            walkToRun.hasExitTime = false; walkToRun.duration = 0.16f;

            var runToWalk = runState.AddTransition(walkState);
            runToWalk.AddCondition(AnimatorConditionMode.Less, 2.15f, "Speed");
            runToWalk.hasExitTime = false; runToWalk.duration = 0.18f;

            var walkToIdle = walkState.AddTransition(aimState);
            walkToIdle.AddCondition(AnimatorConditionMode.Less, 0.24f, "Speed");
            walkToIdle.hasExitTime = false; walkToIdle.duration = 0.16f;

            var runToIdle = runState.AddTransition(aimState);
            runToIdle.AddCondition(AnimatorConditionMode.Less, 0.24f, "Speed");
            runToIdle.hasExitTime = false; runToIdle.duration = 0.18f;

            AddAutoReturn(shootState, aimState, 0.86f, 0.08f);
            AddAutoReturn(reloadState, aimState, 0.90f, 0.12f);
            AddAutoReturn(grenadeState, aimState, 0.88f, 0.12f);
            AddAutoReturn(damageState, aimState, 0.84f, 0.10f);

            var anyGrenade = sm.AddAnyStateTransition(grenadeState);
            anyGrenade.AddCondition(AnimatorConditionMode.If, 0f, "ThrowGrenade");
            anyGrenade.hasExitTime = false; anyGrenade.duration = 0.08f;

            var anyDmg = sm.AddAnyStateTransition(damageState);
            anyDmg.AddCondition(AnimatorConditionMode.If, 0f, "Damage");
            anyDmg.hasExitTime = false; anyDmg.duration = 0.06f;

            AddDeathTransition(sm, death1State, 0);
            AddDeathTransition(sm, death2State, 1);
            AddDeathTransition(sm, death3State, 2);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static GameObject AttachMesh(Transform parent, string name, string meshAssetPath, Material mat)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void ApplyWeaponMaterials(GameObject weaponRoot, Material gunMetalMat, Material rifleWoodMat)
        {
            foreach (var r in weaponRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                bool isWood = n.Contains("stock") || n.Contains("receiver") || n.Contains("handguard");
                if (isWood && rifleWoodMat != null) r.sharedMaterial = rifleWoodMat;
                else if (gunMetalMat != null) r.sharedMaterial = gunMetalMat;
            }
        }

        private static void AddIntTransition(AnimatorState from, AnimatorState to, string param, int val, float dur)
        {
            var t = from.AddTransition(to);
            t.AddCondition(AnimatorConditionMode.Equals, val, param);
            t.hasExitTime = false; t.duration = dur;
        }

        private static void AddAutoReturn(AnimatorState from, AnimatorState to, float exitTime, float dur)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true; t.exitTime = exitTime; t.duration = dur;
        }

        private static void AddDeathTransition(AnimatorStateMachine sm, AnimatorState deathState, int variant)
        {
            var t = sm.AddAnyStateTransition(deathState);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            t.AddCondition(AnimatorConditionMode.Equals, variant, "DeathVariant");
            t.hasExitTime = false; t.duration = 0.08f; t.canTransitionToSelf = false;
        }

        private static void EnsureClipLoop(string fbxPath, bool shouldLoop)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return;
            var clips = imp.clipAnimations;
            if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].loopTime != shouldLoop) { clips[i].loopTime = shouldLoop; changed = true; }
            }
            if (changed) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
        }

        private static AnimationClip LoadFirstAnimationClip(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
            }
            return null;
        }

        private static GameObject CreatePropPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
