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
    /// 将导入的写实 FBX 模型与 1938 历史考据 PBR 材质组装为干净、自包含的 URP Prefab 与人形 AnimatorController，
    /// 并写入 BattlefieldVisualLibrary.asset 供运行时（Editor 与 Player 构建）直接实例化。
    /// </summary>
    public static class TaierzhuangPrefabBuilder
    {
        private const string PbrMatDir = "Assets/_Project/Art/Materials/PBR";
        private const string AnimDir = "Assets/_Project/Art/Animations";
        private const string UnitPrefabDir = "Assets/_Project/Prefabs/Units";
        private const string PropPrefabDir = "Assets/_Project/Prefabs/Props";
        private const string LibraryAssetPath = "Assets/_Project/Settings/BattlefieldVisualLibrary.asset";
        private const string SoldierControllerPath = "Assets/_Project/Art/Animations/TaierzhuangSoldier.controller";

        private const string HumanModelPath = "Assets/Kevin Iglesias/Human Animations/Models/HumanM_Model.fbx";
        private const string HelmetModelPath = "Assets/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Soldier Animations/Models/Human_SoldierHelmet.fbx";
        private const string RifleModelPath = "Assets/Low Poly Weapon Series V 4/Models/Low Poly Series V 4 New/Weapons/WWII_Rifle_A.fbx";
        private const string LmgModelPath = "Assets/Low Poly Weapon Series V 4/Models/Low Poly Series V 4 New/Weapons/WWII_LMG_B.fbx";
        private const string TankPrefabPath = "Assets/WW2 Armed Forces Demo/Prefabs/Carro_Armato_M13_40.prefab";
        private const string HowitzerPrefabPath = "Assets/Defensive_props/Prefabs/defence/howitzer.prefab";
        private const string AmmoBoxPrefabPath = "Assets/boxes_pack/Prefab/pbr_box_ammo.prefab";

        private const string AimClipFbx = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/HumanM@Rifle_Aim01.fbx";
        private const string ShootClipFbx = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/HumanM@Rifle_Aim01_Shoot01.fbx";
        private const string RunClipFbx = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Run/HumanM@Run01_Forward.fbx";

        [MenuItem("W/Build Realistic 1938 Unit Prefabs")]
        public static void BuildMenu()
        {
            BuildAllPrefabsAndLibrary(out string summary);
            Debug.Log(summary);
        }

        public static BattlefieldVisualLibrary BuildAllPrefabsAndLibrary(out string summary)
        {
            Directory.CreateDirectory(AnimDir);
            Directory.CreateDirectory(UnitPrefabDir);
            Directory.CreateDirectory(PropPrefabDir);
            Directory.CreateDirectory("Assets/_Project/Settings");

            var sb = new StringBuilder();

            // 加载烘焙好的 1938 PBR 材质
            var rocOliveMat = LoadMat("PBR_RocUniformOlive.mat");
            var rocSlateMat = LoadMat("PBR_RocUniformSlate.mat");
            var ijaKhakiMat = LoadMat("PBR_IjaUniformKhaki.mat");
            var rocHelmetMat = LoadMat("PBR_RocHelmetSteel.mat");
            var ijaHelmetMat = LoadMat("PBR_IjaHelmetSteel.mat");
            var tankCamoMat = LoadMat("PBR_IjaTankCamo.mat");
            var gunMetalMat = LoadMat("PBR_GunMetal.mat");
            var rifleWoodMat = LoadMat("PBR_RifleWood.mat");
            var packMat = LoadMat("PBR_FieldPackWebbing.mat") ?? LoadMat("PBR_BurlapSandbag.mat");
            var rubbleMat = LoadMat("PBR_TaierzhuangBrick.mat");
            var smokeMat = LoadMat("PBR_BattleSmokeVfx.mat");
            var craterDecalMat = LoadMat("PBR_ShellCraterDecal.mat");

            // 1. 构建人形步兵动画状态机（瞄准 / 奔跑 / 射击）
            var soldierController = BuildSoldierAnimatorController();
            sb.AppendLine($"SoldierController={soldierController != null}");

            // 2. 构建三大写实步兵预制体（德械橄榄褐 / 西北军灰蓝 / 侵华日军土黄）
            var rocOliveSoldier = BuildSoldierPrefab(
                "Prefab_Soldier_ROC_Olive",
                rocOliveMat, rocHelmetMat, gunMetalMat, rifleWoodMat, packMat,
                BattlefieldPalette.SupplyCyan,
                soldierController);

            var rocSlateSoldier = BuildSoldierPrefab(
                "Prefab_Soldier_ROC_Slate",
                rocSlateMat, rocHelmetMat, gunMetalMat, rifleWoodMat, packMat,
                new Color(0.24f, 0.56f, 0.78f, 1f),
                soldierController);

            var ijaKhakiSoldier = BuildSoldierPrefab(
                "Prefab_Soldier_IJA_Khaki",
                ijaKhakiMat, ijaHelmetMat, gunMetalMat, rifleWoodMat, packMat,
                BattlefieldPalette.PinnedDangerRed,
                soldierController);

            // 3. 构建 1938 日军九五式轻坦（三色迷彩铆接装甲 + 独立旋转炮塔）
            var tankPrefab = BuildType95TankPrefab(tankCamoMat, gunMetalMat);

            // 4. 构建国军 PaK 36 37mm 战防炮（准确朝向 +Z 炮口与落地双轮）
            var atGunPrefab = BuildAntiTankGunPrefab(gunMetalMat);

            // 5. 构建二战重机枪三脚架阵位
            var heavyMgPrefab = BuildHeavyMgPrefab(gunMetalMat, rifleWoodMat);

            // 6. 构建写实 PBR 军用弹药箱
            var ammoCratePrefab = BuildAmmoCratePrefab();

            // 7. 持久化 BattlefieldVisualLibrary.asset
            var library = AssetDatabase.LoadAssetAtPath<BattlefieldVisualLibrary>(LibraryAssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<BattlefieldVisualLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
            }

            library.RocOliveSoldierPrefab = rocOliveSoldier;
            library.RocSlateSoldierPrefab = rocSlateSoldier;
            library.IjaKhakiSoldierPrefab = ijaKhakiSoldier;
            library.IjaType95TankPrefab = tankPrefab;
            library.AntiTankGunPrefab = atGunPrefab;
            library.HeavyMgPrefab = heavyMgPrefab;
            library.AmmoCratePrefab = ammoCratePrefab;
            library.BattleSmokeMaterial = smokeMat;
            library.ShellCraterDecalMaterial = craterDecalMat;
            library.DestroyedRubbleMaterial = rubbleMat;
            library.GunMetalMaterial = gunMetalMat;
            library.RifleWoodMaterial = rifleWoodMat;

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            sb.AppendLine($"VisualLibraryReady: ROC_Olive={rocOliveSoldier != null}, ROC_Slate={rocSlateSoldier != null}, IJA={ijaKhakiSoldier != null}, Tank={tankPrefab != null}, ATGun={atGunPrefab != null}, HMG={heavyMgPrefab != null}, AmmoCrate={ammoCratePrefab != null}");
            summary = sb.ToString();
            return library;
        }

        private static Material LoadMat(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{PbrMatDir}/{fileName}");
        }

        private static AnimatorController BuildSoldierAnimatorController()
        {
            EnsureClipLoop(AimClipFbx, true);
            EnsureClipLoop(RunClipFbx, true);
            EnsureClipLoop(ShootClipFbx, false);

            var aimClip = LoadFirstAnimationClip(AimClipFbx);
            var runClip = LoadFirstAnimationClip(RunClipFbx);
            var shootClip = LoadFirstAnimationClip(ShootClipFbx);

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(SoldierControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(SoldierControllerPath);
            }

            var controller = AnimatorController.CreateAnimatorControllerAtPath(SoldierControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Pinned", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var aimState = sm.AddState("RifleAim");
            aimState.motion = aimClip;
            sm.defaultState = aimState;

            var runState = sm.AddState("CombatRun");
            runState.motion = runClip != null ? runClip : aimClip;

            var shootState = sm.AddState("RifleShoot");
            shootState.motion = shootClip != null ? shootClip : aimClip;

            var toRun = aimState.AddTransition(runState);
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.35f, "Speed");
            toRun.hasExitTime = false;
            toRun.duration = 0.14f;

            var toAim = runState.AddTransition(aimState);
            toAim.AddCondition(AnimatorConditionMode.Less, 0.30f, "Speed");
            toAim.hasExitTime = false;
            toAim.duration = 0.16f;

            var toShoot = aimState.AddTransition(shootState);
            toShoot.AddCondition(AnimatorConditionMode.If, 0f, "Shoot");
            toShoot.hasExitTime = false;
            toShoot.duration = 0.05f;

            var shootBack = shootState.AddTransition(aimState);
            shootBack.hasExitTime = true;
            shootBack.exitTime = 0.85f;
            shootBack.duration = 0.08f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void EnsureClipLoop(string fbxPath, bool shouldLoop)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return;

            var clips = imp.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = imp.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0) return;

            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].loopTime != shouldLoop)
                {
                    clips[i].loopTime = shouldLoop;
                    changed = true;
                }
            }

            if (changed)
            {
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        private static AnimationClip LoadFirstAnimationClip(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static GameObject BuildSoldierPrefab(
            string prefabName,
            Material uniformMat,
            Material helmetMat,
            Material gunMetalMat,
            Material rifleWoodMat,
            Material packMat,
            Color badgeColor,
            AnimatorController controller)
        {
            var humanFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HumanModelPath);
            var helmetFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HelmetModelPath);
            var rifleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RifleModelPath);
            if (humanFbx == null) return null;

            var root = new GameObject(prefabName);
            var model = Object.Instantiate(humanFbx, root.transform);
            model.name = "SoldierBody";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * 0.94f; // 1.84m 真实步兵体格，兼顾 RTS 俯视辨识度

            // 应用 1938 斜纹棉布军服 PBR 材质
            if (uniformMat != null)
            {
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.sharedMaterial = uniformMat;
                }
            }

            // 绑定人形动画控制器
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            // 将 3D 钢盔精确装配到头部骨骼
            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null && helmetFbx != null)
            {
                var helmet = Object.Instantiate(helmetFbx, headBone);
                helmet.name = "SteelHelmet";
                helmet.transform.localPosition = new Vector3(0f, 0.045f, 0.01f);
                helmet.transform.localRotation = Quaternion.identity;
                helmet.transform.localScale = Vector3.one * 1.06f;
                if (helmetMat != null)
                {
                    foreach (var r in helmet.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = helmetMat;
                    }
                }
            }

            // 将野战帆布背包与肩部敌我识别带装配到胸腔骨骼（俯视一眼辨敌我）
            Transform chestBone = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chestBone != null)
            {
                var pack = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pack.name = "FieldPack";
                Object.DestroyImmediate(pack.GetComponent<Collider>());
                pack.transform.SetParent(chestBone, false);
                pack.transform.localPosition = new Vector3(0f, 0.03f, -0.14f);
                pack.transform.localScale = new Vector3(0.22f, 0.25f, 0.09f);
                pack.GetComponent<MeshRenderer>().sharedMaterial = packMat != null ? packMat : uniformMat;

                var badgeMat = EnsureFactionAccentMat(prefabName + "_Badge", badgeColor);
                var collar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                collar.name = "ShoulderInsignia";
                Object.DestroyImmediate(collar.GetComponent<Collider>());
                collar.transform.SetParent(chestBone, false);
                collar.transform.localPosition = new Vector3(0f, 0.17f, 0.02f);
                collar.transform.localScale = new Vector3(0.32f, 0.035f, 0.12f);
                collar.GetComponent<MeshRenderer>().sharedMaterial = badgeMat;
            }

            // 将 6,856 面二战真实栓动步枪按实测骨骼轴向精准装配到右手（枪管笔直朝前、准星朝上）
            Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHand != null && rifleFbx != null)
            {
                var rifle = Object.Instantiate(rifleFbx, rightHand);
                rifle.name = "WW2_Rifle";
                rifle.transform.localPosition = new Vector3(0.03f, 0.08f, 0.02f);
                rifle.transform.localRotation = Quaternion.Euler(280.6f, 257.0f, 193.9f);
                rifle.transform.localScale = Vector3.one * 1.04f;
                ApplyWeaponMaterials(rifle, gunMetalMat, rifleWoodMat);
            }

            // 枪口火光与曳光发射点
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.14f, 1.38f, 0.96f);

            string outPath = $"{UnitPrefabDir}/{prefabName}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildType95TankPrefab(Material camoMat, Material gunMetalMat)
        {
            var srcTank = AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefabPath);
            if (srcTank == null) return null;

            var root = new GameObject("Prefab_Tank_IJA_Type95");
            var inst = Object.Instantiate(srcTank, root.transform);
            inst.name = "TankHullRoot";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = new Vector3(0.90f, 0.88f, 0.86f); // 贴合九五式轻坦 4m 车长紧凑比例

            // 将装甲车身、炮塔与炮盾统一换装 1938 日军三色迷彩铆接装甲，保留真实金属履带与负重轮材质
            Transform turret = null;
            Transform gun = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n.Contains("Turret")) turret = r.transform;
                if (n.Contains("_Gun")) gun = r.transform;

                bool isTrack = n.Contains("Track");
                bool isWheelOrGun = n.Contains("Wheel") || n.Contains("Sprocket") || n.Contains("Roller") || n.Contains("Idler") || n.Contains("_Gun");
                if (!isTrack)
                {
                    if (isWheelOrGun && gunMetalMat != null)
                    {
                        r.sharedMaterial = gunMetalMat;
                    }
                    else if (camoMat != null)
                    {
                        r.sharedMaterial = camoMat;
                    }
                }
            }

            // 炮塔顶部添加高辨识度日军暗红战术识别条（俯视战场一眼区分装甲单位）
            if (turret != null)
            {
                var stripeMat = EnsureFactionAccentMat("IjaTankStripe", BattlefieldPalette.PinnedDangerRed);
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "TacticalMark";
                Object.DestroyImmediate(stripe.GetComponent<Collider>());
                stripe.transform.SetParent(turret, false);
                stripe.transform.localPosition = new Vector3(0f, 0.36f, -0.20f);
                stripe.transform.localScale = new Vector3(0.75f, 0.05f, 0.24f);
                stripe.GetComponent<MeshRenderer>().sharedMaterial = stripeMat;
            }

            // 在炮口前端挂 Muzzle
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(turret != null ? turret : root.transform, false);
            if (gun != null && turret != null)
            {
                var gunRenderer = gun.GetComponent<Renderer>();
                Vector3 tipWorld = gunRenderer != null
                    ? new Vector3(gunRenderer.bounds.center.x, gunRenderer.bounds.center.y, gunRenderer.bounds.max.z + 0.08f)
                    : new Vector3(0f, 1.68f, 2.05f);
                muzzle.transform.position = tipWorld;
            }
            else
            {
                muzzle.transform.localPosition = new Vector3(0f, 1.68f, 2.15f);
            }

            string outPath = $"{UnitPrefabDir}/Prefab_Tank_IJA_Type95.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildAntiTankGunPrefab(Material gunMetalMat)
        {
            var srcGun = AssetDatabase.LoadAssetAtPath<GameObject>(HowitzerPrefabPath);
            if (srcGun == null) return null;

            var root = new GameObject("Prefab_Gun_PaK36");
            var inst = Object.Instantiate(srcGun, root.transform);
            inst.name = "HowitzerMesh";
            // 实测 howitzer 炮管沿 -X、minY = -0.50；绕 Y 旋转 +90° 使炮口精确朝向 +Z 并落地
            const float scale = 0.58f;
            inst.transform.localScale = Vector3.one * scale;
            inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            inst.transform.localPosition = new Vector3(0f, 0.50f * scale, 0.15f);

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.68f, 1.85f);

            string outPath = $"{UnitPrefabDir}/Prefab_Gun_PaK36.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeavyMgPrefab(Material gunMetalMat, Material rifleWoodMat)
        {
            var lmgFbx = AssetDatabase.LoadAssetAtPath<GameObject>(LmgModelPath);
            if (lmgFbx == null) return null;

            var root = new GameObject("Prefab_HeavyMG");

            // 钢制低姿三脚架
            CreateTripodLeg("LegFront", root.transform, new Vector3(0f, 0.36f, 0.35f), new Vector3(0.06f, 0.85f, 0.06f), new Vector3(32f, 0f, 0f), gunMetalMat);
            CreateTripodLeg("LegRearL", root.transform, new Vector3(-0.34f, 0.34f, -0.28f), new Vector3(0.06f, 0.82f, 0.06f), new Vector3(-28f, 0f, -26f), gunMetalMat);
            CreateTripodLeg("LegRearR", root.transform, new Vector3(0.34f, 0.34f, -0.28f), new Vector3(0.06f, 0.82f, 0.06f), new Vector3(-28f, 0f, 26f), gunMetalMat);
            CreateTripodLeg("PintleMount", root.transform, new Vector3(0f, 0.72f, 0.05f), new Vector3(0.14f, 0.18f, 0.14f), Vector3.zero, gunMetalMat);

            // 装配 9,466 面二战真实机枪模型
            var mg = Object.Instantiate(lmgFbx, root.transform);
            mg.name = "WW2_LMG";
            mg.transform.localPosition = new Vector3(0f, 0.85f, 0.10f);
            mg.transform.localRotation = Quaternion.identity;
            mg.transform.localScale = Vector3.one * 1.18f;
            ApplyWeaponMaterials(mg, gunMetalMat, rifleWoodMat);

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.90f, 1.32f);

            string outPath = $"{UnitPrefabDir}/Prefab_HeavyMG.prefab";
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
            inst.transform.localScale = Vector3.one * 1.35f;

            foreach (var anim in inst.GetComponentsInChildren<Animator>(true))
            {
                Object.DestroyImmediate(anim);
            }

            string outPath = $"{PropPrefabDir}/Prefab_AmmoCrate.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void ApplyWeaponMaterials(GameObject weaponRoot, Material gunMetalMat, Material rifleWoodMat)
        {
            foreach (var r in weaponRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                bool isWood = n.Contains("stock") || n.Contains("receiver") || n.Contains("handguard");
                if (isWood && rifleWoodMat != null)
                {
                    r.sharedMaterial = rifleWoodMat;
                }
                else if (gunMetalMat != null)
                {
                    r.sharedMaterial = gunMetalMat;
                }
            }
        }

        private static void CreateTripodLeg(string name, Transform parent, Vector3 localPos, Vector3 scale, Vector3 euler, Material mat)
        {
            var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leg.name = name;
            Object.DestroyImmediate(leg.GetComponent<Collider>());
            leg.transform.SetParent(parent, false);
            leg.transform.localPosition = localPos;
            leg.transform.localEulerAngles = euler;
            leg.transform.localScale = scale;
            if (mat != null) leg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Material EnsureFactionAccentMat(string name, Color color)
        {
            string path = $"{PbrMatDir}/Mat_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpLitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_Metallic", 0.05f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
