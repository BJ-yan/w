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
    /// 驱动 52 骨骼写实步兵 Animator（行军/瞄准/射击/压制伏地）、真实坦克炮塔后坐力、选中光环、
    /// 头顶血条/压制条/掩体盾标，并同步真实坐标回模拟层。
    /// </summary>
    public class UnitView : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int ShootHash = Animator.StringToHash("Shoot");
        private static readonly int PinnedHash = Animator.StringToHash("Pinned");

        public int UnitId { get; private set; }
        public SimUnit SimUnit { get; private set; }
        public Transform MuzzlePoint { get; private set; }
        public bool IsSelected { get; private set; }

        private NavMeshAgent _agent;
        private Transform _aimPivot;
        private Vector3 _aimPivotBaseLocalPos;
        private List<Transform> _members;
        private List<Animator> _animators;
        private float[] _memberBaseY;
        private Quaternion[] _memberBaseRot;
        private float _animSeed;

        private GameObject _selectionRing;
        private Transform _statusAnchor;
        private Transform _hpFill;
        private Transform _suppFill;
        private MeshRenderer _coverShieldRenderer;
        private MeshRenderer _supplyPipRenderer;
        private float _recoilTimer;
        private float _hitFlashTimer;
        private float _lastKnownHp;

        public void Initialize(SimUnit simUnit, BattlefieldVisualLibrary visualLibrary = null)
        {
            SimUnit = simUnit;
            UnitId = simUnit.Id;
            _animSeed = (simUnit.Id * 1.73f) % 6.28f;
            _lastKnownHp = simUnit.Health;

            // 1. 构建写实 3D 单位模型并采集人形 Animator
            _members = BattlefieldUnitBuilder.BuildUnitModel(
                transform,
                simUnit.Archetype,
                visualLibrary,
                out _aimPivot,
                out var muzzle,
                out _animators);

            MuzzlePoint = muzzle != null ? muzzle : transform;
            if (_aimPivot != null)
            {
                _aimPivotBaseLocalPos = _aimPivot.localPosition;
            }

            _memberBaseY = new float[_members.Count];
            _memberBaseRot = new Quaternion[_members.Count];
            for (int i = 0; i < _members.Count; i++)
            {
                _memberBaseY[i] = _members[i].localPosition.y;
                _memberBaseRot[i] = _members[i].localRotation;
            }

            // 2. 精确盒体选区 Collider（供鼠标点选与框选命中）
            var box = gameObject.AddComponent<BoxCollider>();
            if (simUnit.Archetype.IsArmored)
            {
                box.center = new Vector3(0f, 1.05f, 0f);
                box.size = new Vector3(2.4f, 2.1f, 4.1f);
            }
            else
            {
                box.center = new Vector3(0f, 0.95f, -0.15f);
                box.size = new Vector3(2.6f, 1.9f, 2.5f);
            }

            // 3. 配置 NavMeshAgent（不与 NavMeshObstacle 并存）
            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = simUnit.Archetype.MoveSpeed;
            _agent.angularSpeed = simUnit.Archetype.TurnSpeedDeg;
            _agent.acceleration = simUnit.Archetype.IsArmored ? 7.5f : 14f;
            _agent.radius = simUnit.Archetype.IsArmored ? 1.45f : 0.85f;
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
            _recoilTimer = 0.15f;
            if (_animators != null)
            {
                for (int i = 0; i < _animators.Count; i++)
                {
                    var a = _animators[i];
                    if (a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null)
                    {
                        a.SetTrigger(ShootHash);
                    }
                }
            }
        }

        public void SyncWithSimulation(float dt, Camera mainCam)
        {
            if (SimUnit == null) return;

            if (!SimUnit.IsAlive)
            {
                if (gameObject.activeSelf)
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            if (SimUnit.Health < _lastKnownHp - 0.1f)
            {
                _hitFlashTimer = 0.18f;
            }
            _lastKnownHp = SimUnit.Health;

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

            // 倒车时车头保持与行驶方向相反，保护正面装甲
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

            // 将 NavMesh 真实位置与朝向写回模拟层
            SimUnit.Position = new float2(transform.position.x, transform.position.z);
            Vector3 fwd = transform.forward;
            SimUnit.Forward = math.normalizesafe(new float2(fwd.x, fwd.z), new float2(0f, 1f));
        }

        private void UpdateVisualPose(float dt)
        {
            _recoilTimer = Mathf.Max(0f, _recoilTimer - dt);
            _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);

            float speed = _agent != null ? _agent.velocity.magnitude : 0f;
            bool moving = speed > 0.25f;
            SuppressionState suppState = SimUnit.SuppressionState;

            if (SimUnit.Archetype.IsArmored)
            {
                if (_aimPivot != null && _aimPivot != transform)
                {
                    float recoilZ = _recoilTimer > 0f ? -0.14f * (_recoilTimer / 0.15f) : 0f;
                    _aimPivot.localPosition = _aimPivotBaseLocalPos + new Vector3(0f, 0f, recoilZ);
                }
                return;
            }

            bool hasRiggedAnimators = _animators != null && _animators.Count > 0;
            int alive = SimUnit.AliveMembers;

            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m == null) continue;

                bool show = i < alive;
                if (m.gameObject.activeSelf != show)
                {
                    m.gameObject.SetActive(show);
                }
                if (!show) continue;

                if (hasRiggedAnimators && i < _animators.Count && _animators[i] != null && _animators[i].runtimeAnimatorController != null)
                {
                    var anim = _animators[i];
                    anim.SetFloat(SpeedHash, speed);
                    anim.SetBool(PinnedHash, suppState == SuppressionState.Pinned);

                    // 被机枪压制/钉死时士兵俯身贴地，直观反馈 CoH3 压制机制
                    float crouchOffset = suppState == SuppressionState.Pinned ? -0.34f : (suppState == SuppressionState.Suppressed ? -0.14f : 0f);
                    float crouchPitch = suppState == SuppressionState.Pinned ? 36f : (suppState == SuppressionState.Suppressed ? 14f : 0f);
                    var p = m.localPosition;
                    p.y = Mathf.Lerp(p.y, _memberBaseY[i] + crouchOffset, Mathf.Clamp01(dt * 8f));
                    m.localPosition = p;
                    m.localRotation = Quaternion.Slerp(
                        m.localRotation,
                        _memberBaseRot[i] * Quaternion.Euler(crouchPitch, 0f, 0f),
                        Mathf.Clamp01(dt * 8f));
                }
                else
                {
                    float phase = Time.time * (moving ? 9.5f : 2.2f) + _animSeed + i * 1.1f;
                    float bob = moving ? Mathf.Abs(Mathf.Sin(phase)) * 0.10f : Mathf.Sin(phase) * 0.025f;
                    float crouchOffset = suppState == SuppressionState.Pinned ? -0.32f : (suppState == SuppressionState.Suppressed ? -0.16f : 0f);
                    float crouchPitch = suppState == SuppressionState.Pinned ? 38f : (suppState == SuppressionState.Suppressed ? 16f : (moving ? 8f : 0f));

                    var p = m.localPosition;
                    p.y = _memberBaseY[i] + bob + crouchOffset;
                    m.localPosition = p;
                    float sway = moving ? Mathf.Sin(phase) * 5f : 0f;
                    m.localRotation = _memberBaseRot[i] * Quaternion.Euler(crouchPitch, 0f, sway);
                }
            }
        }

        private void BuildSelectionRingAndOverheadHud()
        {
            _selectionRing = new GameObject("SelectionRing");
            _selectionRing.transform.SetParent(transform, false);
            float ringSize = SimUnit.Archetype.IsArmored ? 4.4f : 3.1f;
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
            anchor.transform.localPosition = new Vector3(0f, SimUnit.Archetype.IsArmored ? 3.25f : 2.75f, 0f);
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
