using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.AI;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 单个 SimUnit 的 3D 表现与 NavMesh 寻路控制器：
    /// 驱动《英雄连3》风格的单兵独立行动代理（SoldierMemberAgent）、掩体边缘吸附跪射、
    /// 交错火力与换弹/掷弹/受击/阵亡动画、真实坦克炮塔后坐力与战术头顶状态条。
    /// </summary>
    public class UnitView : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public SimUnit SimUnit { get; private set; }
        public Transform MuzzlePoint { get; private set; }
        public bool IsSelected { get; private set; }

        private NavMeshAgent _agent;
        private Transform _aimPivot;
        private Vector3 _aimPivotBaseLocalPos;
        private List<SoldierMemberAgent> _soldiers = new List<SoldierMemberAgent>();
        private CoverWallView[] _sceneCovers;
        private float _animSeed;

        private GameObject _selectionRing;
        private Transform _statusAnchor;
        private Transform _hpFill;
        private Transform _suppFill;
        private MeshRenderer _coverShieldRenderer;
        private MeshRenderer _supplyPipRenderer;
        private float _recoilTimer;
        private float _lastKnownHp;
        private int _lastAliveCount;
        private float _combatRecentTimer;
        private int _shotRoundRobin;

        public void Initialize(SimUnit simUnit, BattlefieldVisualLibrary visualLibrary = null)
        {
            SimUnit = simUnit;
            UnitId = simUnit.Id;
            _animSeed = (simUnit.Id * 1.73f) % 6.28f;
            _lastKnownHp = simUnit.Health;
            _lastAliveCount = simUnit.AliveMembers;

            // 1. 先定位到真实 NavMesh 坐标，再装配独立单兵代理
            var box = gameObject.AddComponent<BoxCollider>();
            if (simUnit.Archetype.IsArmored)
            {
                box.center = new Vector3(0f, 1.05f, 0f);
                box.size = new Vector3(2.4f, 2.1f, 4.1f);
            }
            else
            {
                box.center = new Vector3(0f, 0.95f, -0.15f);
                box.size = new Vector3(3.1f, 1.9f, 2.9f);
            }

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = simUnit.Archetype.MoveSpeed;
            _agent.angularSpeed = simUnit.Archetype.TurnSpeedDeg;
            _agent.acceleration = simUnit.Archetype.IsArmored ? 7.5f : 14f;
            _agent.radius = simUnit.Archetype.IsArmored ? 1.45f : 0.90f;
            _agent.height = 1.9f;
            _agent.stoppingDistance = 0.6f;
            _agent.autoBraking = true;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            _agent.avoidancePriority = simUnit.Archetype.IsArmored ? 35 : 55;

            Vector3 spawnPos = new Vector3(simUnit.Position.x, 0f, simUnit.Position.y);
            if (NavMesh.SamplePosition(spawnPos, out var hit, 6f, NavMesh.AllAreas))
            {
                spawnPos = hit.position;
            }
            transform.position = spawnPos;
            _agent.Warp(spawnPos);
            SimUnit.Position = new float2(spawnPos.x, spawnPos.z);

            Vector3 initialFwd = new Vector3(simUnit.Forward.x, 0f, simUnit.Forward.y);
            if (initialFwd.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(initialFwd.normalized, Vector3.up);
            }

            // 2. 构建 1938 历史差异化模型与独立单兵代理
            _soldiers = BattlefieldUnitBuilder.BuildUnitModel(
                transform,
                simUnit.Archetype,
                visualLibrary,
                out _aimPivot,
                out var muzzle);

            MuzzlePoint = muzzle != null ? muzzle : transform;
            if (_aimPivot != null)
            {
                _aimPivotBaseLocalPos = _aimPivot.localPosition;
            }

            // 让每名步兵以正确的初始世界坐标独立启动（绝不锁死在班组父节点刚体上）
            for (int i = 0; i < _soldiers.Count; i++)
            {
                var s = _soldiers[i];
                Vector3 slotWorld = transform.TransformPoint(s.BaseLocalOffset);
                s.Initialize(s.SlotIndex, s.BaseLocalOffset, s.StanceRole, s.MuzzlePoint, slotWorld, transform.rotation, _animSeed + i * 2.13f);
            }

            _sceneCovers = FindObjectsByType<CoverWallView>();

            BuildSelectionRingAndOverheadHud();
            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (_selectionRing != null)
            {
                _selectionRing.SetActive(selected);
            }
        }

        public void NotifyShotFired()
        {
            _recoilTimer = 0.16f;
            _combatRecentTimer = 3.5f;

            // 交错触发班内 2~3 名存活士兵开火与换弹（绝不让全班机械同步抽搐！）
            if (_soldiers.Count > 0)
            {
                int aliveSoldiers = 0;
                for (int i = 0; i < _soldiers.Count; i++)
                {
                    if (!_soldiers[i].IsDead) aliveSoldiers++;
                }

                int volleyCount = Mathf.Min(aliveSoldiers, SimUnit.Archetype.Category == UnitCategory.SupportWeapon ? 2 : 3);
                for (int v = 0; v < volleyCount; v++)
                {
                    int idx = (_shotRoundRobin + v) % _soldiers.Count;
                    var s = _soldiers[idx];
                    if (!s.IsDead)
                    {
                        s.ScheduleShot(v * 0.09f + (idx % 3) * 0.04f);
                        if (v == 0 && s.MuzzlePoint != null)
                        {
                            MuzzlePoint = s.MuzzlePoint;
                        }
                    }
                }
                _shotRoundRobin = (_shotRoundRobin + 1) % Mathf.Max(1, _soldiers.Count);
            }
        }

        public void NotifyGrenadeThrown()
        {
            _combatRecentTimer = 4.0f;
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (!_soldiers[i].IsDead)
                {
                    _soldiers[i].TriggerGrenadeThrow();
                    break;
                }
            }
        }

        public void SyncWithSimulation(float dt, Camera mainCam)
        {
            if (SimUnit == null) return;

            if (!SimUnit.IsAlive)
            {
                // 全班阵亡时让剩余士兵触发真实倒地动画，延迟隐藏节点
                for (int i = 0; i < _soldiers.Count; i++)
                {
                    if (!_soldiers[i].IsDead)
                    {
                        _soldiers[i].TriggerDeath(i + UnitId);
                    }
                    _soldiers[i].SyncMember(dt, _soldiers[i].transform.position, transform.forward, 0f, false, false, SuppressionState.Normal);
                }

                if (_selectionRing != null) _selectionRing.SetActive(false);
                if (_statusAnchor != null) _statusAnchor.gameObject.SetActive(false);

                if (SimUnit.Archetype.IsArmored && gameObject.activeSelf)
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            if (SimUnit.Health < _lastKnownHp - 1.5f)
            {
                _combatRecentTimer = 4.0f;
                // 受伤时随机让一名存活士兵触发受击硬直
                if (_soldiers.Count > 0)
                {
                    int hitIdx = Mathf.Abs((int)(Time.time * 17f) + UnitId) % _soldiers.Count;
                    if (!_soldiers[hitIdx].IsDead)
                    {
                        _soldiers[hitIdx].TriggerDamageFlinch();
                    }
                }
            }
            _lastKnownHp = SimUnit.Health;

            // 减员时触发对应士兵的真实阵亡倒地动画
            int curAlive = SimUnit.AliveMembers;
            if (curAlive < _lastAliveCount && _soldiers.Count > 0)
            {
                for (int i = curAlive; i < _soldiers.Count; i++)
                {
                    if (!_soldiers[i].IsDead)
                    {
                        _soldiers[i].TriggerDeath(i + UnitId);
                    }
                }
            }
            _lastAliveCount = curAlive;

            UpdateNavigation(dt);
            UpdateVisualPose(dt);
            UpdateOverheadStatus(mainCam);
        }

        private void UpdateNavigation(float dt)
        {
            if (_agent == null || !_agent.isOnNavMesh) return;

            if (SimUnit.CurrentOrder == OrderType.Hold)
            {
                if (!_agent.isStopped)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
            }
            else
            {
                float speedMult = SimUnit.CurrentOrder == OrderType.Retreat
                    ? 1.38f
                    : (SimUnit.CurrentOrder == OrderType.ReverseMove
                        ? 0.65f
                        : TacticalCombatMath.GetMoveSpeedMultiplier(SimUnit.SuppressionState));
                _agent.speed = Mathf.Max(0.45f, SimUnit.Archetype.MoveSpeed * speedMult);
                _agent.updateRotation = SimUnit.CurrentOrder != OrderType.ReverseMove;

                Vector3 targetWorld = new Vector3(SimUnit.OrderDestination.x, transform.position.y, SimUnit.OrderDestination.y);
                float distToDest = Vector3.Distance(
                    new Vector3(transform.position.x, 0f, transform.position.z),
                    new Vector3(targetWorld.x, 0f, targetWorld.z));

                if (distToDest <= 1.05f &&
                    (SimUnit.CurrentOrder == OrderType.Move ||
                     SimUnit.CurrentOrder == OrderType.ReverseMove ||
                     SimUnit.CurrentOrder == OrderType.AttackMove))
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                    if (SimUnit.CurrentOrder != OrderType.AttackTarget)
                    {
                        SimUnit.CurrentOrder = OrderType.Hold;
                    }
                }
                else
                {
                    _agent.isStopped = false;
                    if (!_agent.hasPath || Vector3.Distance(_agent.destination, targetWorld) > 0.75f)
                    {
                        if (NavMesh.SamplePosition(targetWorld, out var navHit, 5f, NavMesh.AllAreas))
                        {
                            _agent.SetDestination(navHit.position);
                        }
                        else
                        {
                            _agent.SetDestination(targetWorld);
                        }
                    }
                }
            }

            if (SimUnit.CurrentOrder == OrderType.ReverseMove && _agent.velocity.sqrMagnitude > 0.1f)
            {
                Vector3 backDir = -new Vector3(_agent.velocity.x, 0f, _agent.velocity.z).normalized;
                Quaternion targetRot = Quaternion.LookRotation(backDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, SimUnit.Archetype.TurnSpeedDeg * dt);
            }
            else if (_agent.velocity.sqrMagnitude < 0.08f)
            {
                Vector3 desiredFwd = new Vector3(SimUnit.Forward.x, 0f, SimUnit.Forward.y);
                if (desiredFwd.sqrMagnitude > 0.01f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(desiredFwd.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, SimUnit.Archetype.TurnSpeedDeg * dt);
                }
            }

            SimUnit.Position = new float2(transform.position.x, transform.position.z);
            Vector3 fwd = transform.forward;
            SimUnit.Forward = math.normalizesafe(new float2(fwd.x, fwd.z), new float2(0f, 1f));
        }

        private void UpdateVisualPose(float dt)
        {
            _recoilTimer = Mathf.Max(0f, _recoilTimer - dt);
            _combatRecentTimer = Mathf.Max(0f, _combatRecentTimer - dt);

            if (SimUnit.Archetype.IsArmored)
            {
                if (_aimPivot != null && _aimPivot != transform)
                {
                    float recoilZ = _recoilTimer > 0f ? -0.14f * (_recoilTimer / 0.16f) : 0f;
                    _aimPivot.localPosition = _aimPivotBaseLocalPos + new Vector3(0f, 0f, recoilZ);
                }
                return;
            }

            float squadMoveSpeed = _agent != null ? _agent.velocity.magnitude : 0f;
            bool inCover = SimUnit.CurrentCover >= CoverLevel.Light;
            bool inCombat = _combatRecentTimer > 0f || SimUnit.CurrentOrder == OrderType.AttackTarget;
            CoverWallView nearestCover = (inCover && squadMoveSpeed < 0.35f && SimUnit.Archetype.Category == UnitCategory.Infantry)
                ? FindNearestActiveCover(transform.position)
                : null;

            Vector3 lookDir = new Vector3(SimUnit.Forward.x, 0f, SimUnit.Forward.y);
            if (lookDir.sqrMagnitude < 0.01f) lookDir = transform.forward;

            for (int i = 0; i < _soldiers.Count; i++)
            {
                var s = _soldiers[i];
                Vector3 desiredSlotWorld = ComputeSoldierSlotWorld(s, i, _soldiers.Count, nearestCover);
                s.SyncMember(dt, desiredSlotWorld, lookDir, Mathf.Max(squadMoveSpeed, SimUnit.Archetype.MoveSpeed), inCover, inCombat, SimUnit.SuppressionState);
            }
        }

        private Vector3 ComputeSoldierSlotWorld(SoldierMemberAgent s, int index, int total, CoverWallView cover)
        {
            // 若步兵班正依托沙袋/残垣掩体作战，则自动沿掩体背面一字排开蹲伏射击（标志性《英雄连3》掩体吸附！）
            if (cover != null && total > 1)
            {
                bool alongX = cover.HalfExtents.x >= cover.HalfExtents.y;
                float halfSpan = Mathf.Min(alongX ? cover.HalfExtents.x : cover.HalfExtents.y, 3.2f) * 0.85f;
                Vector3 tangent = alongX ? Vector3.right : Vector3.forward;
                Vector3 coverFwd = new Vector3(cover.ForwardNormal.x, 0f, cover.ForwardNormal.y).normalized;
                if (coverFwd.sqrMagnitude < 0.01f) coverFwd = Vector3.forward;

                // 判定单位位于掩体哪一侧，紧贴安全背面站位
                Vector3 toUnit = transform.position - cover.transform.position;
                float sideSign = Vector3.Dot(toUnit, coverFwd) >= 0f ? 1f : -1f;
                float depthOffset = (alongX ? cover.HalfExtents.y : cover.HalfExtents.x) + 0.85f + (index >= 4 ? 0.85f : 0f);
                int rowIndex = index < 4 ? index : (index - 4);
                int rowCount = index < 4 ? Mathf.Min(total, 4) : (total - 4);
                float t = rowCount <= 1 ? 0f : Mathf.Lerp(-halfSpan, halfSpan, rowIndex / (float)(rowCount - 1));

                Vector3 slot = cover.transform.position + tangent * t + coverFwd * (sideSign * depthOffset);
                slot.y = transform.position.y;
                return slot;
            }

            return transform.TransformPoint(s.BaseLocalOffset);
        }

        private CoverWallView FindNearestActiveCover(Vector3 worldPos)
        {
            if (_sceneCovers == null) return null;
            CoverWallView best = null;
            float bestDistSq = 24f;
            for (int i = 0; i < _sceneCovers.Length; i++)
            {
                var c = _sceneCovers[i];
                if (c == null || (c.SimCover != null && c.SimCover.IsDestroyed)) continue;
                float dSq = (c.transform.position - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                }
            }
            return best;
        }

        private void BuildSelectionRingAndOverheadHud()
        {
            _selectionRing = new GameObject("SelectionRing");
            _selectionRing.transform.SetParent(transform, false);
            float ringSize = SimUnit.Archetype.IsArmored ? 4.4f : (SimUnit.Archetype.SquadSize >= 7 ? 3.8f : 3.2f);
            _selectionRing.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            _selectionRing.transform.localScale = new Vector3(ringSize, 1f, ringSize);
            var ringMf = _selectionRing.AddComponent<MeshFilter>();
            ringMf.sharedMesh = BattlefieldMaterials.GetHollowRingMesh(0.84f, 40);
            var ringMr = _selectionRing.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = BattlefieldMaterials.GetSolidUnlit("SelectionRing", BattlefieldPalette.SelectionGold);
            ringMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            var anchor = new GameObject("OverheadStatus");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = new Vector3(0f, SimUnit.Archetype.IsArmored ? 3.25f : 2.85f, 0f);
            _statusAnchor = anchor.transform;

            CreateBarQuad("Bg", _statusAnchor, new Vector3(0f, 0f, 0.02f), new Vector3(2.15f, 0.36f, 1f),
                BattlefieldMaterials.GetSolidUnlit("HudBarBg", BattlefieldPalette.GunsmokeShadow));

            Color hpColor = SimUnit.Faction == Faction.Nationalist
                ? BattlefieldPalette.CoverHeavyGreen
                : BattlefieldPalette.PinnedDangerRed;
            _hpFill = CreateBarQuad("HpFill", _statusAnchor, new Vector3(0f, 0.06f, 0f), new Vector3(1.96f, 0.12f, 1f),
                BattlefieldMaterials.GetSolidUnlit($"Hp_{SimUnit.Faction}", hpColor)).transform;

            _suppFill = CreateBarQuad("SuppFill", _statusAnchor, new Vector3(0f, -0.09f, 0f), new Vector3(1.96f, 0.07f, 1f),
                BattlefieldMaterials.GetSolidUnlit("SuppFill", BattlefieldPalette.CoverLightYellow)).transform;

            var coverShield = CreateBarQuad("CoverShield", _statusAnchor, new Vector3(-1.26f, 0f, 0f), new Vector3(0.32f, 0.34f, 1f),
                BattlefieldMaterials.GetSolidUnlit("CoverHeavy", BattlefieldPalette.CoverHeavyGreen));
            _coverShieldRenderer = coverShield.GetComponent<MeshRenderer>();

            var supplyPip = CreateBarQuad("SupplyPip", _statusAnchor, new Vector3(1.26f, 0f, 0f), new Vector3(0.26f, 0.26f, 1f),
                BattlefieldMaterials.GetSolidUnlit("SupplyPip", BattlefieldPalette.SupplyCyan));
            _supplyPipRenderer = supplyPip.GetComponent<MeshRenderer>();
        }

        private void UpdateOverheadStatus(Camera mainCam)
        {
            if (_statusAnchor == null || mainCam == null) return;
            _statusAnchor.rotation = mainCam.transform.rotation;

            float hpRatio = Mathf.Clamp01(SimUnit.Health / Mathf.Max(1f, SimUnit.Archetype.MaxHealth));
            _hpFill.localScale = new Vector3(Mathf.Max(0.02f, 1.96f * hpRatio), 0.12f, 1f);
            _hpFill.localPosition = new Vector3(-(1.96f * (1f - hpRatio)) * 0.5f, 0.06f, 0f);

            float suppRatio = Mathf.Clamp01(SimUnit.Suppression);
            _suppFill.gameObject.SetActive(suppRatio > 0.04f);
            if (suppRatio > 0.04f)
            {
                _suppFill.localScale = new Vector3(1.96f * suppRatio, 0.07f, 1f);
                _suppFill.localPosition = new Vector3(-(1.96f * (1f - suppRatio)) * 0.5f, -0.09f, 0f);
                var suppMr = _suppFill.GetComponent<MeshRenderer>();
                suppMr.sharedMaterial = SimUnit.SuppressionState == SuppressionState.Pinned
                    ? BattlefieldMaterials.GetSolidUnlit("SuppPinned", BattlefieldPalette.PinnedDangerRed)
                    : BattlefieldMaterials.GetSolidUnlit("SuppWarn", BattlefieldPalette.CoverLightYellow);
            }

            if (_coverShieldRenderer != null)
            {
                bool hasCover = SimUnit.CurrentCover >= CoverLevel.Light;
                _coverShieldRenderer.gameObject.SetActive(hasCover);
                if (hasCover)
                {
                    _coverShieldRenderer.sharedMaterial = SimUnit.CurrentCover >= CoverLevel.Heavy
                        ? BattlefieldMaterials.GetSolidUnlit("CoverHeavy", BattlefieldPalette.CoverHeavyGreen)
                        : BattlefieldMaterials.GetSolidUnlit("CoverLight", BattlefieldPalette.CoverLightYellow);
                }
            }

            if (_supplyPipRenderer != null)
            {
                _supplyPipRenderer.gameObject.SetActive(SimUnit.IsInSupplyAura || SimUnit.Ammo <= 3);
                if (SimUnit.Ammo <= 3 && !SimUnit.IsInSupplyAura)
                {
                    _supplyPipRenderer.sharedMaterial = BattlefieldMaterials.GetSolidUnlit("AmmoLow", BattlefieldPalette.TracerAccent);
                }
                else
                {
                    _supplyPipRenderer.sharedMaterial = BattlefieldMaterials.GetSolidUnlit("SupplyPip", BattlefieldPalette.SupplyCyan);
                }
            }
        }

        private static GameObject CreateBarQuad(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localScale = localScale;
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return quad;
        }
    }
}
