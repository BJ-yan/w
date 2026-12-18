using NUnit.Framework;
using W.Core;
using W.Simulation;

namespace W.Tests.EditMode
{
    public class BaselineSanityTests
    {
        [Test]
        public void SimulationTickConstants_AreConsistent()
        {
            Assert.AreEqual(20, TacticalConstants.SimulationTickRateHz);
            Assert.AreEqual(0.05f, TacticalConstants.SimulationDeltaTime, 0.0001f);
            Assert.Less(TacticalConstants.SuppressedThreshold, TacticalConstants.PinnedThreshold);
        }

        [Test]
        public void BattlefieldPalette_KeyColorsAreOpaque()
        {
            Assert.AreEqual(1f, BattlefieldPalette.KeySunlight.a, 0.0001f);
            Assert.AreEqual(1f, BattlefieldPalette.TrenchEarth.a, 0.0001f);
            Assert.AreEqual(1f, BattlefieldPalette.CoverHeavyGreen.a, 0.0001f);
            Assert.AreEqual(1f, BattlefieldPalette.PinnedDangerRed.a, 0.0001f);
        }
    }
}
