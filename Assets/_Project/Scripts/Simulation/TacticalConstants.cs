using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("W.Tests.EditMode")]
[assembly: InternalsVisibleTo("W.Tests.PlayMode")]

namespace W.Simulation
{
    /// <summary>
    /// 战术模拟层核心常量与枚举（纯 C#，与渲染帧率解耦）。
    /// </summary>
    public static class TacticalConstants
    {
        public const int SimulationTickRateHz = 20;
        public const float SimulationDeltaTime = 1f / SimulationTickRateHz;

        // 压制阈值（0~1 归一化）
        public const float SuppressedThreshold = 0.35f;
        public const float PinnedThreshold = 0.75f;
        public const float SuppressionDecayPerSec = 0.14f;

        // 掩体生效判定距离与正面夹角余弦阈值
        public const float CoverSnapRadius = 3.2f;
        public const float CoverProtectionDotThreshold = 0.25f;

        // 战局默认参数（可由场景或调参面板覆盖）
        public const float DefaultStartingTickets = 300f;
        public const float DefaultTicketDrainPerSec = 2.4f;
        public const float DefaultStartingCommandPoints = 180f;
        public const float BaseCommandPointsPerSec = 4.5f;
        public const float SectorCommandPointsBonusPerSec = 2.0f;
        public const float SupplyAuraRadius = 9.5f;
        public const int MaxUnitsPerFaction = 10;
    }

    public enum Faction : byte
    {
        Neutral = 0,
        Nationalist = 1, // 中国国民革命军（台儿庄守军/中央军调整师）
        ImperialJapan = 2 // 侵华日军（濑谷支队）
    }

    public enum UnitCategory : byte
    {
        Infantry = 0,
        SupportWeapon = 1,
        LightArmor = 2
    }

    public enum UnitRole : byte
    {
        RifleSquad = 0,
        HeavyMachineGun = 1,
        AntiTankGun = 2,
        MortarTeam = 3,
        AssaultSquad = 4,
        LightTank = 5,
        GrenadeDischarger = 6
    }

    public enum OrderType : byte
    {
        Hold = 0,
        Move = 1,
        AttackMove = 2,
        AttackTarget = 3,
        Retreat = 4,
        ReverseMove = 5
    }

    public enum MatchState : byte
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Won = 3,
        Lost = 4
    }

    public enum CoverLevel : byte
    {
        Negative = 0,
        None = 1,
        Light = 2,
        Heavy = 3,
        Garrison = 4
    }

    public enum SuppressionState : byte
    {
        Normal = 0,
        Suppressed = 1,
        Pinned = 2
    }

    public enum ArmorFacing : byte
    {
        Front = 0,
        Side = 1,
        Rear = 2,
        Top = 3
    }
}
