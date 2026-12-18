using Unity.Mathematics;

namespace W.Simulation
{
    /// <summary>
    /// 日军 AI 指挥官（纯 C#）：按据点压力、压制协同、装甲突击和后勤补给规律自动调度部队。
    /// </summary>
    public sealed class AiCommander
    {
        private readonly Faction _faction;
        private readonly float _decisionInterval;
        private float _decisionTimer;
        private int _callInCycle;

        private static readonly string[] CallInPriority =
        {
            TaierzhuangRoster.IjaRifleSquad,
            TaierzhuangRoster.IjaKneeMortar,
            TaierzhuangRoster.IjaHeavyMg,
            TaierzhuangRoster.IjaType95Tank
        };

        public AiCommander(Faction faction = Faction.ImperialJapan, float decisionIntervalSeconds = 2.0f)
        {
            _faction = faction;
            _decisionInterval = decisionIntervalSeconds;
            _decisionTimer = 0.6f; // 开局 0.6s 立即展开攻势
        }

        public void Tick(BattleSimulation sim, float dt)
        {
            if (sim.State != MatchState.Playing) return;

            _decisionTimer -= dt;
            if (_decisionTimer > 0f) return;
            _decisionTimer = _decisionInterval;

            TryReinforce(sim);
            DirectUnits(sim);
        }

        private void TryReinforce(BattleSimulation sim)
        {
            if (sim.CountAliveUnits(_faction) >= 7) return;
            string nextId = CallInPriority[_callInCycle % CallInPriority.Length];
            if (sim.TryCallInReinforcement(_faction, nextId, out _))
            {
                _callInCycle++;
            }
        }

        private void DirectUnits(BattleSimulation sim)
        {
            var points = sim.CapturePoints;
            if (points.Count == 0) return;

            int unitIndex = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var unit = sim.Units[i];
                if (!unit.IsAlive || unit.Faction != _faction) continue;

                // 血量过低或弹药枯竭的步兵/炮组撤回日军兵站补给
                bool lowHealth = unit.Health < unit.Archetype.MaxHealth * 0.28f;
                bool lowAmmo = unit.Ammo <= 2;
                if ((lowHealth || lowAmmo) && !unit.IsInSupplyAura && unit.CurrentOrder != OrderType.Retreat)
                {
                    sim.IssueRetreatOrder(unit.Id);
                    continue;
                }

                // 若在补给点已经恢复良好，重新投入进攻
                if (unit.CurrentOrder == OrderType.Retreat)
                {
                    continue;
                }

                // 掷弹筒优先砸国军在重掩体里的单位或支援武器
                if (unit.Archetype.Role == UnitRole.GrenadeDischarger)
                {
                    SimUnit priorityTarget = FindPriorityTargetForMortar(sim, unit.Position);
                    if (priorityTarget != null)
                    {
                        float dist = math.distance(unit.Position, priorityTarget.Position);
                        if (dist > unit.Archetype.AttackRange - 3f)
                        {
                            float2 approach = priorityTarget.Position + math.normalizesafe(unit.Position - priorityTarget.Position, new float2(0f, 1f)) * (unit.Archetype.AttackRange - 6f);
                            sim.IssueMoveOrder(unit.Id, approach, OrderType.AttackMove);
                        }
                        else
                        {
                            sim.IssueAttackUnitOrder(unit.Id, priorityTarget.Id);
                        }
                        continue;
                    }
                }

                // 其余单位分路争夺未占领的战略据点
                SimCapturePoint targetPoint = PickTargetSector(points, unitIndex);
                unitIndex++;

                if (targetPoint != null)
                {
                    float offsetX = ((unit.Id % 3) - 1) * 4.5f;
                    float offsetZ = unit.Archetype.Role == UnitRole.HeavyMachineGun ? 7f : 1.5f;
                    float2 dest = targetPoint.Position + new float2(offsetX, offsetZ);

                    if (math.distance(unit.Position, dest) > 3.5f)
                    {
                        sim.IssueMoveOrder(unit.Id, dest, OrderType.AttackMove);
                    }
                }
            }
        }

        private SimCapturePoint PickTargetSector(System.Collections.Generic.IReadOnlyList<SimCapturePoint> points, int unitIndex)
        {
            // 先优先分配未属于己方的据点
            int unownedCount = 0;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].Owner != _faction) unownedCount++;
            }

            if (unownedCount > 0)
            {
                int pick = unitIndex % unownedCount;
                int seen = 0;
                for (int i = 0; i < points.Count; i++)
                {
                    if (points[i].Owner == _faction) continue;
                    if (seen == pick) return points[i];
                    seen++;
                }
            }

            return points[unitIndex % points.Count];
        }

        private SimUnit FindPriorityTargetForMortar(BattleSimulation sim, float2 fromPos)
        {
            SimUnit best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Faction == _faction || u.Archetype.IsArmored) continue;

                float dist = math.distance(fromPos, u.Position);
                float score = 60f - dist;
                if (u.CurrentCover >= CoverLevel.Heavy) score += 45f;
                if (u.Archetype.Category == UnitCategory.SupportWeapon) score += 35f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }
    }
}
