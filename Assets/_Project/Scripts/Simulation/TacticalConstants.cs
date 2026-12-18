using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("W.Tests.EditMode")]
[assembly: InternalsVisibleTo("W.Tests.PlayMode")]

namespace W.Simulation
{
    /// <summary>
    /// 战术模拟层核心常量（纯 C#，与渲染帧率解耦）。
    /// </summary>
    public static class TacticalConstants
    {
        public const int SimulationTickRateHz = 20;
        public const float SimulationDeltaTime = 1f / SimulationTickRateHz;

        // 压制阈值（0~1 归一化）
        public const float SuppressedThreshold = 0.35f;
        public const float PinnedThreshold = 0.75f;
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
