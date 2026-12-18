using System.Collections.Generic;
using UnityEngine;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 按视觉圣经组装高辨识度复合剪影单位（德械钢盔步兵、民24/九二式重机枪、PaK36战防炮、迫击炮、九五式轻坦），
    /// 绝不使用裸胶囊；所有缩放后的几何子件均剥离冗余 Collider，仅在根节点放置精确 BoxCollider。
    /// </summary>
    public static class BattlefieldUnitBuilder
    {
        public static List<Transform> BuildUnitModel(
            Transform parent,
            UnitArchetype archetype,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var members = new List<Transform>();
            bool isRoc = archetype.Faction == Faction.Nationalist;

            Material uniformMat = isRoc
                ? BattlefieldMaterials.GetSolidLit("RocUniform", BattlefieldPalette.NationalistOlive, 0.16f)
                : BattlefieldMaterials.GetSolidLit("IjaUniform", BattlefieldPalette.ImperialKhaki, 0.16f);

            Material helmetMat = isRoc
                ? BattlefieldMaterials.GetSolidLit("RocHelmet", BattlefieldPalette.NationalistHelmet, 0.35f, 0.35f)
                : BattlefieldMaterials.GetSolidLit("IjaHelmet", Color.Lerp(BattlefieldPalette.ImperialKhaki, BattlefieldPalette.GunsmokeShadow, 0.32f), 0.32f, 0.3f);

            Material skinMat = BattlefieldMaterials.GetSolidLit("SkinTone", new Color(0.76f, 0.62f, 0.50f, 1f), 0.2f);
            Material woodMat = BattlefieldMaterials.GetSolidLit("RifleWood", BattlefieldPalette.TimberWood, 0.25f);
            Material steelMat = BattlefieldMaterials.GetSolidLit("GunSteel", BattlefieldPalette.GunsmokeShadow, 0.45f, 0.65f);
            Material armorMat = BattlefieldMaterials.GetSolidLit("IjaArmor", BattlefieldPalette.ImperialArmor, 0.28f, 0.35f);
            Material accentMat = BattlefieldMaterials.GetSolidLit(
                isRoc ? "RocBadge" : "IjaBadge",
                isRoc ? BattlefieldPalette.SupplyCyan : BattlefieldPalette.PinnedDangerRed,
                0.2f);

            if (archetype.Role == UnitRole.LightTank)
            {
                BuildType95Tank(parent, armorMat, steelMat, accentMat, out aimPivot, out muzzlePoint);
                members.Add(aimPivot);
                return members;
            }

            if (archetype.Role == UnitRole.AntiTankGun)
            {
                BuildAntiTankGun(parent, uniformMat, helmetMat, skinMat, steelMat, woodMat, accentMat, members, out aimPivot, out muzzlePoint);
                return members;
            }

            if (archetype.Role == UnitRole.HeavyMachineGun)
            {
                BuildHeavyMgTeam(parent, uniformMat, helmetMat, skinMat, steelMat, woodMat, accentMat, members, out aimPivot, out muzzlePoint);
                return members;
            }

            if (archetype.Role == UnitRole.MortarTeam || archetype.Role == UnitRole.GrenadeDischarger)
            {
                BuildMortarTeam(parent, uniformMat, helmetMat, skinMat, steelMat, woodMat, accentMat, members, out aimPivot, out muzzlePoint);
                return members;
            }

            // 步兵班 / 敢死突击班（5人复合剪影散兵队形）
            Vector3[] offsets =
            {
                new Vector3(0f, 0f, 0.45f),
                new Vector3(-0.95f, 0f, -0.1f),
                new Vector3(0.95f, 0f, -0.1f),
                new Vector3(-0.6f, 0f, -0.85f),
                new Vector3(0.6f, 0f, -0.85f)
            };

            aimPivot = parent;
            muzzlePoint = null;
            int count = Mathf.Clamp(archetype.SquadSize, 1, offsets.Length);
            for (int i = 0; i < count; i++)
            {
                bool hasLmgOrBlade = i == 0;
                var soldier = BuildSoldier(
                    $"Soldier_{i + 1}",
                    parent,
                    offsets[i],
                    uniformMat,
                    helmetMat,
                    skinMat,
                    woodMat,
                    steelMat,
                    accentMat,
                    isRoc,
                    archetype.Role == UnitRole.AssaultSquad && hasLmgOrBlade,
                    out var soldierMuzzle);
                members.Add(soldier);
                if (i == 0)
                {
                    muzzlePoint = soldierMuzzle;
                }
            }

            return members;
        }

        private static Transform BuildSoldier(
            string name,
            Transform parent,
            Vector3 localPos,
            Material uniformMat,
            Material helmetMat,
            Material skinMat,
            Material woodMat,
            Material steelMat,
            Material accentMat,
            bool isRoc,
            bool hasBroadSword,
            out Transform muzzle)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;

            // 双腿（微斜站姿，绝不呈僵直管状）
            CreatePart(PrimitiveType.Cube, "LegL", root, new Vector3(-0.12f, 0.34f, 0f), new Vector3(0.14f, 0.68f, 0.16f), new Vector3(4f, 0f, -3f), uniformMat);
            CreatePart(PrimitiveType.Cube, "LegR", root, new Vector3(0.12f, 0.34f, -0.05f), new Vector3(0.14f, 0.68f, 0.16f), new Vector3(-5f, 0f, 3f), uniformMat);

            // 军服躯干 + 武装带 + 背包
            CreatePart(PrimitiveType.Cube, "Torso", root, new Vector3(0f, 0.96f, 0f), new Vector3(0.42f, 0.56f, 0.25f), new Vector3(6f, 0f, 0f), uniformMat);
            CreatePart(PrimitiveType.Cube, "Pack", root, new Vector3(0f, 0.98f, -0.18f), new Vector3(0.32f, 0.38f, 0.14f), new Vector3(6f, 0f, 0f), woodMat);
            // 肩部识别色块（俯视清晰分辨敌我）
            CreatePart(PrimitiveType.Cube, "CollarBadge", root, new Vector3(0f, 1.24f, 0.04f), new Vector3(0.36f, 0.06f, 0.20f), Vector3.zero, accentMat);

            // 头部与特征钢盔（国军 M35 宽檐钢盔 vs 日军九十式圆顶盔+帽垂）
            CreatePart(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 1.40f, 0.03f), new Vector3(0.24f, 0.26f, 0.24f), Vector3.zero, skinMat);
            CreatePart(PrimitiveType.Sphere, "HelmetDome", root, new Vector3(0f, 1.49f, 0.02f), new Vector3(0.32f, 0.22f, 0.34f), new Vector3(-4f, 0f, 0f), helmetMat);
            if (isRoc)
            {
                // 德械 M35 特征后檐
                CreatePart(PrimitiveType.Cube, "HelmetBrim", root, new Vector3(0f, 1.43f, -0.04f), new Vector3(0.34f, 0.07f, 0.38f), new Vector3(-8f, 0f, 0f), helmetMat);
            }
            else
            {
                // 日军钢盔/军帽防晒布轮廓特征
                CreatePart(PrimitiveType.Cube, "NeckFlap", root, new Vector3(0f, 1.33f, -0.12f), new Vector3(0.26f, 0.20f, 0.05f), new Vector3(10f, 0f, 0f), uniformMat);
            }

            // 武器（中正式/三八式长步枪，或敢死队大刀+盒子炮）
            if (hasBroadSword)
            {
                CreatePart(PrimitiveType.Cube, "Blade", root, new Vector3(0.28f, 1.15f, 0.32f), new Vector3(0.05f, 0.16f, 0.85f), new Vector3(-28f, 12f, 0f), steelMat);
                CreatePart(PrimitiveType.Cube, "Pistol", root, new Vector3(-0.22f, 1.02f, 0.28f), new Vector3(0.07f, 0.09f, 0.38f), Vector3.zero, steelMat);
            }
            else
            {
                CreatePart(PrimitiveType.Cube, "RifleStock", root, new Vector3(0.22f, 0.98f, 0.26f), new Vector3(0.07f, 0.11f, 0.62f), new Vector3(-4f, -8f, 0f), woodMat);
                CreatePart(PrimitiveType.Cube, "RifleBarrel", root, new Vector3(0.18f, 1.01f, 0.72f), new Vector3(0.045f, 0.045f, 0.65f), new Vector3(-4f, -8f, 0f), steelMat);
            }

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0.16f, 1.04f, 1.12f);
            return root;
        }

        private static void BuildHeavyMgTeam(
            Transform parent,
            Material uniformMat,
            Material helmetMat,
            Material skinMat,
            Material steelMat,
            Material woodMat,
            Material accentMat,
            List<Transform> members,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            aimPivot = new GameObject("WeaponPivot").transform;
            aimPivot.SetParent(parent, false);

            // 重机枪三脚架 + 粗壮水冷/散热枪管 + 弹箱
            CreatePart(PrimitiveType.Cube, "TripodBase", aimPivot, new Vector3(0f, 0.42f, 0.45f), new Vector3(0.68f, 0.10f, 0.72f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cube, "MgBody", aimPivot, new Vector3(0f, 0.78f, 0.50f), new Vector3(0.22f, 0.22f, 0.92f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cylinder, "MgBarrel", aimPivot, new Vector3(0f, 0.80f, 1.15f), new Vector3(0.12f, 0.48f, 0.12f), new Vector3(90f, 0f, 0f), steelMat);
            CreatePart(PrimitiveType.Cube, "AmmoBox", aimPivot, new Vector3(0.32f, 0.62f, 0.48f), new Vector3(0.24f, 0.24f, 0.34f), Vector3.zero, woodMat);

            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(aimPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 0.80f, 1.65f);

            bool isRoc = uniformMat.name.Contains("Roc");
            members.Add(BuildSoldier("Gunner", parent, new Vector3(0f, -0.18f, -0.45f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("Loader", parent, new Vector3(-0.75f, -0.15f, -0.25f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("Spotter", parent, new Vector3(0.75f, -0.15f, -0.25f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
        }

        private static void BuildAntiTankGun(
            Transform parent,
            Material uniformMat,
            Material helmetMat,
            Material skinMat,
            Material steelMat,
            Material woodMat,
            Material accentMat,
            List<Transform> members,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            aimPivot = new GameObject("GunPivot").transform;
            aimPivot.SetParent(parent, false);

            // 德制 PaK 36 37mm 战防炮特征：双轮 + 倾斜防盾 + 细长高初速炮管 + 岔开大架
            CreatePart(PrimitiveType.Cylinder, "WheelL", aimPivot, new Vector3(-0.78f, 0.46f, 0.25f), new Vector3(0.88f, 0.14f, 0.88f), new Vector3(0f, 0f, 90f), steelMat);
            CreatePart(PrimitiveType.Cylinder, "WheelR", aimPivot, new Vector3(0.78f, 0.46f, 0.25f), new Vector3(0.88f, 0.14f, 0.88f), new Vector3(0f, 0f, 90f), steelMat);
            CreatePart(PrimitiveType.Cube, "GunShield", aimPivot, new Vector3(0f, 0.92f, 0.48f), new Vector3(1.38f, 0.92f, 0.12f), new Vector3(-16f, 0f, 0f), uniformMat);
            CreatePart(PrimitiveType.Cylinder, "AtBarrel", aimPivot, new Vector3(0f, 0.96f, 1.45f), new Vector3(0.11f, 1.15f, 0.11f), new Vector3(90f, 0f, 0f), steelMat);
            CreatePart(PrimitiveType.Cube, "TrailL", aimPivot, new Vector3(-0.48f, 0.26f, -0.78f), new Vector3(0.14f, 0.14f, 1.85f), new Vector3(8f, -18f, 0f), steelMat);
            CreatePart(PrimitiveType.Cube, "TrailR", aimPivot, new Vector3(0.48f, 0.26f, -0.78f), new Vector3(0.14f, 0.14f, 1.85f), new Vector3(8f, 18f, 0f), steelMat);

            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(aimPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 0.96f, 2.65f);

            bool isRoc = uniformMat.name.Contains("Roc");
            members.Add(BuildSoldier("Gunner", parent, new Vector3(-0.55f, -0.10f, -0.55f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("Loader", parent, new Vector3(0.55f, -0.10f, -0.55f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("Commander", parent, new Vector3(0f, 0f, -1.15f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
        }

        private static void BuildMortarTeam(
            Transform parent,
            Material uniformMat,
            Material helmetMat,
            Material skinMat,
            Material steelMat,
            Material woodMat,
            Material accentMat,
            List<Transform> members,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            aimPivot = new GameObject("MortarPivot").transform;
            aimPivot.SetParent(parent, false);

            // 82mm 迫击炮 / 掷弹筒座钣 + 55° 高仰角炮管 + 双脚架
            CreatePart(PrimitiveType.Cube, "BasePlate", aimPivot, new Vector3(0f, 0.08f, 0.15f), new Vector3(0.62f, 0.12f, 0.62f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cylinder, "MortarTube", aimPivot, new Vector3(0f, 0.68f, 0.45f), new Vector3(0.16f, 0.68f, 0.16f), new Vector3(38f, 0f, 0f), steelMat);
            CreatePart(PrimitiveType.Cube, "ShellCrate", aimPivot, new Vector3(0.65f, 0.24f, 0.05f), new Vector3(0.45f, 0.36f, 0.52f), Vector3.zero, woodMat);

            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(aimPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 1.32f, 0.88f);

            bool isRoc = uniformMat.name.Contains("Roc");
            members.Add(BuildSoldier("Mortarman", parent, new Vector3(-0.62f, -0.15f, -0.25f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("AmmoBearer", parent, new Vector3(0.62f, -0.15f, -0.45f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
            members.Add(BuildSoldier("Spotter", parent, new Vector3(0f, 0f, -0.95f), uniformMat, helmetMat, skinMat, woodMat, steelMat, accentMat, isRoc, false, out _));
        }

        private static void BuildType95Tank(
            Transform parent,
            Material armorMat,
            Material steelMat,
            Material accentMat,
            out Transform turretPivot,
            out Transform muzzlePoint)
        {
            // 日军九五式轻型坦克（Ha-Go）：双履带、斜面车体、偏置炮塔、37mm 战车炮与车体鼓包机枪
            CreatePart(PrimitiveType.Cube, "TrackL", parent, new Vector3(-1.05f, 0.42f, 0f), new Vector3(0.46f, 0.78f, 3.85f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cube, "TrackR", parent, new Vector3(1.05f, 0.42f, 0f), new Vector3(0.46f, 0.78f, 3.85f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cube, "LowerHull", parent, new Vector3(0f, 0.68f, 0f), new Vector3(1.78f, 0.74f, 3.55f), Vector3.zero, armorMat);
            CreatePart(PrimitiveType.Cube, "UpperGlacis", parent, new Vector3(0f, 1.08f, 0.25f), new Vector3(1.62f, 0.48f, 2.55f), new Vector3(7f, 0f, 0f), armorMat);
            CreatePart(PrimitiveType.Cube, "EngineDeck", parent, new Vector3(0f, 0.96f, -1.25f), new Vector3(1.52f, 0.34f, 1.05f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cube, "FactionStripe", parent, new Vector3(0f, 1.35f, -0.95f), new Vector3(1.1f, 0.08f, 0.38f), Vector3.zero, accentMat);

            turretPivot = new GameObject("TurretPivot").transform;
            turretPivot.SetParent(parent, false);
            turretPivot.localPosition = new Vector3(-0.08f, 1.48f, 0.22f);

            CreatePart(PrimitiveType.Cylinder, "TurretBody", turretPivot, Vector3.zero, new Vector3(1.24f, 0.38f, 1.24f), Vector3.zero, armorMat);
            CreatePart(PrimitiveType.Cylinder, "Cupola", turretPivot, new Vector3(-0.10f, 0.42f, -0.10f), new Vector3(0.54f, 0.16f, 0.54f), Vector3.zero, armorMat);
            CreatePart(PrimitiveType.Cube, "Mantlet", turretPivot, new Vector3(0f, 0.04f, 0.62f), new Vector3(0.44f, 0.32f, 0.28f), Vector3.zero, steelMat);
            CreatePart(PrimitiveType.Cylinder, "MainGun37mm", turretPivot, new Vector3(0f, 0.05f, 1.48f), new Vector3(0.13f, 0.88f, 0.13f), new Vector3(90f, 0f, 0f), steelMat);

            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(turretPivot, false);
            muzzlePoint.localPosition = new Vector3(0f, 0.05f, 2.38f);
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

            // 剥离缩放原语的默认 Collider，避免非均匀缩放引发胶囊体穹顶碰撞异常
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(col);
                }
                else
                {
                    Object.DestroyImmediate(col);
                }
            }

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = material;
            }
            return go;
        }
    }
}
