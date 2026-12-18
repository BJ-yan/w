using NUnit.Framework;
using Unity.Mathematics;
using W.Simulation;

namespace W.Tests.EditMode
{
    public class TacticalCombatMathTests
    {
        [Test]
        public void DirectionalCover_ProtectsFront_BypassedWhenFlanked()
        {
            var defenderPos = new float2(0f, 0f);
            var coverProtectDir = new float2(0f, 1f); // 掩体面朝正北（阻挡北方来袭火力）

            var frontAttacker = new float2(0f, 15f);
            var sideFlanker = new float2(15f, -1f);
            var rearFlanker = new float2(0f, -12f);

            Assert.AreEqual(CoverLevel.Heavy, TacticalCombatMath.EvaluateDirectionalCover(CoverLevel.Heavy, coverProtectDir, defenderPos, frontAttacker, false));
            Assert.AreEqual(CoverLevel.None, TacticalCombatMath.EvaluateDirectionalCover(CoverLevel.Heavy, coverProtectDir, defenderPos, sideFlanker, false));
            Assert.AreEqual(CoverLevel.None, TacticalCombatMath.EvaluateDirectionalCover(CoverLevel.Heavy, coverProtectDir, defenderPos, rearFlanker, false));
            Assert.AreEqual(CoverLevel.None, TacticalCombatMath.EvaluateDirectionalCover(CoverLevel.Heavy, coverProtectDir, defenderPos, frontAttacker, true));
        }

        [Test]
        public void Type95TankArmor_RicochetsRifles_PenetratedByAtGunWithRearBonus()
        {
            var tank = TaierzhuangRoster.Get(TaierzhuangRoster.IjaType95Tank);
            var tankPos = new float2(0f, 0f);
            var tankFwd = new float2(0f, -1f); // 车头朝南

            var southAttacker = new float2(0f, -20f); // 正面
            var eastAttacker = new float2(20f, 0f);   // 侧面
            var northAttacker = new float2(0f, 20f);  // 屁股

            // 步枪弹（穿深 4mm）打正面 12mm 跳弹
            var rifleHit = TacticalCombatMath.ResolveDirectHit(15f, 0.1f, 4f, false, tank, tankPos, tankFwd, CoverLevel.None, float2.zero, southAttacker);
            Assert.IsTrue(rifleHit.Ricocheted);
            Assert.IsFalse(rifleHit.Penetrated);
            Assert.AreEqual(0f, rifleHit.FinalDamage, 0.001f);

            // 37mm 战防炮（穿深 38mm）打正面击穿，打后部伤害更高
            var atFront = TacticalCombatMath.ResolveDirectHit(95f, 0.08f, 38f, false, tank, tankPos, tankFwd, CoverLevel.None, float2.zero, southAttacker);
            var atSide = TacticalCombatMath.ResolveDirectHit(95f, 0.08f, 38f, false, tank, tankPos, tankFwd, CoverLevel.None, float2.zero, eastAttacker);
            var atRear = TacticalCombatMath.ResolveDirectHit(95f, 0.08f, 38f, false, tank, tankPos, tankFwd, CoverLevel.None, float2.zero, northAttacker);

            Assert.IsTrue(atFront.Penetrated);
            Assert.AreEqual(ArmorFacing.Front, atFront.HitFacing);
            Assert.AreEqual(ArmorFacing.Side, atSide.HitFacing);
            Assert.AreEqual(ArmorFacing.Rear, atRear.HitFacing);
            Assert.Greater(atSide.FinalDamage, atFront.FinalDamage);
            Assert.Greater(atRear.FinalDamage, atSide.FinalDamage);
        }

        [Test]
        public void SuppressionState_TransitionsAndDecaysProperly()
        {
            float s = 0f;
            Assert.AreEqual(SuppressionState.Normal, TacticalCombatMath.EvaluateSuppressionState(s));

            s = TacticalCombatMath.AdvanceSuppression(s, 0.45f, 0.05f, true);
            Assert.AreEqual(SuppressionState.Suppressed, TacticalCombatMath.EvaluateSuppressionState(s));
            Assert.Less(TacticalCombatMath.GetMoveSpeedMultiplier(SuppressionState.Suppressed), 1f);

            s = TacticalCombatMath.AdvanceSuppression(s, 0.40f, 0.05f, true);
            Assert.AreEqual(SuppressionState.Pinned, TacticalCombatMath.EvaluateSuppressionState(s));
            Assert.Less(TacticalCombatMath.GetMoveSpeedMultiplier(SuppressionState.Pinned), 0.25f);

            // 停火后逐步衰减回正常
            for (int i = 0; i < 160; i++)
            {
                s = TacticalCombatMath.AdvanceSuppression(s, 0f, TacticalConstants.SimulationDeltaTime, false);
            }
            Assert.AreEqual(SuppressionState.Normal, TacticalCombatMath.EvaluateSuppressionState(s));
        }
    }
}
