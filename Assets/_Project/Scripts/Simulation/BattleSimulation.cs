using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace W.Simulation
{
    public sealed class SimCoverSegment
    {
        public int Id;
        public string Label;
        public float2 Position;
        public float2 HalfExtents;
        public float2 ForwardNormal; // 掩体墙体法线（双侧有效时按站位侧自动取指向敌方的方向）
        public CoverLevel Level;
        public float MaxIntegrity;
        public float Integrity;
        public bool IsDestroyed => Integrity <= 0f;
    }

    public sealed class SimCapturePoint
    {
        public int Id;
        public string Name;
        public float2 Position;
        public float Radius;
        public Faction Owner;
        public Faction CapturingFaction;
        public float CaptureProgress; // 0..1，达到 1 时完成占领
    }

    public sealed class SimSupplyDepot
    {
        public int Id;
        public string Name;
        public Faction Faction;
        public float2 Position;
        public float Radius;
    }

    public sealed class SimUnit
    {
        public int Id;
        public UnitArchetype Archetype;
        public Faction Faction => Archetype.Faction;

        public float2 Position;
        public float2 Forward;
        public float Health;
        public float Suppression;
        public int Ammo;
        public bool IsAlive => Health > 0.01f;

        // 实时状态
        public CoverLevel CurrentCover;
        public float2 CurrentCoverProtectDir;
        public bool IsInSupplyAura;
        public SuppressionState SuppressionState => TacticalCombatMath.EvaluateSuppressionState(Suppression);

        // 指令状态
        public OrderType CurrentOrder;
        public float2 OrderDestination;
        public int TargetUnitId;

        // 计时器
        public float FireCooldown;
        public float GrenadeCooldown;
        public float TimeSinceLastHit;
        public float ResupplyAccumulator;

        public int AliveMembers
        {
            get
            {
                if (!IsAlive) return 0;
                if (Archetype.SquadSize <= 1) return 1;
                float ratio = math.clamp(Health / Archetype.MaxHealth, 0f, 1f);
                return math.clamp((int)math.ceil(ratio * Archetype.SquadSize), 1, Archetype.SquadSize);
            }
        }
    }

    public enum CombatEventType : byte
    {
        ShotFired = 0,
        Explosion = 1,
        Ricochet = 2,
        AntiTankGrenade = 3,
        UnitKilled = 4,
        SectorCaptured = 5,
        UnitResupplied = 6,
        UnitCalledIn = 7
    }

    public readonly struct CombatEvent
    {
        public readonly CombatEventType Type;
        public readonly Faction Faction;
        public readonly int SourceUnitId;
        public readonly int TargetUnitId;
        public readonly float2 From;
        public readonly float2 To;
        public readonly float Radius;
        public readonly string Message;

        public CombatEvent(
            CombatEventType type,
            Faction faction,
            int sourceUnitId,
            int targetUnitId,
            float2 from,
            float2 to,
            float radius = 0f,
            string message = null)
        {
            Type = type;
            Faction = faction;
            SourceUnitId = sourceUnitId;
            TargetUnitId = targetUnitId;
            From = from;
            To = to;
            Radius = radius;
            Message = message;
        }
    }

    /// <summary>
    /// 确定性 20Hz 战场模拟核心（纯 C#，零 MonoBehaviour 依赖）。
    /// 表现层每帧可同步 NavMeshAgent 位置进来，再消费本帧 CombatEvent 驱动弹道/粒子/音效/UI。
    /// </summary>
    public sealed class BattleSimulation
    {
        public MatchState State { get; private set; } = MatchState.Title;
        public event Action<MatchState> StateChanged;

        public float MatchElapsedSeconds { get; private set; }
        public float NationalistTickets { get; private set; } = TacticalConstants.DefaultStartingTickets;
        public float ImperialTickets { get; private set; } = TacticalConstants.DefaultStartingTickets;
        public float NationalistCommandPoints { get; private set; } = TacticalConstants.DefaultStartingCommandPoints;
        public float ImperialCommandPoints { get; private set; } = TacticalConstants.DefaultStartingCommandPoints;

        public int NationalistKills { get; private set; }
        public int ImperialKills { get; private set; }
        public int NationalistLosses { get; private set; }

        public float2 NationalistSpawnPoint { get; set; } = new float2(0f, -38f);
        public float2 ImperialSpawnPoint { get; set; } = new float2(0f, 38f);

        private readonly List<SimUnit> _units = new List<SimUnit>();
        private readonly List<SimCoverSegment> _covers = new List<SimCoverSegment>();
        private readonly List<SimCapturePoint> _capturePoints = new List<SimCapturePoint>();
        private readonly List<SimSupplyDepot> _supplyDepots = new List<SimSupplyDepot>();
        private readonly List<CombatEvent> _frameEvents = new List<CombatEvent>();

        private int _nextUnitId = 1;
        private int _nextCoverId = 1;
        private int _nextPointId = 1;
        private int _nextDepotId = 1;

        public IReadOnlyList<SimUnit> Units => _units;
        public IReadOnlyList<SimCoverSegment> Covers => _covers;
        public IReadOnlyList<SimCapturePoint> CapturePoints => _capturePoints;
        public IReadOnlyList<SimSupplyDepot> SupplyDepots => _supplyDepots;
        public IReadOnlyList<CombatEvent> FrameEvents => _frameEvents;

        public void SetState(MatchState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }

        public void StartMatch()
        {
            SetState(MatchState.Playing);
        }

        public void SetPaused(bool paused)
        {
            if (paused && State == MatchState.Playing)
            {
                SetState(MatchState.Paused);
            }
            else if (!paused && State == MatchState.Paused)
            {
                SetState(MatchState.Playing);
            }
        }

        public SimCoverSegment AddCover(string label, float2 pos, float2 halfExtents, float2 forwardNormal, CoverLevel level, float integrity = 180f)
        {
            var c = new SimCoverSegment
            {
                Id = _nextCoverId++,
                Label = label,
                Position = pos,
                HalfExtents = halfExtents,
                ForwardNormal = math.normalizesafe(forwardNormal, new float2(0f, 1f)),
                Level = level,
                MaxIntegrity = integrity,
                Integrity = integrity
            };
            _covers.Add(c);
            return c;
        }

        public SimCapturePoint AddCapturePoint(string name, float2 pos, float radius, Faction initialOwner = Faction.Neutral)
        {
            var cp = new SimCapturePoint
            {
                Id = _nextPointId++,
                Name = name,
                Position = pos,
                Radius = radius,
                Owner = initialOwner,
                CapturingFaction = initialOwner,
                CaptureProgress = initialOwner == Faction.Neutral ? 0f : 1f
            };
            _capturePoints.Add(cp);
            return cp;
        }

        public SimSupplyDepot AddSupplyDepot(string name, Faction faction, float2 pos, float radius = TacticalConstants.SupplyAuraRadius)
        {
            var depot = new SimSupplyDepot
            {
                Id = _nextDepotId++,
                Name = name,
                Faction = faction,
                Position = pos,
                Radius = radius
            };
            _supplyDepots.Add(depot);
            return depot;
        }

        public SimUnit SpawnUnit(string archetypeId, float2 position, float2 forward)
        {
            return SpawnCustomUnit(TaierzhuangRoster.Get(archetypeId), position, forward);
        }

        public SimUnit SpawnCustomUnit(UnitArchetype archetype, float2 position, float2 forward)
        {
            var unit = new SimUnit
            {
                Id = _nextUnitId++,
                Archetype = archetype,
                Position = position,
                Forward = math.normalizesafe(forward, new float2(0f, 1f)),
                Health = archetype.MaxHealth,
                Suppression = 0f,
                Ammo = archetype.MaxAmmo,
                CurrentCover = CoverLevel.None,
                CurrentOrder = OrderType.Hold,
                OrderDestination = position,
                TargetUnitId = 0,
                TimeSinceLastHit = 10f
            };
            _units.Add(unit);
            return unit;
        }

        public int CountAliveUnits(Faction faction)
        {
            int count = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].IsAlive && _units[i].Faction == faction)
                {
                    count++;
                }
            }
            return count;
        }

        public SimUnit FindUnit(int unitId)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Id == unitId) return _units[i];
            }
            return null;
        }

        public float GetCommandPoints(Faction faction)
        {
            return faction == Faction.Nationalist ? NationalistCommandPoints : ImperialCommandPoints;
        }

        public bool TryCallInReinforcement(Faction faction, string archetypeId, out SimUnit spawned)
        {
            spawned = null;
            if (State != MatchState.Playing) return false;
            if (CountAliveUnits(faction) >= TacticalConstants.MaxUnitsPerFaction) return false;

            var archetype = TaierzhuangRoster.Get(archetypeId);
            if (archetype.Faction != faction) return false;

            float cp = GetCommandPoints(faction);
            if (cp < archetype.CallInCost) return false;

            if (faction == Faction.Nationalist)
            {
                NationalistCommandPoints -= archetype.CallInCost;
            }
            else
            {
                ImperialCommandPoints -= archetype.CallInCost;
            }

            float2 baseSpawn = faction == Faction.Nationalist ? NationalistSpawnPoint : ImperialSpawnPoint;
            float offsetX = ((_nextUnitId % 5) - 2) * 3.5f;
            float2 spawnPos = baseSpawn + new float2(offsetX, 0f);
            float2 fwd = faction == Faction.Nationalist ? new float2(0f, 1f) : new float2(0f, -1f);

            spawned = SpawnUnit(archetypeId, spawnPos, fwd);
            // 增援自动向前集结几米避免堵在出生点
            float2 rally = spawnPos + fwd * 7f;
            IssueMoveOrder(spawned.Id, rally, OrderType.AttackMove);

            _frameEvents.Add(new CombatEvent(
                CombatEventType.UnitCalledIn,
                faction,
                spawned.Id,
                0,
                spawnPos,
                rally,
                0f,
                $"{archetype.DisplayName} 已抵达前线"));
            return true;
        }

        public void IssueMoveOrder(int unitId, float2 destination, OrderType orderType = OrderType.Move)
        {
            var unit = FindUnit(unitId);
            if (unit == null || !unit.IsAlive) return;
            if (unit.CurrentOrder == OrderType.Retreat && orderType != OrderType.Retreat) return;

            unit.CurrentOrder = orderType;
            unit.OrderDestination = destination;
            unit.TargetUnitId = 0;
        }

        public void IssueAttackUnitOrder(int unitId, int targetUnitId)
        {
            var unit = FindUnit(unitId);
            var target = FindUnit(targetUnitId);
            if (unit == null || !unit.IsAlive || target == null || !target.IsAlive) return;
            if (unit.Faction == target.Faction) return;
            if (unit.CurrentOrder == OrderType.Retreat) return;

            unit.CurrentOrder = OrderType.AttackTarget;
            unit.TargetUnitId = targetUnitId;
            unit.OrderDestination = target.Position;
        }

        public void IssueRetreatOrder(int unitId)
        {
            var unit = FindUnit(unitId);
            if (unit == null || !unit.IsAlive) return;

            // 寻找己方补给点作为撤退集结地
            float2 retreatDest = unit.Faction == Faction.Nationalist ? NationalistSpawnPoint : ImperialSpawnPoint;
            for (int i = 0; i < _supplyDepots.Count; i++)
            {
                if (_supplyDepots[i].Faction == unit.Faction)
                {
                    retreatDest = _supplyDepots[i].Position;
                    break;
                }
            }

            unit.CurrentOrder = OrderType.Retreat;
            unit.OrderDestination = retreatDest;
            unit.TargetUnitId = 0;
            // 触发撤退立即缓解钉死状态
            unit.Suppression = math.min(unit.Suppression, 0.25f);
        }

        public bool TryThrowAntiTankGrenade(int unitId, int targetUnitId)
        {
            if (State != MatchState.Playing) return false;
            var attacker = FindUnit(unitId);
            var target = FindUnit(targetUnitId);
            if (attacker == null || !attacker.IsAlive || target == null || !target.IsAlive) return false;
            if (!attacker.Archetype.HasAntiTankGrenade || attacker.GrenadeCooldown > 0f) return false;
            if (attacker.Faction == target.Faction) return false;

            float dist = math.distance(attacker.Position, target.Position);
            if (dist > attacker.Archetype.AntiTankGrenadeRange) return false;

            attacker.GrenadeCooldown = attacker.Archetype.AntiTankGrenadeCooldown;
            attacker.Forward = math.normalizesafe(target.Position - attacker.Position, attacker.Forward);

            var resolution = TacticalCombatMath.ResolveDirectHit(
                attacker.Archetype.AntiTankGrenadeDamage,
                0.45f,
                attacker.Archetype.AntiTankGrenadePenMm,
                true,
                target.Archetype,
                target.Position,
                target.Forward,
                target.CurrentCover,
                target.CurrentCoverProtectDir,
                attacker.Position);

            ApplyDamageAndEvents(attacker, target, resolution);
            _frameEvents.Add(new CombatEvent(
                CombatEventType.AntiTankGrenade,
                attacker.Faction,
                attacker.Id,
                target.Id,
                attacker.Position,
                target.Position,
                3.5f,
                $"{attacker.Archetype.DisplayName} 投掷集束手榴弹！"));
            return true;
        }

        public void ForceEndStateForTesting(bool playerWon)
        {
            if (playerWon)
            {
                ImperialTickets = 0f;
                SetState(MatchState.Won);
            }
            else
            {
                NationalistTickets = 0f;
                SetState(MatchState.Lost);
            }
        }

        public void ClearFrameEvents()
        {
            _frameEvents.Clear();
        }

        /// <summary>
        /// 推进一个固定逻辑步（dt = 0.05s）。
        /// 当没有外部 NavMesh 同步（如 EditMode 单元测试）时，可传 simulateMovementDirectly = true。
        /// </summary>
        public void Step(float dt, bool simulateMovementDirectly = false)
        {
            if (State != MatchState.Playing) return;

            MatchElapsedSeconds += dt;

            if (simulateMovementDirectly)
            {
                StepDirectMovement(dt);
            }

            UpdateCoverAssignments();
            UpdateSupplyAndRetreat(dt);
            UpdateCombat(dt);
            UpdateCapturePointsAndEconomy(dt);
            CheckWinLoseConditions();
        }

        private void StepDirectMovement(float dt)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (!u.IsAlive || u.CurrentOrder == OrderType.Hold) continue;

                float2 toDest = u.OrderDestination - u.Position;
                float dist = math.length(toDest);
                if (dist <= 0.35f)
                {
                    if (u.CurrentOrder == OrderType.Move || u.CurrentOrder == OrderType.ReverseMove || u.CurrentOrder == OrderType.Retreat)
                    {
                        u.CurrentOrder = OrderType.Hold;
                    }
                    continue;
                }

                float speedMult = u.CurrentOrder == OrderType.Retreat
                    ? 1.35f
                    : (u.CurrentOrder == OrderType.ReverseMove ? 0.65f : TacticalCombatMath.GetMoveSpeedMultiplier(u.SuppressionState));
                float step = math.min(dist, u.Archetype.MoveSpeed * speedMult * dt);
                float2 dir = toDest / dist;
                u.Position += dir * step;
                u.Forward = u.CurrentOrder == OrderType.ReverseMove ? -dir : dir;
            }
        }

        private void UpdateCoverAssignments()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (!u.IsAlive || u.Archetype.IsArmored)
                {
                    u.CurrentCover = CoverLevel.None;
                    u.CurrentCoverProtectDir = float2.zero;
                    continue;
                }

                CoverLevel bestLevel = CoverLevel.None;
                float2 bestProtectDir = float2.zero;
                float bestDistSq = TacticalConstants.CoverSnapRadius * TacticalConstants.CoverSnapRadius;

                for (int c = 0; c < _covers.Count; c++)
                {
                    var cover = _covers[c];
                    if (cover.IsDestroyed) continue;

                    // 计算单位到掩体矩形框的近似距离
                    float2 rel = u.Position - cover.Position;
                    float2 clamped = math.clamp(rel, -cover.HalfExtents, cover.HalfExtents);
                    float2 nearest = cover.Position + clamped;
                    float distSq = math.lengthsq(u.Position - nearest);

                    if (distSq <= bestDistSq && cover.Level >= bestLevel)
                    {
                        bestDistSq = distSq;
                        bestLevel = cover.Level;
                        // 掩体阻挡来自“墙体另一侧”的火力，因此防护方向是从单位指向掩体墙
                        bestProtectDir = math.normalizesafe(nearest - u.Position, cover.ForwardNormal);
                    }
                }

                u.CurrentCover = bestLevel;
                u.CurrentCoverProtectDir = bestProtectDir;
            }
        }

        private void UpdateSupplyAndRetreat(float dt)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (!u.IsAlive) continue;

                u.TimeSinceLastHit += dt;
                u.FireCooldown = math.max(0f, u.FireCooldown - dt);
                u.GrenadeCooldown = math.max(0f, u.GrenadeCooldown - dt);

                bool underRecentFire = u.TimeSinceLastHit < 2.2f;
                u.Suppression = TacticalCombatMath.AdvanceSuppression(u.Suppression, 0f, dt, underRecentFire);

                // 检查是否位于己方实体补给点范围内（断剑式实体后勤补给）
                bool inSupply = false;
                for (int d = 0; d < _supplyDepots.Count; d++)
                {
                    var depot = _supplyDepots[d];
                    if (depot.Faction != u.Faction) continue;
                    if (math.distance(u.Position, depot.Position) <= depot.Radius)
                    {
                        inSupply = true;
                        break;
                    }
                }

                u.IsInSupplyAura = inSupply;
                if (inSupply)
                {
                    if (u.CurrentOrder == OrderType.Retreat)
                    {
                        u.CurrentOrder = OrderType.Hold;
                        u.Suppression = 0f;
                    }

                    u.ResupplyAccumulator += dt;
                    if (u.ResupplyAccumulator >= 0.5f)
                    {
                        u.ResupplyAccumulator -= 0.5f;
                        bool changed = false;
                        if (u.Ammo < u.Archetype.MaxAmmo)
                        {
                            u.Ammo = math.min(u.Archetype.MaxAmmo, u.Ammo + math.max(2, u.Archetype.MaxAmmo / 8));
                            changed = true;
                        }
                        if (u.Health < u.Archetype.MaxHealth && !underRecentFire)
                        {
                            u.Health = math.min(u.Archetype.MaxHealth, u.Health + u.Archetype.MaxHealth * 0.06f);
                            changed = true;
                        }
                        if (changed)
                        {
                            _frameEvents.Add(new CombatEvent(
                                CombatEventType.UnitResupplied,
                                u.Faction,
                                u.Id,
                                u.Id,
                                u.Position,
                                u.Position));
                        }
                    }
                }
            }
        }

        private void UpdateCombat(float dt)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var attacker = _units[i];
                if (!attacker.IsAlive || attacker.CurrentOrder == OrderType.Retreat) continue;
                if (attacker.FireCooldown > 0f) continue;

                // 非载具在纯粹 Move / ReverseMove 行进中不自动停下开火（需 AttackMove 或 Hold 或指定目标）
                if (!attacker.Archetype.IsArmored &&
                    (attacker.CurrentOrder == OrderType.Move || attacker.CurrentOrder == OrderType.ReverseMove))
                {
                    continue;
                }

                SimUnit target = SelectTarget(attacker);
                if (target == null) continue;

                // 锁定目标后若是 AttackMove 则在射程内就地接战
                if (attacker.CurrentOrder == OrderType.AttackMove && !attacker.Archetype.IsArmored)
                {
                    attacker.OrderDestination = attacker.Position;
                }

                // 面向目标
                float2 toTarget = target.Position - attacker.Position;
                attacker.Forward = math.normalizesafe(toTarget, attacker.Forward);

                bool outOfAmmo = attacker.Ammo <= 0;
                float fireRateMult = TacticalCombatMath.GetFireRateMultiplier(attacker.SuppressionState, outOfAmmo);
                attacker.FireCooldown = attacker.Archetype.FireInterval / math.max(0.15f, fireRateMult);

                if (!outOfAmmo)
                {
                    attacker.Ammo = math.max(0, attacker.Ammo - attacker.Archetype.AmmoPerShot);
                }

                FireWeapon(attacker, target);
            }
        }

        private SimUnit SelectTarget(SimUnit attacker)
        {
            if (attacker.TargetUnitId > 0)
            {
                var explicitTarget = FindUnit(attacker.TargetUnitId);
                if (explicitTarget != null && explicitTarget.IsAlive && explicitTarget.Faction != attacker.Faction)
                {
                    float dist = math.distance(attacker.Position, explicitTarget.Position);
                    if (dist <= attacker.Archetype.AttackRange && dist >= attacker.Archetype.MinAttackRange)
                    {
                        return explicitTarget;
                    }
                    // 若处于 AttackTarget 状态但超出射程，追击至射程内
                    if (attacker.CurrentOrder == OrderType.AttackTarget)
                    {
                        attacker.OrderDestination = explicitTarget.Position;
                    }
                    return null;
                }
                attacker.TargetUnitId = 0;
            }

            SimUnit bestTarget = null;
            float bestScore = float.MinValue;

            for (int j = 0; j < _units.Count; j++)
            {
                var candidate = _units[j];
                if (!candidate.IsAlive || candidate.Faction == attacker.Faction) continue;

                float dist = math.distance(attacker.Position, candidate.Position);
                if (dist > attacker.Archetype.AttackRange || dist < attacker.Archetype.MinAttackRange) continue;

                // 智能目标优先级：战防炮优先打坦克，步枪/机枪优先打步兵，迫击炮优先打掩体/机枪组
                float score = 100f - dist;
                if (attacker.Archetype.Role == UnitRole.AntiTankGun && candidate.Archetype.IsArmored)
                {
                    score += 80f;
                }
                else if (attacker.Archetype.ArmorPenetrationMm < 8f && candidate.Archetype.IsArmored)
                {
                    score -= 60f;
                }
                else if (attacker.Archetype.IsIndirectFire && candidate.Archetype.Category == UnitCategory.SupportWeapon)
                {
                    score += 40f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        private void FireWeapon(SimUnit attacker, SimUnit primaryTarget)
        {
            _frameEvents.Add(new CombatEvent(
                CombatEventType.ShotFired,
                attacker.Faction,
                attacker.Id,
                primaryTarget.Id,
                attacker.Position,
                primaryTarget.Position,
                attacker.Archetype.SplashRadius));

            if (attacker.Archetype.SplashRadius > 0.5f)
            {
                // 高爆/曲射武器对落点周围所有敌方造成衰减溅射，并破坏掩体耐久
                float2 impact = primaryTarget.Position;
                _frameEvents.Add(new CombatEvent(
                    CombatEventType.Explosion,
                    attacker.Faction,
                    attacker.Id,
                    primaryTarget.Id,
                    attacker.Position,
                    impact,
                    attacker.Archetype.SplashRadius));

                for (int j = 0; j < _units.Count; j++)
                {
                    var victim = _units[j];
                    if (!victim.IsAlive || victim.Faction == attacker.Faction) continue;

                    float dist = math.distance(victim.Position, impact);
                    float falloff = TacticalCombatMath.CalculateSplashFalloff(dist, attacker.Archetype.SplashRadius);
                    if (falloff <= 0f) continue;

                    var res = TacticalCombatMath.ResolveDirectHit(
                        attacker.Archetype.DamagePerShot * falloff,
                        attacker.Archetype.SuppressionPerShot * falloff,
                        attacker.Archetype.ArmorPenetrationMm,
                        attacker.Archetype.IgnoresCover,
                        victim.Archetype,
                        victim.Position,
                        victim.Forward,
                        victim.CurrentCover,
                        victim.CurrentCoverProtectDir,
                        attacker.Position);
                    ApplyDamageAndEvents(attacker, victim, res);
                }

                // 炮火可逐步摧毁掩体墙（英雄连可破坏掩体）
                for (int c = 0; c < _covers.Count; c++)
                {
                    var cover = _covers[c];
                    if (cover.IsDestroyed) continue;
                    if (math.distance(cover.Position, impact) <= attacker.Archetype.SplashRadius + 2.5f)
                    {
                        cover.Integrity = math.max(0f, cover.Integrity - attacker.Archetype.DamagePerShot * 0.45f);
                    }
                }
                return;
            }

            var direct = TacticalCombatMath.ResolveDirectHit(
                attacker.Archetype.DamagePerShot,
                attacker.Archetype.SuppressionPerShot,
                attacker.Archetype.ArmorPenetrationMm,
                attacker.Archetype.IgnoresCover,
                primaryTarget.Archetype,
                primaryTarget.Position,
                primaryTarget.Forward,
                primaryTarget.CurrentCover,
                primaryTarget.CurrentCoverProtectDir,
                attacker.Position);

            ApplyDamageAndEvents(attacker, primaryTarget, direct);
        }

        private void ApplyDamageAndEvents(SimUnit attacker, SimUnit victim, DamageResolution res)
        {
            if (res.Ricocheted)
            {
                _frameEvents.Add(new CombatEvent(
                    CombatEventType.Ricochet,
                    attacker.Faction,
                    attacker.Id,
                    victim.Id,
                    attacker.Position,
                    victim.Position,
                    0f,
                    "跳弹！步枪火力无法击穿日军坦克正面装甲"));
            }

            if (res.FinalDamage > 0f)
            {
                victim.Health = math.max(0f, victim.Health - res.FinalDamage);
                victim.TimeSinceLastHit = 0f;
            }

            if (res.FinalSuppression > 0f && !victim.Archetype.IsArmored)
            {
                victim.Suppression = TacticalCombatMath.AdvanceSuppression(victim.Suppression, res.FinalSuppression, 0f, true);
                victim.TimeSinceLastHit = 0f;
            }

            if (!victim.IsAlive)
            {
                if (victim.Faction == Faction.ImperialJapan)
                {
                    NationalistKills++;
                }
                else
                {
                    ImperialKills++;
                    NationalistLosses++;
                }

                _frameEvents.Add(new CombatEvent(
                    CombatEventType.UnitKilled,
                    attacker.Faction,
                    attacker.Id,
                    victim.Id,
                    attacker.Position,
                    victim.Position,
                    2.5f,
                    $"{victim.Archetype.DisplayName} 被击溃！"));
            }
        }

        private void UpdateCapturePointsAndEconomy(float dt)
        {
            int rocSectors = 0;
            int ijaSectors = 0;

            for (int p = 0; p < _capturePoints.Count; p++)
            {
                var cp = _capturePoints[p];
                int rocNear = 0;
                int ijaNear = 0;

                for (int u = 0; u < _units.Count; u++)
                {
                    var unit = _units[u];
                    if (!unit.IsAlive || unit.CurrentOrder == OrderType.Retreat) continue;
                    if (math.distance(unit.Position, cp.Position) <= cp.Radius)
                    {
                        if (unit.Faction == Faction.Nationalist) rocNear++;
                        else if (unit.Faction == Faction.ImperialJapan) ijaNear++;
                    }
                }

                // 单方在圈内时推进占领进度
                if (rocNear > 0 && ijaNear == 0)
                {
                    AdvanceSectorCapture(cp, Faction.Nationalist, dt * (0.14f + 0.04f * math.min(rocNear, 3)));
                }
                else if (ijaNear > 0 && rocNear == 0)
                {
                    AdvanceSectorCapture(cp, Faction.ImperialJapan, dt * (0.14f + 0.04f * math.min(ijaNear, 3)));
                }

                if (cp.Owner == Faction.Nationalist) rocSectors++;
                else if (cp.Owner == Faction.ImperialJapan) ijaSectors++;
            }

            // 资源增长（基础征召点 + 据点控制加成）
            NationalistCommandPoints = math.min(500f, NationalistCommandPoints + (TacticalConstants.BaseCommandPointsPerSec + rocSectors * TacticalConstants.SectorCommandPointsBonusPerSec) * dt);
            ImperialCommandPoints = math.min(500f, ImperialCommandPoints + (TacticalConstants.BaseCommandPointsPerSec + ijaSectors * TacticalConstants.SectorCommandPointsBonusPerSec) * dt);

            // 占据优势据点数时持续消耗敌方胜利点数
            if (rocSectors > ijaSectors)
            {
                ImperialTickets = math.max(0f, ImperialTickets - TacticalConstants.DefaultTicketDrainPerSec * (rocSectors - ijaSectors) * dt);
            }
            else if (ijaSectors > rocSectors)
            {
                NationalistTickets = math.max(0f, NationalistTickets - TacticalConstants.DefaultTicketDrainPerSec * (ijaSectors - rocSectors) * dt);
            }
        }

        private void AdvanceSectorCapture(SimCapturePoint cp, Faction faction, float amount)
        {
            if (cp.Owner == faction)
            {
                cp.CapturingFaction = faction;
                cp.CaptureProgress = 1f;
                return;
            }

            if (cp.CapturingFaction != faction)
            {
                cp.CaptureProgress -= amount;
                if (cp.CaptureProgress <= 0f)
                {
                    cp.Owner = Faction.Neutral;
                    cp.CapturingFaction = faction;
                    cp.CaptureProgress = math.abs(cp.CaptureProgress);
                }
            }
            else
            {
                cp.CaptureProgress += amount;
                if (cp.CaptureProgress >= 1f)
                {
                    cp.CaptureProgress = 1f;
                    cp.Owner = faction;
                    string factionName = faction == Faction.Nationalist ? "国军" : "日军";
                    _frameEvents.Add(new CombatEvent(
                        CombatEventType.SectorCaptured,
                        faction,
                        0,
                        cp.Id,
                        cp.Position,
                        cp.Position,
                        cp.Radius,
                        $"{factionName}占领【{cp.Name}】！"));
                }
            }
        }

        private void CheckWinLoseConditions()
        {
            if (ImperialTickets <= 0f || (CountAliveUnits(Faction.ImperialJapan) == 0 && ImperialCommandPoints < 70f))
            {
                SetState(MatchState.Won);
                return;
            }
            if (NationalistTickets <= 0f || (CountAliveUnits(Faction.Nationalist) == 0 && NationalistCommandPoints < 65f))
            {
                SetState(MatchState.Lost);
            }
        }
    }
}
