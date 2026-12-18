using System.Collections.Generic;
using UnityEngine;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 1938 台儿庄史料单位装配器：
    /// 严格按历史编制人数与单兵职责装配肉眼可辨的差异化装备：
    /// - 国军德械步兵班（6人）：班长(驳壳枪+红袖标)、ZB-26轻机枪手(顶部竖直弹匣)、4名中正式步枪+刺刀手
    /// - 西北军第31师大刀敢死队（5人）：灰蓝布军装+布军帽+红绸大刀+盒子炮+胸挂木柄手榴弹
    /// - 日军濑谷步兵分队（8人）：土黄军装、分队长(战斗帽+指挥刀)、九六式轻机枪手、6名长刺刀三八式步枪手
    /// - 双阵营重武器肉眼区分：国军粗筒水冷民24式(4人) vs 日军散热片空冷九二式(4人)；国军82mm迫击炮(4人) vs 日军50mm八九式掷弹筒(3人)
    /// </summary>
    public static class BattlefieldUnitBuilder
    {
        public static List<SoldierMemberAgent> BuildUnitModel(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary visualLibrary,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var agents = new List<SoldierMemberAgent>();
            bool isRoc = archetype.Faction == Faction.Nationalist;

            if (visualLibrary != null)
            {
                if (archetype.Role == UnitRole.LightTank && visualLibrary.IjaType95TankPrefab != null)
                {
                    BuildRealisticTank(parent, visualLibrary.IjaType95TankPrefab, out aimPivot, out muzzlePoint);
                    return agents;
                }

                if (archetype.Role == UnitRole.AntiTankGun && visualLibrary.AntiTankGunPrefab != null)
                {
                    BuildAntiTankCrew(parent, archetype, visualLibrary, agents, out aimPivot, out muzzlePoint);
                    return agents;
                }

                if (archetype.Role == UnitRole.HeavyMachineGun)
                {
                    BuildHeavyMgCrew(parent, archetype, visualLibrary, isRoc, agents, out aimPivot, out muzzlePoint);
                    return agents;
                }

                if (archetype.Role == UnitRole.MortarTeam || archetype.Role == UnitRole.GrenadeDischarger)
                {
                    BuildMortarOrDischargerCrew(parent, archetype, visualLibrary, isRoc, agents, out aimPivot, out muzzlePoint);
                    return agents;
                }

                BuildHistoricalInfantrySquad(parent, archetype, visualLibrary, isRoc, agents, out aimPivot, out muzzlePoint);
                return agents;
            }

            // 极简保底回退（仅当无 VisualLibrary 的纯测试环境）
            aimPivot = parent;
            muzzlePoint = new GameObject("Muzzle").transform;
            muzzlePoint.SetParent(parent, false);
            muzzlePoint.localPosition = new Vector3(0f, 1.2f, 1.0f);
            return agents;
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

            turretPivot = FindDescendantByName(tank.transform, "TurretPivot")
                ?? FindDescendantByName(tank.transform, "Carro_Armato_M13_40_Turret")
                ?? tank.transform;

            muzzlePoint = FindDescendantByName(tank.transform, "Muzzle");
            if (muzzlePoint == null)
            {
                muzzlePoint = new GameObject("Muzzle").transform;
                muzzlePoint.SetParent(turretPivot, false);
                muzzlePoint.localPosition = new Vector3(0f, 0.1f, 2.15f);
            }
        }

        private static void BuildHistoricalInfantrySquad(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary lib,
            bool isRoc,
            List<SoldierMemberAgent> agents,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            aimPivot = parent;
            muzzlePoint = null;

            // 自然错落的《英雄连3》散兵线站位（支持 5 人大刀队 / 6 人德械班 / 8 人日军大分队）
            Vector3[] offsets =
            {
                new Vector3(0.05f, 0f, 0.72f),   // 0: 班长/分队长（靠前指挥）
                new Vector3(-1.15f, 0f, 0.35f),  // 1: 班用轻机枪射手（ZB-26 / 九六式，前排压制）
                new Vector3(1.18f, 0f, 0.25f),   // 2: 前排右翼步枪手（掩体自动跪射）
                new Vector3(-0.35f, 0f, -0.45f), // 3: 中坚步枪手
                new Vector3(0.55f, 0f, -0.58f),  // 4: 中坚步枪手
                new Vector3(-1.45f, 0f, -0.82f), // 5: 左后翼警戒/副射手
                new Vector3(1.52f, 0f, -0.88f),  // 6: 右后翼步枪手（日军7号）
                new Vector3(0.08f, 0f, -1.35f)   // 7: 压阵步枪手（日军8号）
            };

            int count = Mathf.Clamp(archetype.SquadSize, 1, offsets.Length);
            for (int i = 0; i < count; i++)
            {
                GameObject rolePrefab;
                SoldierStanceRole stance;
                string roleName;

                if (archetype.Role == UnitRole.AssaultSquad && isRoc)
                {
                    // 西北军第31师大刀敢死队（5人全部灰蓝布装+布帽+红绸大刀+盒子炮）
                    rolePrefab = lib.RocDadaoAssaultPrefab ?? lib.RocRiflemanPrefab;
                    stance = i < 2 ? SoldierStanceRole.KneelingCoverShooter : SoldierStanceRole.AssaultCharger;
                    roleName = i == 0 ? "DadaoLeader" : $"DadaoFighter_{i + 1}";
                }
                else if (isRoc)
                {
                    // 国军德械调整师 6 人班：1班长(驳壳枪) + 1 ZB-26轻机枪手 + 4中正式步枪手
                    if (i == 0)
                    {
                        rolePrefab = lib.RocOfficerPrefab ?? lib.RocRiflemanPrefab;
                        stance = SoldierStanceRole.OfficerLeader;
                        roleName = "SquadLeader_C96";
                    }
                    else if (i == 1)
                    {
                        rolePrefab = lib.RocZb26GunnerPrefab ?? lib.RocRiflemanPrefab;
                        stance = SoldierStanceRole.KneelingCoverShooter;
                        roleName = "Gunner_ZB26";
                    }
                    else
                    {
                        rolePrefab = lib.RocRiflemanPrefab;
                        stance = (i == 2 || i == 4) ? SoldierStanceRole.KneelingCoverShooter : SoldierStanceRole.StandingShooter;
                        roleName = $"Rifleman_Zhongzheng_{i}";
                    }
                }
                else
                {
                    // 侵华日军濑谷支队 8 人大分队：1分队长(指挥刀+战斗帽) + 1九六式轻机枪手 + 6三八式长刺刀步枪手
                    if (i == 0)
                    {
                        rolePrefab = lib.IjaOfficerPrefab ?? lib.IjaRiflemanPrefab;
                        stance = SoldierStanceRole.OfficerLeader;
                        roleName = "Buntaicho_Katana";
                    }
                    else if (i == 1)
                    {
                        rolePrefab = lib.IjaType96GunnerPrefab ?? lib.IjaRiflemanPrefab;
                        stance = SoldierStanceRole.KneelingCoverShooter;
                        roleName = "Gunner_Type96LMG";
                    }
                    else
                    {
                        rolePrefab = lib.IjaRiflemanPrefab;
                        stance = (i == 2 || i == 5) ? SoldierStanceRole.KneelingCoverShooter : SoldierStanceRole.StandingShooter;
                        roleName = $"Rifleman_Type38_{i}";
                    }
                }

                var agent = SpawnSoldierAgent(roleName, parent, rolePrefab, i, offsets[i], stance);
                if (agent != null)
                {
                    agents.Add(agent);
                    if (i == 0) muzzlePoint = agent.MuzzlePoint;
                }
            }
        }

        private static void BuildAntiTankCrew(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary lib,
            List<SoldierMemberAgent> agents,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            var gun = Object.Instantiate(lib.AntiTankGunPrefab, parent);
            gun.name = "PaK36_37mmGun";
            gun.transform.localPosition = Vector3.zero;
            gun.transform.localRotation = Quaternion.identity;
            StripChildColliders(gun);

            aimPivot = gun.transform;
            muzzlePoint = FindDescendantByName(gun.transform, "Muzzle") ?? CreateFallbackMuzzle(aimPivot, new Vector3(0f, 0.72f, 1.95f));

            // 4人炮组：跪姿瞄准手 + 跪姿装填手 + 炮长(驳壳枪) + 警戒弹药手
            AddCrewMember(agents, "Gunner", parent, lib.RocRiflemanPrefab, 0, new Vector3(-0.78f, 0f, -0.72f), SoldierStanceRole.HeavyGunnerKneel);
            AddCrewMember(agents, "Loader", parent, lib.RocRiflemanPrefab, 1, new Vector3(0.78f, 0f, -0.72f), SoldierStanceRole.HeavyGunnerKneel);
            AddCrewMember(agents, "Commander", parent, lib.RocOfficerPrefab ?? lib.RocRiflemanPrefab, 2, new Vector3(0f, 0f, -1.65f), SoldierStanceRole.OfficerLeader);
            AddCrewMember(agents, "AmmoEscort", parent, lib.RocRiflemanPrefab, 3, new Vector3(-1.35f, 0f, -1.35f), SoldierStanceRole.KneelingCoverShooter);
        }

        private static void BuildHeavyMgCrew(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary lib,
            bool isRoc,
            List<SoldierMemberAgent> agents,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            GameObject mgPrefab = isRoc ? lib.RocMg24Prefab : lib.IjaType92MgPrefab;
            if (mgPrefab != null)
            {
                var mg = Object.Instantiate(mgPrefab, parent);
                mg.name = isRoc ? "ROC_MG24_WaterCooled" : "IJA_Type92_AirCooled";
                mg.transform.localPosition = new Vector3(0f, 0f, 0.42f);
                mg.transform.localRotation = Quaternion.identity;
                StripChildColliders(mg);
                aimPivot = mg.transform;
                muzzlePoint = FindDescendantByName(mg.transform, "Muzzle") ?? CreateFallbackMuzzle(aimPivot, new Vector3(0f, 0.75f, 1.25f));
            }
            else
            {
                aimPivot = parent;
                muzzlePoint = CreateFallbackMuzzle(parent, new Vector3(0f, 0.8f, 1.3f));
            }

            GameObject riflePrefab = isRoc ? lib.RocRiflemanPrefab : lib.IjaRiflemanPrefab;
            GameObject officerPrefab = isRoc ? (lib.RocOfficerPrefab ?? riflePrefab) : (lib.IjaOfficerPrefab ?? riflePrefab);

            // 4人重机枪班组：跪姿正射手 + 跪姿供弹手 + 班长观察手 + 侧翼步枪护卫
            AddCrewMember(agents, "MgGunner", parent, riflePrefab, 0, new Vector3(0f, 0f, -0.58f), SoldierStanceRole.HeavyGunnerKneel);
            AddCrewMember(agents, "MgLoader", parent, riflePrefab, 1, new Vector3(-0.88f, 0f, -0.22f), SoldierStanceRole.HeavyGunnerKneel);
            AddCrewMember(agents, "MgSpotter", parent, officerPrefab, 2, new Vector3(0.92f, 0f, -0.35f), SoldierStanceRole.KneelingCoverShooter);
            AddCrewMember(agents, "MgEscort", parent, riflePrefab, 3, new Vector3(0.25f, 0f, -1.35f), SoldierStanceRole.StandingShooter);
        }

        private static void BuildMortarOrDischargerCrew(
            Transform parent,
            UnitArchetype archetype,
            BattlefieldVisualLibrary lib,
            bool isRoc,
            List<SoldierMemberAgent> agents,
            out Transform aimPivot,
            out Transform muzzlePoint)
        {
            GameObject weaponPrefab = isRoc ? lib.RocMortar82Prefab : lib.IjaKneeMortar89Prefab;
            if (weaponPrefab != null)
            {
                var w = Object.Instantiate(weaponPrefab, parent);
                w.name = isRoc ? "ROC_Type20_82mmMortar" : "IJA_Type89_KneeMortar";
                w.transform.localPosition = new Vector3(0f, 0f, 0.30f);
                w.transform.localRotation = Quaternion.identity;
                StripChildColliders(w);
                aimPivot = w.transform;
                muzzlePoint = FindDescendantByName(w.transform, "Muzzle") ?? CreateFallbackMuzzle(aimPivot, new Vector3(0f, 1.15f, 0.72f));
            }
            else
            {
                aimPivot = parent;
                muzzlePoint = CreateFallbackMuzzle(parent, new Vector3(0f, 1.15f, 0.72f));
            }

            GameObject riflePrefab = isRoc ? lib.RocRiflemanPrefab : lib.IjaRiflemanPrefab;
            GameObject officerPrefab = isRoc ? (lib.RocOfficerPrefab ?? riflePrefab) : (lib.IjaOfficerPrefab ?? riflePrefab);

            if (isRoc)
            {
                // 国军 20 式 82mm 迫击炮 4 人组
                AddCrewMember(agents, "MortarGunner", parent, riflePrefab, 0, new Vector3(-0.72f, 0f, -0.25f), SoldierStanceRole.HeavyGunnerKneel);
                AddCrewMember(agents, "MortarLoader", parent, riflePrefab, 1, new Vector3(0.72f, 0f, -0.25f), SoldierStanceRole.HeavyGunnerKneel);
                AddCrewMember(agents, "MortarSpotter", parent, officerPrefab, 2, new Vector3(0f, 0f, -1.18f), SoldierStanceRole.OfficerLeader);
                AddCrewMember(agents, "MortarGuard", parent, riflePrefab, 3, new Vector3(-1.25f, 0f, -1.05f), SoldierStanceRole.StandingShooter);
            }
            else
            {
                // 日军八九式掷弹筒 3 人精干游击小组（人数明显少于 82mm 迫击炮）
                AddCrewMember(agents, "DischargerOp", parent, riflePrefab, 0, new Vector3(-0.42f, 0f, -0.25f), SoldierStanceRole.HeavyGunnerKneel);
                AddCrewMember(agents, "AmmoBearer", parent, riflePrefab, 1, new Vector3(0.75f, 0f, -0.45f), SoldierStanceRole.KneelingCoverShooter);
                AddCrewMember(agents, "Escort", parent, riflePrefab, 2, new Vector3(-0.35f, 0f, -1.15f), SoldierStanceRole.StandingShooter);
            }
        }

        private static void AddCrewMember(
            List<SoldierMemberAgent> agents,
            string name,
            Transform parent,
            GameObject prefab,
            int index,
            Vector3 localOffset,
            SoldierStanceRole stance)
        {
            var agent = SpawnSoldierAgent(name, parent, prefab, index, localOffset, stance);
            if (agent != null) agents.Add(agent);
        }

        private static SoldierMemberAgent SpawnSoldierAgent(
            string name,
            Transform parent,
            GameObject prefab,
            int slotIndex,
            Vector3 localOffset,
            SoldierStanceRole stanceRole)
        {
            if (prefab == null) return null;

            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.identity;
            StripChildColliders(go);

            var muzzle = FindDescendantByName(go.transform, "Muzzle") ?? CreateFallbackMuzzle(go.transform, new Vector3(0.14f, 1.32f, 0.90f));
            var agent = go.GetComponent<SoldierMemberAgent>();
            if (agent == null) agent = go.AddComponent<SoldierMemberAgent>();
            // 先用临时世界坐标，待 UnitView.Warp 到 NavMesh 后再由 Initialize 精确对齐
            agent.Initialize(slotIndex, localOffset, stanceRole, muzzle, parent.TransformPoint(localOffset), parent.rotation, slotIndex + 1f);
            return agent;
        }

        private static Transform CreateFallbackMuzzle(Transform parent, Vector3 localPos)
        {
            var m = new GameObject("Muzzle").transform;
            m.SetParent(parent, false);
            m.localPosition = localPos;
            return m;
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
    }
}
