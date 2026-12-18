using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("W.Tests.EditMode")]
[assembly: InternalsVisibleTo("W.Tests.PlayMode")]

namespace W.Core
{
    /// <summary>
    /// 抗战写实军事视觉圣经（Art Bible）单一色板来源。
    /// 场景灯光、材质、战术掩体与 UI 指示均应读取此处定义，避免硬编码杂色。
    /// </summary>
    public static class BattlefieldPalette
    {
        // 环境基调
        public static readonly Color TrenchEarth = FromHex(0x5E, 0x56, 0x4B);
        public static readonly Color CobbleRoad = FromHex(0x6D, 0x67, 0x5C);
        public static readonly Color CanalWater = FromHex(0x36, 0x4C, 0x54);
        public static readonly Color BrickRubble = FromHex(0x47, 0x4B, 0x4E);
        public static readonly Color SandbagTan = FromHex(0x8C, 0x7D, 0x62);
        public static readonly Color TileRoof = FromHex(0x3A, 0x3D, 0x42);
        public static readonly Color TimberWood = FromHex(0x54, 0x40, 0x30);
        public static readonly Color GunsmokeShadow = FromHex(0x24, 0x28, 0x2E);

        // 光影与渐变环境光
        public static readonly Color KeySunlight = FromHex(0xF5, 0xE6, 0xCC);
        public static readonly Color AmbientSky = FromHex(0x6E, 0x7E, 0x91);
        public static readonly Color AmbientEquator = FromHex(0x5E, 0x5B, 0x55);
        public static readonly Color AmbientGround = FromHex(0x3D, 0x36, 0x2E);

        // 阵营识别色
        public static readonly Color NationalistOlive = FromHex(0x5A, 0x6E, 0x58);
        public static readonly Color NationalistHelmet = FromHex(0x3C, 0x4A, 0x3E);
        public static readonly Color EighthRouteSlate = FromHex(0x5E, 0x6B, 0x75);
        public static readonly Color ImperialKhaki = FromHex(0x8A, 0x78, 0x55);
        public static readonly Color ImperialArmor = FromHex(0x6C, 0x5F, 0x45);
        public static readonly Color NeutralBanner = FromHex(0x9A, 0x95, 0x8A);

        // 高对比战术指示强调色
        public static readonly Color TracerAccent = FromHex(0xE8, 0x83, 0x2A);
        public static readonly Color SelectionGold = FromHex(0xF2, 0xC1, 0x4E);
        public static readonly Color CoverHeavyGreen = FromHex(0x4F, 0xA8, 0x66);
        public static readonly Color CoverLightYellow = FromHex(0xD9, 0xB2, 0x3B);
        public static readonly Color PinnedDangerRed = FromHex(0xC9, 0x3B, 0x3B);
        public static readonly Color SupplyCyan = FromHex(0x5C, 0xA8, 0xB8);

        private static Color FromHex(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
