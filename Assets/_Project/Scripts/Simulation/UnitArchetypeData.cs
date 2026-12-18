using System.Collections.Generic;

namespace W.Simulation
{
    /// <summary>
    /// 单位历史编制与武器弹道静态参数。
    /// 后续 M2/M4 可直接由 JSON / ScriptableObject 加载并支持 Steam Workshop Mod 覆盖。
    /// </summary>
    public sealed class UnitArchetype
    {
        public string Id;
        public string DisplayName;
        public string WeaponSummary;
        public Faction Faction;
        public UnitCategory Category;
        public UnitRole Role;

        public int SquadSize;
        public float MaxHealth;
        public float MoveSpeed;
        public float TurnSpeedDeg;
        public float SightRange;
        public float AttackRange;
        public float MinAttackRange;
        public float FireInterval;
        public float DamagePerShot;
        public float SuppressionPerShot;
        public float ArmorPenetrationMm;
        public float SplashRadius;
        public bool IsIndirectFire;
        public bool IgnoresCover;

        // 载具装甲厚度（mm）；步兵为 0
        public float FrontArmorMm;
        public float SideArmorMm;
        public float RearArmorMm;

        // 后勤弹药与增援造价
        public int MaxAmmo;
        public int AmmoPerShot;
        public int CallInCost;

        // 专属战术技能（例如国军步兵集束手榴弹反坦）
        public bool HasAntiTankGrenade;
        public float AntiTankGrenadeRange;
        public float AntiTankGrenadeCooldown;
        public float AntiTankGrenadeDamage;
        public float AntiTankGrenadePenMm;

        public bool IsArmored => FrontArmorMm > 0.1f;

        public UnitArchetype Clone()
        {
            return (UnitArchetype)MemberwiseClone();
        }
    }

    /// <summary>
    /// 台儿庄战役（1938）国军与侵华日军参战单位库。
    /// </summary>
    public static class TaierzhuangRoster
    {
        public const string RocRifleSquad = "roc_rifle_squad";
        public const string RocHeavyMg = "roc_mg24_team";
        public const string RocAtGun = "roc_pak36_at";
        public const string RocMortar = "roc_type20_mortar";
        public const string RocAssaultSquad = "roc_dare_to_die";

        public const string IjaRifleSquad = "ija_rifle_squad";
        public const string IjaHeavyMg = "ija_type92_mg";
        public const string IjaKneeMortar = "ija_type89_discharger";
        public const string IjaType95Tank = "ija_type95_hago";

        private static readonly Dictionary<string, UnitArchetype> Archetypes = BuildRoster();

        public static UnitArchetype Get(string id)
        {
            return Archetypes[id];
        }

        public static IReadOnlyList<UnitArchetype> GetAll()
        {
            var list = new List<UnitArchetype>(Archetypes.Count);
            foreach (var kv in Archetypes)
            {
                list.Add(kv.Value);
            }
            return list;
        }

        public static IReadOnlyList<UnitArchetype> GetCallInOptions(Faction faction)
        {
            var list = new List<UnitArchetype>();
            foreach (var kv in Archetypes)
            {
                if (kv.Value.Faction == faction)
                {
                    list.Add(kv.Value);
                }
            }
            return list;
        }

        private static Dictionary<string, UnitArchetype> BuildRoster()
        {
            var dict = new Dictionary<string, UnitArchetype>
            {
                // ================= 国民革命军（台儿庄守军 / 中央军调整师） =================
                [RocRifleSquad] = new UnitArchetype
                {
                    Id = RocRifleSquad,
                    DisplayName = "国军德械步兵班",
                    WeaponSummary = "6人实编 · 班长驳壳枪 · 1挺 ZB-26 轻机枪 · 4支中正式步枪+刺刀",
                    Faction = Faction.Nationalist,
                    Category = UnitCategory.Infantry,
                    Role = UnitRole.RifleSquad,
                    SquadSize = 6,
                    MaxHealth = 250f,
                    MoveSpeed = 4.5f,
                    TurnSpeedDeg = 260f,
                    SightRange = 28f,
                    AttackRange = 22f,
                    MinAttackRange = 0f,
                    FireInterval = 1.05f,
                    DamagePerShot = 15f,
                    SuppressionPerShot = 0.08f,
                    ArmorPenetrationMm = 4f,
                    SplashRadius = 0f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 36,
                    AmmoPerShot = 1,
                    CallInCost = 65,
                    HasAntiTankGrenade = true,
                    AntiTankGrenadeRange = 12f,
                    AntiTankGrenadeCooldown = 14f,
                    AntiTankGrenadeDamage = 135f,
                    AntiTankGrenadePenMm = 28f
                },
                [RocHeavyMg] = new UnitArchetype
                {
                    Id = RocHeavyMg,
                    DisplayName = "民24式重机枪班",
                    WeaponSummary = "4人炮组 · 7.92mm 水冷套筒马克沁重机枪（强火力压制）",
                    Faction = Faction.Nationalist,
                    Category = UnitCategory.SupportWeapon,
                    Role = UnitRole.HeavyMachineGun,
                    SquadSize = 4,
                    MaxHealth = 195f,
                    MoveSpeed = 3.1f,
                    TurnSpeedDeg = 180f,
                    SightRange = 30f,
                    AttackRange = 27f,
                    MinAttackRange = 0f,
                    FireInterval = 0.55f,
                    DamagePerShot = 12f,
                    SuppressionPerShot = 0.24f,
                    ArmorPenetrationMm = 5f,
                    SplashRadius = 0f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 60,
                    AmmoPerShot = 1,
                    CallInCost = 85
                },
                [RocAtGun] = new UnitArchetype
                {
                    Id = RocAtGun,
                    DisplayName = "37mm 战防炮组",
                    WeaponSummary = "4人炮组 · 德制 PaK 36 37mm 反坦克直瞄炮",
                    Faction = Faction.Nationalist,
                    Category = UnitCategory.SupportWeapon,
                    Role = UnitRole.AntiTankGun,
                    SquadSize = 4,
                    MaxHealth = 190f,
                    MoveSpeed = 2.6f,
                    TurnSpeedDeg = 120f,
                    SightRange = 32f,
                    AttackRange = 34f,
                    MinAttackRange = 4f,
                    FireInterval = 2.7f,
                    DamagePerShot = 95f,
                    SuppressionPerShot = 0.08f,
                    ArmorPenetrationMm = 38f,
                    SplashRadius = 1.6f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 18,
                    AmmoPerShot = 1,
                    CallInCost = 105
                },
                [RocMortar] = new UnitArchetype
                {
                    Id = RocMortar,
                    DisplayName = "20式 82mm 迫击炮组",
                    WeaponSummary = "4人炮组 · 82mm 重型曲射迫击炮（高爆清掩体）",
                    Faction = Faction.Nationalist,
                    Category = UnitCategory.SupportWeapon,
                    Role = UnitRole.MortarTeam,
                    SquadSize = 4,
                    MaxHealth = 175f,
                    MoveSpeed = 2.9f,
                    TurnSpeedDeg = 140f,
                    SightRange = 26f,
                    AttackRange = 42f,
                    MinAttackRange = 10f,
                    FireInterval = 3.8f,
                    DamagePerShot = 62f,
                    SuppressionPerShot = 0.34f,
                    ArmorPenetrationMm = 12f,
                    SplashRadius = 5.2f,
                    IsIndirectFire = true,
                    IgnoresCover = true,
                    MaxAmmo = 16,
                    AmmoPerShot = 1,
                    CallInCost = 110
                },
                [RocAssaultSquad] = new UnitArchetype
                {
                    Id = RocAssaultSquad,
                    DisplayName = "西北军第31师大刀敢死队",
                    WeaponSummary = "5人精锐 · 灰蓝布军装 · 厚背红绸大刀 · 盒子炮 · 胸挂手榴弹",
                    Faction = Faction.Nationalist,
                    Category = UnitCategory.Infantry,
                    Role = UnitRole.AssaultSquad,
                    SquadSize = 5,
                    MaxHealth = 250f,
                    MoveSpeed = 5.2f,
                    TurnSpeedDeg = 300f,
                    SightRange = 26f,
                    AttackRange = 15f,
                    MinAttackRange = 0f,
                    FireInterval = 0.72f,
                    DamagePerShot = 20f,
                    SuppressionPerShot = 0.11f,
                    ArmorPenetrationMm = 4f,
                    SplashRadius = 0f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 30,
                    AmmoPerShot = 1,
                    CallInCost = 90,
                    HasAntiTankGrenade = true,
                    AntiTankGrenadeRange = 13f,
                    AntiTankGrenadeCooldown = 10f,
                    AntiTankGrenadeDamage = 175f,
                    AntiTankGrenadePenMm = 32f
                },

                // ================= 侵华日军（濑谷支队） =================
                [IjaRifleSquad] = new UnitArchetype
                {
                    Id = IjaRifleSquad,
                    DisplayName = "日军濑谷步兵分队",
                    WeaponSummary = "8人大编制 · 分队长指挥刀 · 1挺九六式轻机枪 · 6支长刺刀三八式",
                    Faction = Faction.ImperialJapan,
                    Category = UnitCategory.Infantry,
                    Role = UnitRole.RifleSquad,
                    SquadSize = 8,
                    MaxHealth = 265f,
                    MoveSpeed = 4.4f,
                    TurnSpeedDeg = 250f,
                    SightRange = 28f,
                    AttackRange = 23f,
                    MinAttackRange = 0f,
                    FireInterval = 1.0f,
                    DamagePerShot = 15.5f,
                    SuppressionPerShot = 0.09f,
                    ArmorPenetrationMm = 4f,
                    SplashRadius = 0f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 38,
                    AmmoPerShot = 1,
                    CallInCost = 70
                },
                [IjaHeavyMg] = new UnitArchetype
                {
                    Id = IjaHeavyMg,
                    DisplayName = "九二式重机枪分队",
                    WeaponSummary = "4人炮组 · 7.7mm 空冷散热片九二式重机枪（高密度压制）",
                    Faction = Faction.ImperialJapan,
                    Category = UnitCategory.SupportWeapon,
                    Role = UnitRole.HeavyMachineGun,
                    SquadSize = 4,
                    MaxHealth = 190f,
                    MoveSpeed = 3.0f,
                    TurnSpeedDeg = 170f,
                    SightRange = 30f,
                    AttackRange = 28f,
                    MinAttackRange = 0f,
                    FireInterval = 0.58f,
                    DamagePerShot = 13f,
                    SuppressionPerShot = 0.25f,
                    ArmorPenetrationMm = 5f,
                    SplashRadius = 0f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    MaxAmmo = 60,
                    AmmoPerShot = 1,
                    CallInCost = 85
                },
                [IjaKneeMortar] = new UnitArchetype
                {
                    Id = IjaKneeMortar,
                    DisplayName = "八九式掷弹筒小组",
                    WeaponSummary = "3人轻快游击组 · 50mm 轻便掷弹筒（快速曲射清掩体）",
                    Faction = Faction.ImperialJapan,
                    Category = UnitCategory.SupportWeapon,
                    Role = UnitRole.GrenadeDischarger,
                    SquadSize = 3,
                    MaxHealth = 155f,
                    MoveSpeed = 3.8f,
                    TurnSpeedDeg = 220f,
                    SightRange = 27f,
                    AttackRange = 31f,
                    MinAttackRange = 7f,
                    FireInterval = 2.6f,
                    DamagePerShot = 40f,
                    SuppressionPerShot = 0.26f,
                    ArmorPenetrationMm = 9f,
                    SplashRadius = 3.8f,
                    IsIndirectFire = true,
                    IgnoresCover = true,
                    MaxAmmo = 20,
                    AmmoPerShot = 1,
                    CallInCost = 90
                },
                [IjaType95Tank] = new UnitArchetype
                {
                    Id = IjaType95Tank,
                    DisplayName = "九五式轻型坦克",
                    WeaponSummary = "37mm 战车炮 · 7.7mm 车载机枪（装甲前12/侧8/后6mm）",
                    Faction = Faction.ImperialJapan,
                    Category = UnitCategory.LightArmor,
                    Role = UnitRole.LightTank,
                    SquadSize = 1,
                    MaxHealth = 320f,
                    MoveSpeed = 5.4f,
                    TurnSpeedDeg = 85f,
                    SightRange = 29f,
                    AttackRange = 29f,
                    MinAttackRange = 0f,
                    FireInterval = 2.2f,
                    DamagePerShot = 46f,
                    SuppressionPerShot = 0.22f,
                    ArmorPenetrationMm = 24f,
                    SplashRadius = 2.8f,
                    IsIndirectFire = false,
                    IgnoresCover = false,
                    FrontArmorMm = 12f,
                    SideArmorMm = 8f,
                    RearArmorMm = 6f,
                    MaxAmmo = 26,
                    AmmoPerShot = 1,
                    CallInCost = 140
                }
            };
            return dict;
        }
    }
}
