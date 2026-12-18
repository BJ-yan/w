using System;
using System.Collections.Generic;
using System.Text;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using W.Core;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 双单位数值对测与模型近景检视场控制器（UnitTestArena.unity）：
    /// - 自由挑选任意两个 1938 史料兵种（支持跨阵营与同阵营镜像对测）；
    /// - 支持交战距离、双侧掩体等级（无/轻/重）与全量核心数值（血量/人数/伤害/射速/射程/压制/穿甲/装甲/移速）实时微调；
    /// - 复用正式战局的 20Hz 确定性战斗引擎，实时输出 TTK、双方存活、血量、压制与实际 DPS。
    /// </summary>
    public class UnitTestArenaController : MonoBehaviour
    {
        public BattlefieldVisualLibrary VisualLibrary;

        [Header("Dynamic Arena Covers")]
        public GameObject CoverAHeavy;
        public GameObject CoverALight;
        public GameObject CoverBHeavy;
        public GameObject CoverBLight;

        public BattleSimulation Simulation { get; private set; }
        public UnitArchetype StatsA { get; private set; }
        public UnitArchetype StatsB { get; private set; }
        public string ArchetypeIdA { get; private set; } = TaierzhuangRoster.RocRifleSquad;
        public string ArchetypeIdB { get; private set; } = TaierzhuangRoster.IjaRifleSquad;

        public float EngagementDistance { get; private set; } = 16f;
        public CoverLevel CoverLevelA { get; private set; } = CoverLevel.None;
        public CoverLevel CoverLevelB { get; private set; } = CoverLevel.None;

        public bool IsFighting { get; private set; }
        public bool IsPaused { get; private set; }
        public float ArenaTimeScale { get; private set; } = 1f;
        public float DuelElapsed { get; private set; }
        public int ShotsFiredA { get; private set; }
        public int ShotsFiredB { get; private set; }
        public float DamageDealtA { get; private set; }
        public float DamageDealtB { get; private set; }
        public string WinnerSummary { get; private set; } = "待命 · 检视或点击【开始对抗】";

        public SimUnit UnitA { get; private set; }
        public SimUnit UnitB { get; private set; }

        private TacticalCameraRig _cameraRig;
        private BattleVfxManager _vfx;
        private BattlefieldAudio _audio;
        private UnitView _viewA;
        private UnitView _viewB;
        private float _simAccumulator;
        private float _lastHpA;
        private float _lastHpB;

        private void Awake()
        {
            _cameraRig = FindAnyObjectByType<TacticalCameraRig>();
            _vfx = FindAnyObjectByType<BattleVfxManager>();
            _audio = FindAnyObjectByType<BattlefieldAudio>();

            ResetStatsA(ArchetypeIdA);
            ResetStatsB(ArchetypeIdB);
        }

        private void Start()
        {
            Time.timeScale = 1f;
            if (_cameraRig != null)
            {
                _cameraRig.SetArenaPreset(new Vector3(0f, 0.9f, 0f), 19f, 28f, 0f);
            }
            SpawnPair(startCombat: false);
        }

        public void SelectUnitA(string archetypeId)
        {
            ArchetypeIdA = archetypeId;
            ResetStatsA(archetypeId);
            SpawnPair(startCombat: false);
        }

        public void SelectUnitB(string archetypeId)
        {
            ArchetypeIdB = archetypeId;
            ResetStatsB(archetypeId);
            SpawnPair(startCombat: false);
        }

        public void ResetStatsA(string archetypeId = null)
        {
            if (!string.IsNullOrEmpty(archetypeId)) ArchetypeIdA = archetypeId;
            StatsA = TaierzhuangRoster.Get(ArchetypeIdA).Clone();
            StatsA.Faction = Faction.Nationalist;
        }

        public void ResetStatsB(string archetypeId = null)
        {
            if (!string.IsNullOrEmpty(archetypeId)) ArchetypeIdB = archetypeId;
            StatsB = TaierzhuangRoster.Get(ArchetypeIdB).Clone();
            StatsB.Faction = Faction.ImperialJapan;
        }

        public void SetDistance(float meters)
        {
            EngagementDistance = Mathf.Clamp(meters, 6f, 38f);
            if (!IsFighting)
            {
                SpawnPair(startCombat: false);
            }
        }

        public void SetCoverA(CoverLevel level)
        {
            CoverLevelA = level;
            if (!IsFighting) SpawnPair(startCombat: false);
        }

        public void SetCoverB(CoverLevel level)
        {
            CoverLevelB = level;
            if (!IsFighting) SpawnPair(startCombat: false);
        }

        public void SetTimeScale(float scale)
        {
            ArenaTimeScale = Mathf.Clamp(scale, 0.25f, 4f);
            if (!IsPaused) Time.timeScale = ArenaTimeScale;
        }

        public void TogglePause()
        {
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : ArenaTimeScale;
        }

        public void FocusOverview()
        {
            _cameraRig?.SetArenaPreset(new Vector3(0f, 0.9f, 0f), Mathf.Clamp(EngagementDistance * 1.15f, 14f, 36f), 34f, 0f);
        }

        public void FocusLowAngle()
        {
            _cameraRig?.SetArenaPreset(new Vector3(0f, 0.95f, 0f), Mathf.Clamp(EngagementDistance * 0.85f, 9f, 24f), 17f, 18f);
        }

        public void FocusUnitA()
        {
            Vector3 p = UnitA != null ? new Vector3(UnitA.Position.x, 1.0f, UnitA.Position.y) : new Vector3(-EngagementDistance * 0.5f, 1.0f, 0f);
            _cameraRig?.SetArenaPreset(p, 7.2f, 20f, 32f);
        }

        public void FocusUnitB()
        {
            Vector3 p = UnitB != null ? new Vector3(UnitB.Position.x, 1.0f, UnitB.Position.y) : new Vector3(EngagementDistance * 0.5f, 1.0f, 0f);
            _cameraRig?.SetArenaPreset(p, 7.2f, 20f, -32f);
        }

        public void ReturnToMainBattle()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("BattlefieldSandbox");
        }

        public string BuildStatsExportSummary()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== 台儿庄 1938 单位数值测试快照 ===");
            sb.AppendLine($"距离={EngagementDistance:F1}m | A掩体={CoverLevelA} | B掩体={CoverLevelB} | 耗时={DuelElapsed:F1}s | 结果={WinnerSummary}");
            AppendUnitSummary(sb, "A方", StatsA);
            AppendUnitSummary(sb, "B方", StatsB);
            string txt = sb.ToString();
            GUIUtility.systemCopyBuffer = txt;
            Debug.Log(txt);
            return txt;
        }

        private static void AppendUnitSummary(StringBuilder sb, string tag, UnitArchetype a)
        {
            sb.AppendLine($"{tag} [{a.Id}] {a.DisplayName}: SquadSize={a.SquadSize}, MaxHealth={a.MaxHealth:F0}, DamagePerShot={a.DamagePerShot:F1}, FireInterval={a.FireInterval:F2}s, AttackRange={a.AttackRange:F1}m, Suppression={a.SuppressionPerShot:F2}, Pen={a.ArmorPenetrationMm:F0}mm, FrontArmor={a.FrontArmorMm:F0}mm, MoveSpeed={a.MoveSpeed:F1}");
        }

        public void SpawnPair(bool startCombat)
        {
            ClearViews();

            IsPaused = false;
            Time.timeScale = ArenaTimeScale;
            IsFighting = startCombat;
            DuelElapsed = 0f;
            ShotsFiredA = 0;
            ShotsFiredB = 0;
            DamageDealtA = 0f;
            DamageDealtB = 0f;
            _simAccumulator = 0f;
            WinnerSummary = startCombat ? "交火测试中..." : "模型检视模式（点击【开始对抗】开火测试）";

            float halfDist = EngagementDistance * 0.5f;
            UpdateArenaCovers(halfDist);

            Simulation = new BattleSimulation();
            Simulation.NationalistSpawnPoint = new float2(-30f, 0f);
            Simulation.ImperialSpawnPoint = new float2(30f, 0f);

            // 将当前激活的掩体注册进确定性模拟（完全复刻正式战场掩体减伤与压制规则！）
            foreach (var cw in FindObjectsByType<CoverWallView>())
            {
                if (!cw.gameObject.activeInHierarchy) continue;
                Vector3 p = cw.transform.position;
                var simCover = Simulation.AddCover(
                    cw.CoverLabel,
                    new float2(p.x, p.z),
                    new float2(cw.HalfExtents.x, cw.HalfExtents.y),
                    new float2(cw.ForwardNormal.x, cw.ForwardNormal.y),
                    cw.CoverLevel,
                    cw.MaxIntegrity);
                cw.Bind(simCover);
            }

            // 克隆当前面板编辑后的数值快照，注入仿真器
            var runA = StatsA.Clone();
            runA.Faction = Faction.Nationalist;
            runA.MaxAmmo = 999; // 测试场不因弹尽中断 DPS 采样
            var runB = StatsB.Clone();
            runB.Faction = Faction.ImperialJapan;
            runB.MaxAmmo = 999;

            UnitA = Simulation.SpawnCustomUnit(runA, new float2(-halfDist, 0f), new float2(1f, 0f));
            UnitB = Simulation.SpawnCustomUnit(runB, new float2(halfDist, 0f), new float2(-1f, 0f));
            _lastHpA = UnitA.Health;
            _lastHpB = UnitB.Health;

            _viewA = CreateUnitView(UnitA);
            _viewB = CreateUnitView(UnitB);

            if (startCombat)
            {
                Simulation.StartMatch();
                Simulation.IssueAttackUnitOrder(UnitA.Id, UnitB.Id);
                Simulation.IssueAttackUnitOrder(UnitB.Id, UnitA.Id);
            }
        }

        private void UpdateArenaCovers(float halfDist)
        {
            PositionCoverPair(CoverAHeavy, CoverALight, CoverLevelA, new Vector3(-halfDist + 1.35f, 0f, 0f), new Vector2(1f, 0f));
            PositionCoverPair(CoverBHeavy, CoverBLight, CoverLevelB, new Vector3(halfDist - 1.35f, 0f, 0f), new Vector2(-1f, 0f));
        }

        private static void PositionCoverPair(GameObject heavy, GameObject light, CoverLevel level, Vector3 pos, Vector2 fwd)
        {
            if (heavy != null)
            {
                heavy.SetActive(level == CoverLevel.Heavy);
                heavy.transform.position = pos;
                var cw = heavy.GetComponent<CoverWallView>();
                if (cw != null) cw.ForwardNormal = fwd;
            }
            if (light != null)
            {
                light.SetActive(level == CoverLevel.Light);
                light.transform.position = pos;
                var cw = light.GetComponent<CoverWallView>();
                if (cw != null) cw.ForwardNormal = fwd;
            }
        }

        private UnitView CreateUnitView(SimUnit simUnit)
        {
            var go = new GameObject($"ArenaUnit_{simUnit.Id}_{simUnit.Archetype.Id}");
            go.transform.position = new Vector3(simUnit.Position.x, 0f, simUnit.Position.y);
            var view = go.AddComponent<UnitView>();
            view.Initialize(simUnit, VisualLibrary);
            return view;
        }

        private void ClearViews()
        {
            if (_viewA != null) { Destroy(_viewA.gameObject); _viewA = null; }
            if (_viewB != null) { Destroy(_viewB.gameObject); _viewB = null; }
            UnitA = null;
            UnitB = null;
        }

        private void Update()
        {
            if (Simulation == null) return;

            if (IsFighting && !IsPaused)
            {
                float dt = Time.deltaTime;
                _simAccumulator += dt;
                float step = TacticalConstants.SimulationDeltaTime;
                while (_simAccumulator >= step)
                {
                    _simAccumulator -= step;
                    StepSimulation(step);
                }
            }

            float vdt = IsPaused ? 0f : Time.deltaTime;
            var mainCam = Camera.main;
            if (_viewA != null) _viewA.SyncWithSimulation(vdt, mainCam);
            if (_viewB != null) _viewB.SyncWithSimulation(vdt, mainCam);
        }

        private void StepSimulation(float step)
        {
            if (UnitA == null || UnitB == null) return;

            bool bothAlive = UnitA.IsAlive && UnitB.IsAlive;
            if (bothAlive)
            {
                DuelElapsed += step;
                // 保持双方持续交战（若超出射程则自动接敌至射程内）
                if (UnitA.TargetUnitId == 0 && UnitB.IsAlive) Simulation.IssueAttackUnitOrder(UnitA.Id, UnitB.Id);
                if (UnitB.TargetUnitId == 0 && UnitA.IsAlive) Simulation.IssueAttackUnitOrder(UnitB.Id, UnitA.Id);
            }

            Simulation.Step(step, simulateMovementDirectly: false);

            // 累计真实净伤害统计
            if (UnitA.Health < _lastHpA) { DamageDealtB += (_lastHpA - UnitA.Health); _lastHpA = UnitA.Health; }
            if (UnitB.Health < _lastHpB) { DamageDealtA += (_lastHpB - UnitB.Health); _lastHpB = UnitB.Health; }

            // 驱动弹道 VFX、受击与开火动画
            var events = Simulation.FrameEvents;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                Vector3 from = new Vector3(ev.From.x, 1.15f, ev.From.y);
                Vector3 to = new Vector3(ev.To.x, 0.85f, ev.To.y);

                if (ev.Type == CombatEventType.ShotFired)
                {
                    if (ev.SourceUnitId == UnitA.Id) { ShotsFiredA++; _viewA?.NotifyShotFired(); }
                    if (ev.SourceUnitId == UnitB.Id) { ShotsFiredB++; _viewB?.NotifyShotFired(); }
                    var src = Simulation.FindUnit(ev.SourceUnitId);
                    bool heavy = src != null && (src.Archetype.IsArmored || src.Archetype.Role == UnitRole.AntiTankGun || src.Archetype.IsIndirectFire);
                    bool isMg = src != null && src.Archetype.Role == UnitRole.HeavyMachineGun;
                    _vfx?.SpawnTracer(from, to, heavy);
                    _audio?.PlayShot(heavy, isMg, from);
                }
                else if (ev.Type == CombatEventType.Explosion || ev.Type == CombatEventType.AntiTankGrenade)
                {
                    _vfx?.SpawnExplosion(new Vector3(ev.To.x, 0.1f, ev.To.y), Mathf.Max(2.2f, ev.Radius));
                    _audio?.PlayExplosion(to);
                }
                else if (ev.Type == CombatEventType.Ricochet)
                {
                    _vfx?.SpawnRicochetSparks(new Vector3(ev.To.x, 0.1f, ev.To.y));
                    _audio?.PlayRicochet();
                }
                else if (ev.Type == CombatEventType.UnitKilled)
                {
                    _vfx?.SpawnExplosion(new Vector3(ev.To.x, 0.1f, ev.To.y), 2.2f);
                }
            }
            Simulation.ClearFrameEvents();

            if (bothAlive && (!UnitA.IsAlive || !UnitB.IsAlive))
            {
                IsFighting = false;
                if (UnitA.IsAlive && !UnitB.IsAlive)
                    WinnerSummary = $"A方【{StatsA.DisplayName}】胜出！（用时 {DuelElapsed:F1}s，剩余 {UnitA.AliveMembers}/{StatsA.SquadSize}人，血量 {UnitA.Health:F0}）";
                else if (UnitB.IsAlive && !UnitA.IsAlive)
                    WinnerSummary = $"B方【{StatsB.DisplayName}】胜出！（用时 {DuelElapsed:F1}s，剩余 {UnitB.AliveMembers}/{StatsB.SquadSize}人，血量 {UnitB.Health:F0}）";
                else
                    WinnerSummary = $"同归于尽！（用时 {DuelElapsed:F1}s）";
            }
        }
    }
}
