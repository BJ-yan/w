using UnityEngine;
using W.Simulation;

namespace W.Presentation
{
    public enum SoldierStanceRole
    {
        StandingShooter = 0,
        KneelingCoverShooter = 1,
        HeavyGunnerKneel = 2,
        OfficerLeader = 3,
        AssaultCharger = 4
    }

    /// <summary>
    /// 对标《英雄连3》的单兵独立行动与骨骼动作控制器：
    /// 1) 独立世界坐标位移与惯性跟随（彻底告别“全班粘在塑料板上整体平移”的僵硬感）；
    /// 2) 交错动画相位、警戒巡视/持枪瞄准/慢步战术推进/全速冲锋/掩体跪姿/压制伏地/换弹/掷弹/受击硬直/阵亡倒地全套差异化状态；
    /// 3) 在 LateUpdate 中直接驱动 Humanoid 真实骨盆与双膝骨骼实现自然单膝跪射与压制俯卧，上半身保持流畅瞄准射击动画。
    /// </summary>
    public class SoldierMemberAgent : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IdleVariantHash = Animator.StringToHash("IdleVariant");
        private static readonly int ShootHash = Animator.StringToHash("Shoot");
        private static readonly int ReloadHash = Animator.StringToHash("Reload");
        private static readonly int GrenadeHash = Animator.StringToHash("ThrowGrenade");
        private static readonly int DamageHash = Animator.StringToHash("Damage");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int DeathVariantHash = Animator.StringToHash("DeathVariant");

        public int SlotIndex { get; private set; }
        public Vector3 BaseLocalOffset { get; private set; }
        public SoldierStanceRole StanceRole { get; private set; }
        public Transform MuzzlePoint { get; private set; }
        public bool IsDead { get; private set; }

        private Animator _animator;
        private Transform _hips;
        private Transform _spine;
        private Transform _chest;
        private Transform _leftUpperLeg;
        private Transform _leftLowerLeg;
        private Transform _rightUpperLeg;
        private Transform _rightLowerLeg;

        private Vector3 _worldPos;
        private Vector3 _worldVel;
        private Quaternion _worldRot;

        private float _personalSpeedMult;
        private float _reactionTimer;
        private float _reactionDelay;
        private float _idleSwitchTimer;
        private int _idleVariant;
        private float _pendingShotDelay = -1f;
        private int _shotsSinceReload;
        private float _crouchWeight;
        private float _pinnedWeight;
        private float _deathTimer;
        private bool _wasMoving;
        private float _aimYawJitter;

        public void Initialize(
            int slotIndex,
            Vector3 baseLocalOffset,
            SoldierStanceRole stanceRole,
            Transform muzzlePoint,
            Vector3 initialWorldPos,
            Quaternion initialWorldRot,
            float seed)
        {
            SlotIndex = slotIndex;
            BaseLocalOffset = baseLocalOffset;
            StanceRole = stanceRole;
            MuzzlePoint = muzzlePoint != null ? muzzlePoint : transform;

            _worldPos = initialWorldPos;
            _worldRot = initialWorldRot;
            transform.position = _worldPos;
            transform.rotation = _worldRot;

            // 单兵个性化参数（确保同班每一名士兵绝不同步僵直）
            float h1 = Mathf.Abs(Mathf.Sin(seed * 12.9898f + slotIndex * 78.233f));
            float h2 = Mathf.Abs(Mathf.Cos(seed * 39.346f + slotIndex * 11.135f));
            _personalSpeedMult = Mathf.Lerp(0.90f, 1.12f, h1);
            _reactionDelay = 0.04f + slotIndex * 0.055f + h2 * 0.08f;
            _idleVariant = (slotIndex + (int)(h1 * 3f)) % 3;
            _idleSwitchTimer = 2.0f + h2 * 4.0f;
            _aimYawJitter = (h1 - 0.5f) * 18f;

            _animator = GetComponentInChildren<Animator>(true);
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _animator.speed = Mathf.Lerp(0.92f, 1.09f, h2);
                _animator.SetInteger(IdleVariantHash, _idleVariant);

                // 立即按个性分流到不同初始战备/警戒/瞄准姿态并错开相位，彻底告别千篇一律木偶站姿！
                if (_animator.runtimeAnimatorController != null)
                {
                    string initState = _idleVariant == 1 ? "GuardScan" : (_idleVariant == 2 ? "MilitaryReady" : "RifleAim");
                    _animator.Play(initState, 0, h1);
                }
                if (stanceRole == SoldierStanceRole.HeavyGunnerKneel || stanceRole == SoldierStanceRole.KneelingCoverShooter)
                {
                    _crouchWeight = 0.85f;
                }

                // 缓存 Humanoid 核心骨骼用于实时单膝跪射与压制俯身分层叠加
                _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
                _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
                _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? _animator.GetBoneTransform(HumanBodyBones.Chest);
                _leftUpperLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _leftLowerLeg = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _rightUpperLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _rightLowerLeg = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            }
        }

        public void ScheduleShot(float delaySeconds)
        {
            if (IsDead) return;
            if (_pendingShotDelay < 0f || delaySeconds < _pendingShotDelay)
            {
                _pendingShotDelay = Mathf.Max(0.01f, delaySeconds);
            }
        }

        public void TriggerGrenadeThrow()
        {
            if (IsDead || _animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.SetTrigger(GrenadeHash);
        }

        public void TriggerDamageFlinch()
        {
            if (IsDead || _animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.SetTrigger(DamageHash);
        }

        public void TriggerDeath(int variant)
        {
            if (IsDead) return;
            IsDead = true;
            _deathTimer = 0f;
            _pendingShotDelay = -1f;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(SpeedHash, 0f);
                _animator.SetInteger(DeathVariantHash, Mathf.Abs(variant) % 3);
                _animator.SetTrigger(DieHash);
            }
        }

        public void SyncMember(
            float dt,
            Vector3 desiredWorldSlot,
            Vector3 squadLookDir,
            float squadMoveSpeed,
            bool isInCover,
            bool isInCombat,
            SuppressionState suppression)
        {
            if (IsDead)
            {
                _deathTimer += dt;
                // 保持阵亡倒地 5.5 秒增强战场厚重感，之后平滑下沉回收
                if (_deathTimer > 5.5f)
                {
                    _worldPos.y -= dt * 0.45f;
                    transform.position = _worldPos;
                    if (_deathTimer > 7.2f && gameObject.activeSelf)
                    {
                        gameObject.SetActive(false);
                    }
                }
                else
                {
                    // 死亡瞬间保持当前落地世界坐标，绝不随存活队友漂移
                    transform.position = _worldPos;
                    transform.rotation = _worldRot;
                }
                return;
            }

            // 1. 独立世界空间追踪目标点（附带人类起跑反应错落，避免整齐划一的机器人滑行）
            Vector3 toTarget = desiredWorldSlot - _worldPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            bool wantsMove = dist > 0.24f;
            if (wantsMove && !_wasMoving)
            {
                _reactionTimer = _reactionDelay;
            }
            _wasMoving = wantsMove;

            if (_reactionTimer > 0f)
            {
                _reactionTimer -= dt;
            }

            Vector3 desiredVel = Vector3.zero;
            if (wantsMove && _reactionTimer <= 0f)
            {
                float maxSpd = Mathf.Max(2.6f, squadMoveSpeed * 1.15f) * _personalSpeedMult;
                float arrivalFactor = Mathf.Clamp01(dist / 1.35f);
                desiredVel = (toTarget / dist) * (maxSpd * Mathf.Lerp(0.42f, 1.0f, arrivalFactor));
            }

            _worldVel = Vector3.MoveTowards(_worldVel, desiredVel, dt * 16f);
            _worldPos += _worldVel * dt;
            _worldPos.y = desiredWorldSlot.y;

            float planarSpeed = _worldVel.magnitude;
            if (planarSpeed > 0.30f)
            {
                Quaternion moveRot = Quaternion.LookRotation(_worldVel.normalized, Vector3.up);
                _worldRot = Quaternion.RotateTowards(_worldRot, moveRot, 440f * dt);
            }
            else if (squadLookDir.sqrMagnitude > 0.01f)
            {
                Vector3 aimDir = Quaternion.Euler(0f, isInCombat ? _aimYawJitter * 0.35f : _aimYawJitter, 0f) * squadLookDir.normalized;
                Quaternion aimRot = Quaternion.LookRotation(aimDir, Vector3.up);
                _worldRot = Quaternion.RotateTowards(_worldRot, aimRot, 300f * dt);
            }

            transform.position = _worldPos;
            transform.rotation = _worldRot;

            // 2. 差异化待机动作轮换（巡视警戒 / 举枪瞄准 / 战备站姿）
            _idleSwitchTimer -= dt;
            if (_idleSwitchTimer <= 0f && planarSpeed < 0.25f)
            {
                _idleSwitchTimer = 3.2f + (SlotIndex % 3) * 1.3f;
                if (isInCombat)
                {
                    _idleVariant = 0; // 交火中锁定举枪瞄准态
                }
                else
                {
                    _idleVariant = (_idleVariant + 1) % 3;
                }
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetInteger(IdleVariantHash, _idleVariant);
                }
            }

            // 3. 交错单兵开火与周期换弹动画
            if (_pendingShotDelay > 0f)
            {
                _pendingShotDelay -= dt;
                if (_pendingShotDelay <= 0f)
                {
                    _pendingShotDelay = -1f;
                    if (_animator != null && _animator.runtimeAnimatorController != null)
                    {
                        _shotsSinceReload++;
                        if (_shotsSinceReload >= 4 + (SlotIndex % 2))
                        {
                            _shotsSinceReload = 0;
                            _animator.SetTrigger(ReloadHash);
                        }
                        else
                        {
                            _animator.SetTrigger(ShootHash);
                        }
                    }
                }
            }

            // 4. 计算目标单膝跪射与压制伏地权重（参考《英雄连3》前排跪姿+后排立姿+压制低伏）
            bool stationary = planarSpeed < 0.35f;
            bool shouldKneel = stationary && (
                StanceRole == SoldierStanceRole.HeavyGunnerKneel ||
                (isInCover && (StanceRole == SoldierStanceRole.KneelingCoverShooter || (SlotIndex % 2 == 1))) ||
                (isInCombat && StanceRole == SoldierStanceRole.KneelingCoverShooter));

            float targetPinned = suppression == SuppressionState.Pinned ? 1.0f : (suppression == SuppressionState.Suppressed ? 0.45f : 0f);
            float targetCrouch = shouldKneel ? 1.0f : (suppression >= SuppressionState.Suppressed ? 0.7f : 0f);
            if (!stationary)
            {
                targetCrouch *= 0.25f; // 奔跑中保持低身战术前倾而不拖膝
            }

            _crouchWeight = Mathf.MoveTowards(_crouchWeight, targetCrouch, dt * 4.5f);
            _pinnedWeight = Mathf.MoveTowards(_pinnedWeight, targetPinned, dt * 4.0f);

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(SpeedHash, planarSpeed);
            }
        }

        private void LateUpdate()
        {
            if (IsDead || _animator == null || _hips == null) return;

            // 自然微呼吸与轻微警戒转体（静止时依然鲜活，不再木僵！）
            if (_spine != null && _worldVel.sqrMagnitude < 0.08f)
            {
                float sway = Mathf.Sin(Time.time * 1.45f + SlotIndex * 1.73f) * 3.5f;
                _spine.rotation = Quaternion.AngleAxis(sway, transform.up) * _spine.rotation;
            }

            float kneel = Mathf.Clamp01(_crouchWeight);
            float pin = Mathf.Clamp01(_pinnedWeight);
            float combined = Mathf.Max(kneel, pin);
            if (combined < 0.02f) return;

            // 通用世界轴 Humanoid 骨骼单膝跪姿与掩体低伏（兼容 Survivalist、HumanM、Mixamo 与未来任意 1938 FBX！）
            Vector3 rightAxis = transform.right;
            float hipDrop = Mathf.Lerp(0f, 0.34f, kneel) + pin * 0.20f;
            _hips.position += Vector3.down * hipDrop;

            // 左大腿前抬(-X)，左小腿后弯(+X)，右大腿略后(+X)，右小腿后弯跪地(+X)
            if (_leftUpperLeg != null)
            {
                _leftUpperLeg.rotation = Quaternion.AngleAxis(-68f * kneel - 24f * pin, rightAxis) * _leftUpperLeg.rotation;
            }
            if (_leftLowerLeg != null)
            {
                _leftLowerLeg.rotation = Quaternion.AngleAxis(82f * kneel + 28f * pin, rightAxis) * _leftLowerLeg.rotation;
            }
            if (_rightUpperLeg != null)
            {
                _rightUpperLeg.rotation = Quaternion.AngleAxis(24f * kneel - 36f * pin, rightAxis) * _rightUpperLeg.rotation;
            }
            if (_rightLowerLeg != null)
            {
                _rightLowerLeg.rotation = Quaternion.AngleAxis(90f * kneel + 38f * pin, rightAxis) * _rightLowerLeg.rotation;
            }
            if (_spine != null)
            {
                _spine.rotation = Quaternion.AngleAxis(10f * kneel + 26f * pin, rightAxis) * _spine.rotation;
            }
            if (_chest != null && pin > 0.1f)
            {
                _chest.rotation = Quaternion.AngleAxis(12f * pin, rightAxis) * _chest.rotation;
            }
        }
    }
}
