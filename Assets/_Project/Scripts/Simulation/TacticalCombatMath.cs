using System;
using Unity.Mathematics;

namespace W.Simulation
{
    public readonly struct DamageResolution
    {
        public readonly float FinalDamage;
        public readonly float FinalSuppression;
        public readonly bool Penetrated;
        public readonly bool Ricocheted;
        public readonly CoverLevel EffectiveCover;
        public readonly ArmorFacing HitFacing;

        public DamageResolution(
            float finalDamage,
            float finalSuppression,
            bool penetrated,
            bool ricocheted,
            CoverLevel effectiveCover,
            ArmorFacing hitFacing)
        {
            FinalDamage = finalDamage;
            FinalSuppression = finalSuppression;
            Penetrated = penetrated;
            Ricocheted = ricocheted;
            EffectiveCover = effectiveCover;
            HitFacing = hitFacing;
        }
    }

    /// <summary>
    /// 英雄连 × 断剑核心战术数学：方向性掩体判定、装甲分区穿深、压制状态机与高爆溅射。
    /// 纯静态确定性函数，便于 EditMode 回归测试与数值迭代。
    /// </summary>
    public static class TacticalCombatMath
    {
        public static SuppressionState EvaluateSuppressionState(float normalizedSuppression)
        {
            if (normalizedSuppression >= TacticalConstants.PinnedThreshold)
            {
                return SuppressionState.Pinned;
            }
            if (normalizedSuppression >= TacticalConstants.SuppressedThreshold)
            {
                return SuppressionState.Suppressed;
            }
            return SuppressionState.Normal;
        }

        public static float GetMoveSpeedMultiplier(SuppressionState state)
        {
            return state switch
            {
                SuppressionState.Pinned => 0.16f,
                SuppressionState.Suppressed => 0.55f,
                _ => 1f
            };
        }

        public static float GetFireRateMultiplier(SuppressionState state, bool outOfAmmo)
        {
            float baseMult = state switch
            {
                SuppressionState.Pinned => 0.35f,
                SuppressionState.Suppressed => 0.68f,
                _ => 1f
            };
            // 弹药耗尽时仅维持极低应急火力，迫使玩家拉回补给点或调度补给
            return outOfAmmo ? baseMult * 0.25f : baseMult;
        }

        public static float AdvanceSuppression(float currentSuppression, float incomingDelta, float deltaTime, bool isUnderFire)
        {
            float next = currentSuppression + incomingDelta;
            if (!isUnderFire && incomingDelta <= 0f)
            {
                next -= TacticalConstants.SuppressionDecayPerSec * deltaTime;
            }
            return math.clamp(next, 0f, 1f);
        }

        /// <summary>
        /// 方向性掩体判定：掩体仅对处于其“防护法线方向”来的火力生效；侧翼包抄（Flanking）绕过掩体。
        /// </summary>
        public static CoverLevel EvaluateDirectionalCover(
            CoverLevel rawCover,
            float2 coverProtectDir,
            float2 defenderPos,
            float2 attackerPos,
            bool attackerIgnoresCover)
        {
            if (attackerIgnoresCover || rawCover <= CoverLevel.None)
            {
                return CoverLevel.None;
            }

            float2 toAttacker = attackerPos - defenderPos;
            float distSq = math.lengthsq(toAttacker);
            if (distSq < 0.0001f)
            {
                return CoverLevel.None;
            }

            float2 dirToAttacker = toAttacker * math.rsqrt(distSq);
            float2 protectNorm = math.normalizesafe(coverProtectDir);
            if (math.lengthsq(protectNorm) < 0.0001f)
            {
                // 环形弹坑/全向工事没有单一法线时视为全向有效
                return rawCover;
            }

            float alignment = math.dot(protectNorm, dirToAttacker);
            return alignment >= TacticalConstants.CoverProtectionDotThreshold ? rawCover : CoverLevel.None;
        }

        /// <summary>
        /// 计算炮弹命中装甲目标的前/侧/后分区。
        /// </summary>
        public static ArmorFacing EvaluateArmorFacing(float2 targetForward, float2 targetPos, float2 attackerPos)
        {
            float2 toAttacker = attackerPos - targetPos;
            float lenSq = math.lengthsq(toAttacker);
            if (lenSq < 0.0001f)
            {
                return ArmorFacing.Front;
            }

            float2 dirToAttacker = toAttacker * math.rsqrt(lenSq);
            float2 fwd = math.normalizesafe(targetForward, new float2(0f, 1f));
            float dot = math.dot(fwd, dirToAttacker);

            // 前 90° 扇区为正面，后 90° 扇区为后部，其余为侧面
            if (dot >= 0.7071f)
            {
                return ArmorFacing.Front;
            }
            if (dot <= -0.7071f)
            {
                return ArmorFacing.Rear;
            }
            return ArmorFacing.Side;
        }

        public static float GetArmorThickness(UnitArchetype target, ArmorFacing facing)
        {
            return facing switch
            {
                ArmorFacing.Front => target.FrontArmorMm,
                ArmorFacing.Rear => target.RearArmorMm,
                ArmorFacing.Top => math.min(target.RearArmorMm, target.SideArmorMm),
                _ => target.SideArmorMm
            };
        }

        /// <summary>
        /// 统一伤害与压制结算（步兵走方向性掩体减伤，装甲走前/侧/后穿深与跳弹）。
        /// </summary>
        public static DamageResolution ResolveDirectHit(
            float baseDamage,
            float baseSuppression,
            float penetrationMm,
            bool ignoresCover,
            UnitArchetype targetArchetype,
            float2 targetPos,
            float2 targetForward,
            CoverLevel targetRawCover,
            float2 targetCoverProtectDir,
            float2 attackerPos)
        {
            if (targetArchetype.IsArmored)
            {
                ArmorFacing facing = EvaluateArmorFacing(targetForward, targetPos, attackerPos);
                float armorMm = GetArmorThickness(targetArchetype, facing);
                if (penetrationMm < armorMm)
                {
                    // 未击穿跳弹：仅造成极轻微震荡伤（小口径打坦克正面几乎无伤）
                    float scratch = penetrationMm >= armorMm * 0.65f ? baseDamage * 0.12f : 0f;
                    return new DamageResolution(scratch, 0f, false, true, CoverLevel.None, facing);
                }

                // 击穿奖励：打穿侧/后装甲触发额外毁伤
                float facingBonus = facing == ArmorFacing.Rear ? 1.45f : (facing == ArmorFacing.Side ? 1.2f : 1.0f);
                return new DamageResolution(baseDamage * facingBonus, 0f, true, false, CoverLevel.None, facing);
            }

            // 步兵与支援武器组：按方向性掩体衰减伤害和压制
            CoverLevel effectiveCover = EvaluateDirectionalCover(
                targetRawCover,
                targetCoverProtectDir,
                targetPos,
                attackerPos,
                ignoresCover);

            float damageMult = effectiveCover switch
            {
                CoverLevel.Garrison => 0.42f,
                CoverLevel.Heavy => 0.50f,
                CoverLevel.Light => 0.75f,
                CoverLevel.Negative => 1.25f,
                _ => 1.0f
            };

            float suppMult = effectiveCover switch
            {
                CoverLevel.Garrison => 0.30f,
                CoverLevel.Heavy => 0.40f,
                CoverLevel.Light => 0.70f,
                CoverLevel.Negative => 1.25f,
                _ => 1.0f
            };

            return new DamageResolution(
                baseDamage * damageMult,
                baseSuppression * suppMult,
                true,
                false,
                effectiveCover,
                ArmorFacing.Front);
        }

        public static float CalculateSplashFalloff(float distance, float splashRadius)
        {
            if (splashRadius <= 0.001f)
            {
                return distance <= 0.1f ? 1f : 0f;
            }
            if (distance >= splashRadius)
            {
                return 0f;
            }
            float normalized = distance / splashRadius;
            return math.clamp(1f - normalized * 0.75f, 0.2f, 1f);
        }
    }
}
