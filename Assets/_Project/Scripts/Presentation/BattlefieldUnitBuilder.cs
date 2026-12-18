using System.Collections.Generic;
using UnityEngine;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 1938 台儿庄写实单位模型装配器：
    /// 优先加载 BattlefieldVisualLibrary 中的写实 3D 预制体（52 骨骼人形步兵+钢盔+二战步枪、铆接三色迷彩九五式轻坦、
    /// 37mm 战防炮、二战重机枪与弹药箱），并收集 Animator 以驱动真实行军/瞄准/射击骨骼动画；无资产库时自动退化为复合剪影。
    /// </summary>
    public static class BattlefieldUnitBuilder
    {
        public static List<Transform> BuildUnitModel(
            Transform parent,
            UnitArchetype archetype,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            return BuildUnitModel(parent, archetype, null, out aimPivot, out muzzlePoint, out _);
        }

        public static List<Transform> BuildUnitModel(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary visualLibrary,
            out Transform aimPivot,
            out Transform muzzlePoint,
            out List<Animator> animators)
        {
            var members = new List<Transform>();
            animators = new List<Animator>();
            bool isRoc = archetype.Faction == Faction.Nationalist;

            if (visualLibrary != null)
            {
                if (archetype.Role == UnitRole.LightTank && visualLibrary.IjaType95TankPrefab != null)
                {
                    BuildRealisticTank(parent, visualLibrary.IjaType95TankPrefab, out aimPivot, out muzzlePoint);
                    members.Add(aimPivot);
                    return members;
                }

                GameObject soldierPrefab = SelectSoldierPrefab(archetype, visualLibrary);
                if (soldierPrefab != null)
                {
                    if (archetype.Role == UnitRole.AntiTankGun && visualLibrary.AntiTankGunPrefab != null)
                    {
                        BuildRealisticAntiTankGun(parent, visualLibrary.AntiTankGunPrefab, soldierPrefab, members, animators, out aimPivot, out muzzlePoint);
                        return members;
                    }

                    if (archetype.Role == UnitRole.HeavyMachineGun && visualLibrary.HeavyMgPrefab != null)
                    {
                        BuildRealisticHeavyMgTeam(parent, visualLibrary, soldierPrefab, members, animators, out aimPivot, out muzzlePoint);
                        return members;
                    }

                    if (archetype.Role == UnitRole.MortarTeam || archetype.Role == UnitRole.GrenadeDischarger)
                    {
                        BuildRealisticMortarTeam(parent, visualLibrary, soldierPrefab, members, animators, out aimPivot, out muzzlePoint);
                        return members;
                    }

                    // 步兵班 / 西北军敢死突击班（5人真实人形骨骼步兵散兵队形）
                    BuildRealisticInfantrySquad(parent, archetype, soldierPrefab, members, animators, out aimPivot, out muzzlePoint);
                    return members;
                }
            }

            // 回退路径：无 VisualLibrary 时仍可渲染干净复合剪影（确保独立测试环境零空引用）
            return BuildFallbackUnit(parent, archetype, isRoc, out aimPivot, out muzzlePoint);
        }

        private static GameObject SelectSoldierPrefab(UnitArchetype archetype, BattlefieldVisualLibrary lib)
        {
            if (archetype.Faction == Faction.ImperialJapan)
            {
                return lib.IjaKhakiSoldierPrefab;
            }
            if (archetype.Role == UnitRole.AssaultSquad && lib.RocSlateSoldierPrefab != null)
            {
                return lib.RocSlateSoldierPrefab;
            }
            return lib.RocOliveSoldierPrefab != null ? lib.RocOliveSoldierPrefab : lib.RocSlateSoldierPrefab;
        }

        private static void BuildRealisticTank(
            Transform parent,
            GameObject tankPrefab,
            out Transform turretPivot,
            out Transform muzzlePoint)
        {
            var tank = Object.Instantiate(tankPrefab, parent);
            tank.name = "Type95_TankModel";
            tank.transform.localPosition = Vector3.zero;
            tank.transform.localRotation = Quaternion.identity;
            StripChildColliders(tank);

            // 查找真实独立旋转炮塔与炮口挂点
            turretPivot = FindDescendantByName(tank.transform, "TurretPivot");
            if (turretPivot == null) turretPivot = FindDescendantByName(tank.transform, "Carro_Armato_M13_40_Turret");
            if (turretPivot == null) turretPivot = tank.transform;

            muzzlePoint = FindDescendantByName(tank.transform, "Muzzle");
            if (muzzlePoint == null)
            {
                muzzlePoint = new GameObject("Muzzle").transform;
                muzzlePoint.SetParent(turretPivot, false);
                muzzlePoint.localPosition = new Vector3(0f, 0.1f, 2.15f);
            }
        }

        private static void BuildRealisticInfantrySquad(
            Transform parent,
            UnitArchetype archetype,
            GameObject soldierPrefab,
            List<Transform> members,
            List<Animator> animators,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            Vector3[] offsets =
            {
                new Vector3(0.05f, 0f, 0.52f),
                new Vector3(-1.05f, 0f, -0.08f),
                new Vector3(1.02f, 0f, -0.14f),
                new Vector3(-0.62f, 0f, -0.95f),
                new Vector3(0.68f, 0f, -0.90f)
            };
            float[] yawJitter = { -4f, 6f, -7f, 5f, -5f };

            aimPivot = parent;
            muzzlePoint = null;
            int count = Mathf.Clamp(archetype.SquadSize, 1, offsets.Length);

            for (int i = 0; i < count; i++)
            {
                var soldier = SpawnRiggedSoldier(
                    $"Soldier_{i + 1}",
                    parent,
                    soldierPrefab,
                    offsets[i],
                    yawJitter[i],
                    animators,
                    out var soldierMuzzle);
                members.Add(soldier);
                if (i == 0)
                {
                    muzzlePoint = soldierMuzzle;
                }
            }
        }

        private static void BuildRealisticAntiTankGun(
            Transform parent,
            GameObject atGunPrefab,
            GameObject soldierPrefab,
            List<Transform> members,
            List<Animator> animators,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var gun = Object.Instantiate(atGunPrefab, parent);
            gun.name = "PaK36_37mmGun";
            gun.transform.localPosition = Vector3.zero;
            gun.transform.localRotation = Quaternion.identity;
            StripChildColliders(gun);

            aimPivot = gun.transform;
            muzzlePoint = FindDescendantByName(gun.transform, "Muzzle");
            if (muzzlePoint == null)
            {
                muzzlePoint = new GameObject("Muzzle").transform;
                muzzlePoint.SetParent(aimPivot, false);
                muzzlePoint.localPosition = new Vector3(0f, 0.92f, 2.35f);
            }

            members.Add(SpawnRiggedSoldier("Gunner", parent, soldierPrefab, new Vector3(-0.68f, 0f, -0.78f), 12f, animators, out _));
            members.Add(SpawnRiggedSoldier("Loader", parent, soldierPrefab, new Vector3(0.68f, 0f, -0.78f), -12f, animators, out _));
            members.Add(SpawnRiggedSoldier("Commander", parent, soldierPrefab, new Vector3(0f, 0f, -1.55f), 0f, animators, out _));
        }

        private static void BuildRealisticHeavyMgTeam(
            Transform parent,
            BattlefieldVisualLibrary lib,
            GameObject soldierPrefab,
            List<Transform> members,
            List<Animator> animators,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var mg = Object.Instantiate(lib.HeavyMgPrefab, parent);
            mg.name = "HeavyMgMount";
            mg.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            mg.transform.localRotation = Quaternion.identity;
            StripChildColliders(mg);

            if (lib.AmmoCratePrefab != null)
            {
                var crate = Object.Instantiate(lib.AmmoCratePrefab, mg.transform);
                crate.name = "MgAmmoCrate";
                crate.transform.localPosition = new Vector3(0.45f, 0f, 0.10f);
                crate.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
                crate.transform.localScale = Vector3.one * 0.72f;
                StripChildColliders(crate);
            }

            aimPivot = mg.transform;
            muzzlePoint = FindDescendantByName(mg.transform, "Muzzle");
            if (muzzlePoint == null)
            {
                muzzlePoint = new GameObject("Muzzle").transform;
                muzzlePoint.SetParent(aimPivot, false);
                muzzlePoint.localPosition = new Vector3(0f, 0.88f, 1.35f);
            }

            members.Add(SpawnRiggedSoldier("Gunner", parent, soldierPrefab, new Vector3(0f, 0f, -0.58f), 0f, animators, out _));
            members.Add(SpawnRiggedSoldier("Loader", parent, soldierPrefab, new Vector3(-0.85f, 0f, -0.30f), 18f, animators, out _));
            members.Add(SpawnRiggedSoldier("Spotter", parent, soldierPrefab, new Vector3(0.85f, 0f, -0.35f), -16f, animators, out _));
        }

        private static void BuildRealisticMortarTeam(
            Transform parent,
            BattlefieldVisualLibrary lib,
            GameObject soldierPrefab,
            List<Transform> members,
            List<Animator> animators,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            aimPivot = new GameObject("MortarPivot").transform;
            aimPivot.SetParent(parent, false);

            Material steelMat = lib.GunMetalMaterial != null
                ? lib.GunMetalMaterial
                : BattlefieldMaterials.GetSolidLit("GunSteel", BattlefieldPalette.GunsmokeShadow, 0.52f, 0.78f);

            // 82mm 迫击炮/八九式掷弹筒座钣、双脚架与55°高仰角炮管 + 实景弹药箱
            CreatePart(PrimitiveType.Cube, "BasePlate", aimPivot, new Vector3(0f, 0.06f, 0.15f), new Vector3(0.58f, 0.10f, 0.58f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cylinder, "MortarTube", aimPivot, new Vector3(0f, 0.65f, 0.45f), new Vector3(0.14f, 0.66f, 0.14f), new Vector3(36f, 0f, 0f), steelMat);
            CreatePart(PrimitiveType.Cube, "BipodL", aimPivot, new Vector3(-0.22f, 0.42f, 0.64f), new Vector3(0.05f, 0.82f, 0.05f), new Vector3(-12f, 0f, -22f), steelMat);
            CreatePart(PrimitiveType.Cube, "BipodR", aimPivot, new Vector3(0.22f, 0.42f, 0.64f), new Vector3(0.05f, 0.82f, 0.05f), new Vector3(-12f, 0f, 22f), steelMat);

            if (lib.AmmoCratePrefab != null)
            {
                var crate = Object.Instantiate(lib.AmmoCratePrefab, aimPivot);
                crate.name = "MortarShellCrate";
                crate.transform.localPosition = new Vector3(0.68f, 0f, 0.05f);
                crate.transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
                crate.transform.localScale = Vector3.one * 0.9f;
                StripChildColliders(crate);
            }

            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(aimPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 1.28f, 0.86f);

            members.Add(SpawnRiggedSoldier("Mortarman", parent, soldierPrefab, new Vector3(-0.68f, 0f, -0.35f), 22f, animators, out _));
            members.Add(SpawnRiggedSoldier("AmmoBearer", parent, soldierPrefab, new Vector3(0.75f, 0f, -0.52f), -18f, animators, out _));
            members.Add(SpawnRiggedSoldier("Spotter", parent, soldierPrefab, new Vector3(0f, 0f, -1.08f), 0f, animators, out _));
        }

        private static Transform SpawnRiggedSoldier(
            string name,
            Transform parent,
            GameObject soldierPrefab,
            Vector3 localPos,
            float localYawDeg,
            List<Animator> animators,
            out Transform muzzle)
        {
            var soldier = Object.Instantiate(soldierPrefab, parent);
            soldier.name = name;
            soldier.transform.localPosition = localPos;
            soldier.transform.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);
            StripChildColliders(soldier);

            var anim = soldier.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animators.Add(anim);
            }

            muzzle = FindDescendantByName(soldier.transform, "Muzzle");
            if (muzzle == null)
            {
                muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(soldier.transform, false);
                muzzle.localPosition = new Vector3(0.18f, 1.32f, 0.95f);
            }

            return soldier.transform;
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDescendantByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static void StripChildColliders(GameObject root)
        {
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (Application.isPlaying) Object.Destroy(cols[i]);
                else Object.DestroyImmediate(cols[i]);
            }
        }

        private static List<Transform> BuildFallbackUnit(
            Transform parent,
            UnitArchetype archetype,
            bool isRoc,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var members = new List<Transform>();
            Material uniformMat = isRoc
                ? BattlefieldMaterials.GetSolidLit("RocUniform", BattlefieldPalette.NationalistOlive, 0.16f)
                : BattlefieldMaterials.GetSolidLit("IjaUniform", BattlefieldPalette.ImperialKhaki, 0.16f);
            Material steelMat = BattlefieldMaterials.GetSolidLit("GunSteel", BattlefieldPalette.GunsmokeShadow, 0.45f, 0.65f);

            aimPivot = parent;
            if (archetype.Role == UnitRole.LightTank)
            {
                CreatePart(PrimitiveType.Cube, "Hull", parent, new Vector3(0f, 0.7f, 0f), new Vector3(1.9f, 0.9f, 3.6f), Vector3.zero, uniformMat);
                turretFallback(parent, steelMat, out aimPivot, out muzzlePoint);
                members.Add(aimPivot);
                return members;
            }

            var root = new GameObject("FallbackMember").transform;
            root.SetParent(parent, false);
            CreatePart(PrimitiveType.Cube, "Body", root, new Vector3(0f, 0.85f, 0f), new Vector3(0.45f, 1.5f, 0.3f), Vector3.zero, uniformMat);
            members.Add(root);
            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(root, false);
            muzzlePoint.localPosition = new Vector3(0.15f, 1.1f, 0.9f);
            return members;
        }

        private static void turretFallback(Transform parent, Material steelMat, out Transform turretPivot, out Transform muzzlePoint)
        {
            turretPivot = new GameObject("TurretPivot").transform;
            turretPivot.SetParent(parent, false);
            turretPivot.localPosition = new Vector3(0f, 1.4f, 0.1f);
            CreatePart(PrimitiveType.Cylinder, "Turret", turretPivot, Vector3.zero, new Vector3(1.2f, 0.4f, 1.2f), Vector3.zero, steelMat);
            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(turretPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 0.05f, 2.2f);
        }

        private static GameObject CreatePart(
            PrimitiveType primitiveType,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material material)
        {
            var go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = material;
            return go;
        }
    }
}
