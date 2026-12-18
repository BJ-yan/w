using NUnit.Framework;
using Unity.Mathematics;
using W.Simulation;

namespace W.Tests.EditMode
{
    public class BattleSimulationTests
    {
        [Test]
        public void CapturePointAndTickets_DrainsEnemyToVictory()
        {
            var sim = new BattleSimulation();
            sim.AddCapturePoint("清真寺广场", new float2(0f, 0f), 8f);
            sim.SpawnUnit(TaierzhuangRoster.RocRifleSquad, new float2(0f, 0f), new float2(0f, 1f));
            sim.SpawnUnit(TaierzhuangRoster.IjaRifleSquad, new float2(0f, 45f), new float2(0f, -1f));
            sim.StartMatch();

            float initialEnemyTickets = sim.ImperialTickets;
            for (int i = 0; i < 200; i++) // 10 seconds at 20Hz
            {
                sim.Step(TacticalConstants.SimulationDeltaTime, simulateMovementDirectly: true);
            }

            Assert.AreEqual(Faction.Nationalist, sim.CapturePoints[0].Owner);
            Assert.Less(sim.ImperialTickets, initialEnemyTickets);
        }

        [Test]
        public void SupplyDepot_RestoresAmmoAndHealth_AndCallInDeductsPoints()
        {
            var sim = new BattleSimulation();
            sim.AddSupplyDepot("国军运河辎重站", Faction.Nationalist, new float2(0f, -35f));
            var squad = sim.SpawnUnit(TaierzhuangRoster.RocRifleSquad, new float2(0f, -34f), new float2(0f, 1f));
            sim.SpawnUnit(TaierzhuangRoster.IjaRifleSquad, new float2(0f, 40f), new float2(0f, -1f));
            squad.Ammo = 2;
            squad.Health = 100f;
            sim.StartMatch();

            for (int i = 0; i < 60; i++) // 3 seconds
            {
                sim.Step(TacticalConstants.SimulationDeltaTime, simulateMovementDirectly: true);
            }

            Assert.IsTrue(squad.IsInSupplyAura);
            Assert.Greater(squad.Ammo, 2);
            Assert.Greater(squad.Health, 100f);

            float cpBefore = sim.NationalistCommandPoints;
            bool called = sim.TryCallInReinforcement(Faction.Nationalist, TaierzhuangRoster.RocAtGun, out var atGun);
            Assert.IsTrue(called);
            Assert.IsNotNull(atGun);
            Assert.Less(sim.NationalistCommandPoints, cpBefore);
        }

        [Test]
        public void AiCommander_AdvancesUnitsTowardUnownedSectors()
        {
            var sim = new BattleSimulation();
            sim.AddCapturePoint("东门石桥", new float2(20f, 0f), 8f);
            sim.SpawnUnit(TaierzhuangRoster.RocRifleSquad, new float2(-30f, -35f), new float2(0f, 1f));
            var ija = sim.SpawnUnit(TaierzhuangRoster.IjaRifleSquad, new float2(20f, 35f), new float2(0f, -1f));
            var ai = new AiCommander(Faction.ImperialJapan, 0.5f);
            sim.StartMatch();

            float startZ = ija.Position.y;
            for (int i = 0; i < 60; i++)
            {
                ai.Tick(sim, TacticalConstants.SimulationDeltaTime);
                sim.Step(TacticalConstants.SimulationDeltaTime, simulateMovementDirectly: true);
            }

            Assert.Less(ija.Position.y, startZ - 3f);
        }
    }
}
