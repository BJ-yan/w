using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using W.Simulation;

namespace W.Presentation
{
    /// <summary>
    /// 战场总控与唯一运行态拥有者（Single Owner of MatchState）：
    /// 驱动 20Hz 确定性 BattleSimulation、日军 AiCommander、RTS 框选与键鼠命令、表现层同步与干净重开。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class BattlefieldController : MonoBehaviour
    {
        [SerializeField] public BattlefieldVisualLibrary VisualLibrary;

        public BattleSimulation Simulation { get; private set; }
        public AiCommander EnemyAi { get; private set; }
        public BattlefieldAudio Audio { get; private set; }
        public TacticalCameraRig CameraRig { get; private set; }
        public BattleVfxManager Vfx { get; private set; }

        public bool AttackMoveArmed { get; private set; }
        public bool ReverseMoveArmed { get; private set; }
        public bool IsDragSelecting { get; private set; }
        public Vector2 DragStartScreen { get; private set; }
        public Vector2 DragCurrentScreen { get; private set; }
        public string LatestCombatFeed { get; private set; } = "1938年春 · 守住台儿庄运河三处要塞，击溃日军濑谷支队";

        public event Action<MatchState> MatchStateChanged;
        public event Action<string> CombatNoticeReceived;
        public event Action SelectionChanged;

        private readonly Dictionary<int, UnitView> _unitViews = new Dictionary<int, UnitView>();
        private readonly List<int> _selectedUnitIds = new List<int>();
        private readonly List<CapturePointView> _capturePointViews = new List<CapturePointView>();
        private readonly List<CoverWallView> _coverWallViews = new List<CoverWallView>();

        private float _simAccumulator;
        private Transform _unitsRoot;
        private Camera _mainCamera;

        public IReadOnlyList<int> SelectedUnitIds => _selectedUnitIds;

        private void Awake()
        {
            Time.timeScale = 1f;
            _mainCamera = Camera.main;

            CameraRig = FindAnyObjectByType<TacticalCameraRig>();
            Audio = FindAnyObjectByType<BattlefieldAudio>();
            if (Audio == null)
            {
                var audioGo = new GameObject("BattlefieldAudio");
                Audio = audioGo.AddComponent<BattlefieldAudio>();
            }

            Vfx = FindAnyObjectByType<BattleVfxManager>();
            if (Vfx == null)
            {
                var vfxGo = new GameObject("BattleVfxManager");
                Vfx = vfxGo.AddComponent<BattleVfxManager>();
            }
            Vfx.ConfigureVisualLibrary(VisualLibrary);

            var unitsGo = new GameObject("RuntimeUnits");
            _unitsRoot = unitsGo.transform;

            InitializeSimulationFromScene();
        }

        private void InitializeSimulationFromScene()
        {
            Simulation = new BattleSimulation();
            EnemyAi = new AiCommander(Faction.ImperialJapan, 2.0f);
            Simulation.StateChanged += OnSimulationStateChanged;

            // 1. 注册场景中的可破坏掩体
            var covers = FindObjectsByType<CoverWallView>();
            for (int i = 0; i < covers.Length; i++)
            {
                var c = covers[i];
                var simCover = Simulation.AddCover(
                    c.CoverLabel,
                    new float2(c.transform.position.x, c.transform.position.z),
                    new float2(c.HalfExtents.x, c.HalfExtents.y),
                    new float2(c.ForwardNormal.x, c.ForwardNormal.y),
                    c.CoverLevel,
                    c.MaxIntegrity);
                c.Bind(simCover);
                _coverWallViews.Add(c);
            }

            // 2. 注册场景中的战略据点
            var points = FindObjectsByType<CapturePointView>();
            Array.Sort(points, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var simPoint = Simulation.AddCapturePoint(
                    p.SectorName,
                    new float2(p.transform.position.x, p.transform.position.z),
                    p.CaptureRadius,
                    p.InitialOwner);
                p.Bind(simPoint);
                _capturePointViews.Add(p);
            }

            // 3. 注册实体补给点
            var depots = FindObjectsByType<SupplyDepotView>();
            for (int i = 0; i < depots.Length; i++)
            {
                var d = depots[i];
                var pos = new float2(d.transform.position.x, d.transform.position.z);
                Simulation.AddSupplyDepot(d.DepotName, d.Faction, pos, d.SupplyRadius);
                if (d.Faction == Faction.Nationalist)
                {
                    Simulation.NationalistSpawnPoint = pos + new float2(0f, 3.5f);
                }
                else if (d.Faction == Faction.ImperialJapan)
                {
                    Simulation.ImperialSpawnPoint = pos + new float2(0f, -3.5f);
                }
            }

            // 4. 部署台儿庄初期敌我参战部队
            SpawnInitialUnits();

            // 标题界面保持活态场景环绕预览
            if (CameraRig != null)
            {
                CameraRig.SetBackdropOrbit(true);
            }
        }

        private void SpawnInitialUnits()
        {
            // 国民革命军（南岸运河阵地：德械中央军 6人班 + 西北军第31师大刀敢死队 5人班 + 民24水冷重机枪 + 37战防炮 + 82迫击炮）
            SpawnAndCreateView(TaierzhuangRoster.RocRifleSquad, new float2(-6f, -28f), new float2(0f, 1f));
            SpawnAndCreateView(TaierzhuangRoster.RocAssaultSquad, new float2(6f, -28f), new float2(0f, 1f));
            SpawnAndCreateView(TaierzhuangRoster.RocHeavyMg, new float2(0f, -24f), new float2(0f, 1f));
            SpawnAndCreateView(TaierzhuangRoster.RocAtGun, new float2(12f, -31f), new float2(0f, 1f));
            SpawnAndCreateView(TaierzhuangRoster.RocMortar, new float2(-12f, -31f), new float2(0f, 1f));

            // 侵华日军濑谷支队（北岸进攻集结地：8人步兵大分队x2 + 空冷九二式重机枪 + 3人八九式掷弹筒 + 九五式轻坦）
            SpawnAndCreateView(TaierzhuangRoster.IjaRifleSquad, new float2(-16f, 29f), new float2(0f, -1f));
            SpawnAndCreateView(TaierzhuangRoster.IjaRifleSquad, new float2(25f, 22f), new float2(0f, -1f));
            SpawnAndCreateView(TaierzhuangRoster.IjaHeavyMg, new float2(0f, 27f), new float2(0f, -1f));
            SpawnAndCreateView(TaierzhuangRoster.IjaKneeMortar, new float2(-8f, 32f), new float2(0f, -1f));
            SpawnAndCreateView(TaierzhuangRoster.IjaType95Tank, new float2(12f, 31f), new float2(0f, -1f));

            // 默认选中首个国军步兵班，开战即可直接下令
            for (int i = 0; i < Simulation.Units.Count; i++)
            {
                if (Simulation.Units[i].Faction == Faction.Nationalist)
                {
                    SelectSingleUnit(Simulation.Units[i].Id);
                    break;
                }
            }
        }

        private UnitView SpawnAndCreateView(string archetypeId, float2 pos, float2 fwd)
        {
            var simUnit = Simulation.SpawnUnit(archetypeId, pos, fwd);
            return CreateViewForSimUnit(simUnit);
        }

        private UnitView CreateViewForSimUnit(SimUnit simUnit)
        {
            if (_unitViews.TryGetValue(simUnit.Id, out var existing))
            {
                return existing;
            }
            var go = new GameObject($"Unit_{simUnit.Id}_{simUnit.Archetype.Id}");
            go.transform.SetParent(_unitsRoot, false);
            var view = go.AddComponent<UnitView>();
            view.Initialize(simUnit, VisualLibrary);
            _unitViews[simUnit.Id] = view;
            return view;
        }

        // ================= 公共控制入口（供 UI 与测试直接调用） =================

        public void StartBattle()
        {
            if (Simulation.State != MatchState.Title) return;
            Time.timeScale = 1f;
            Simulation.StartMatch();
            Audio?.PlayOrderClick();
            Audio?.SetPausedDuck(false);
            CameraRig?.SetBackdropOrbit(false);
        }

        public void TogglePause()
        {
            if (Simulation.State == MatchState.Playing)
            {
                Simulation.SetPaused(true);
                Time.timeScale = 0f;
                Audio?.SetPausedDuck(true);
                Audio?.PlayOrderClick();
            }
            else if (Simulation.State == MatchState.Paused)
            {
                Simulation.SetPaused(false);
                Time.timeScale = 1f;
                Audio?.SetPausedDuck(false);
                Audio?.PlayOrderClick();
            }
        }

        public void RestartBattle()
        {
            Time.timeScale = 1f;
            BattlefieldMaterials.ClearCache();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToTitle()
        {
            // 通过重载场景保证所有静态和模拟状态干净回到 Title
            RestartBattle();
        }

        public bool CallInReinforcement(string archetypeId)
        {
            if (Simulation.TryCallInReinforcement(Faction.Nationalist, archetypeId, out var spawned))
            {
                CreateViewForSimUnit(spawned);
                Audio?.PlayOrderClick();
                SelectSingleUnit(spawned.Id);
                return true;
            }
            return false;
        }

        public void SelectSingleUnit(int unitId, bool focusCamera = false)
        {
            ClearSelectionInternal();
            if (_unitViews.TryGetValue(unitId, out var view) && view.SimUnit.IsAlive && view.SimUnit.Faction == Faction.Nationalist)
            {
                _selectedUnitIds.Add(unitId);
                view.SetSelected(true);
                if (focusCamera && CameraRig != null)
                {
                    CameraRig.FocusOn(view.transform.position);
                }
            }
            SelectionChanged?.Invoke();
        }

        public void ArmAttackMove()
        {
            AttackMoveArmed = true;
            ReverseMoveArmed = false;
            Audio?.PlayOrderClick();
        }

        public void ArmReverseMove()
        {
            ReverseMoveArmed = true;
            AttackMoveArmed = false;
            Audio?.PlayOrderClick();
        }

        public void IssueHoldSelected()
        {
            for (int i = 0; i < _selectedUnitIds.Count; i++)
            {
                var u = Simulation.FindUnit(_selectedUnitIds[i]);
                if (u != null && u.IsAlive)
                {
                    Simulation.IssueMoveOrder(u.Id, u.Position, OrderType.Hold);
                }
            }
            AttackMoveArmed = false;
            ReverseMoveArmed = false;
            Audio?.PlayOrderClick();
        }

        public void IssueRetreatSelected()
        {
            for (int i = 0; i < _selectedUnitIds.Count; i++)
            {
                Simulation.IssueRetreatOrder(_selectedUnitIds[i]);
            }
            AttackMoveArmed = false;
            ReverseMoveArmed = false;
            PublishNotice("选中部队正在撤回运河补给站休整！");
            Audio?.PlayOrderClick();
        }

        public bool TriggerAntiTankGrenadeSelected()
        {
            bool thrown = false;
            for (int i = 0; i < _selectedUnitIds.Count; i++)
            {
                var u = Simulation.FindUnit(_selectedUnitIds[i]);
                if (u == null || !u.IsAlive || !u.Archetype.HasAntiTankGrenade) continue;

                SimUnit target = FindNearestEnemyForGrenade(u);
                if (target != null && Simulation.TryThrowAntiTankGrenade(u.Id, target.Id))
                {
                    thrown = true;
                    if (_unitViews.TryGetValue(u.Id, out var uView))
                    {
                        uView.NotifyGrenadeThrown();
                    }
                }
                else if (target != null)
                {
                    // 若距离略远则先逼近目标
                    Simulation.IssueAttackUnitOrder(u.Id, target.Id);
                    PublishNotice($"{u.Archetype.DisplayName} 正在贴近目标准备投掷集束手榴弹！");
                }
            }
            if (thrown) Audio?.PlayOrderClick();
            return thrown;
        }

        public void IssueMoveSelectedToWorld(Vector3 worldPoint, OrderType orderType = OrderType.Move)
        {
            if (_selectedUnitIds.Count == 0) return;

            int count = _selectedUnitIds.Count;
            for (int i = 0; i < count; i++)
            {
                float col = (i % 3) - (Mathf.Min(count, 3) - 1) * 0.5f;
                float row = i / 3;
                float2 dest = new float2(worldPoint.x + col * 3.4f, worldPoint.z - row * 3.2f);
                Simulation.IssueMoveOrder(_selectedUnitIds[i], dest, orderType);
            }

            Vfx?.SpawnOrderRing(worldPoint, orderType == OrderType.AttackMove);
            Audio?.PlayOrderClick();
        }

        // ================= 帧循环与输入处理 =================

        private void Update()
        {
            if (Simulation == null) return;
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            HandleGlobalHotkeys();

            if (Simulation.State != MatchState.Playing)
            {
                // 标题或结束态仅保持视觉平滑刷新
                SyncUnitViews(Time.unscaledDeltaTime);
                return;
            }

            HandleBattlefieldMouseInput();

            // 固定 20Hz 逻辑步长驱动模拟与 AI
            _simAccumulator += Time.deltaTime;
            int safetySteps = 0;
            while (_simAccumulator >= TacticalConstants.SimulationDeltaTime && safetySteps < 4)
            {
                _simAccumulator -= TacticalConstants.SimulationDeltaTime;
                safetySteps++;

                EnemyAi.Tick(Simulation, TacticalConstants.SimulationDeltaTime);
                Simulation.Step(TacticalConstants.SimulationDeltaTime, simulateMovementDirectly: false);
                ConsumeSimulationEvents();
            }

            SyncUnitViews(Time.deltaTime);
            for (int i = 0; i < _capturePointViews.Count; i++) _capturePointViews[i].UpdateVisual();
            for (int i = 0; i < _coverWallViews.Count; i++) _coverWallViews[i].SyncVisual();
        }

        private void SyncUnitViews(float dt)
        {
            // 确保 AI 增援出来的新单位都有对应 UnitView
            for (int i = 0; i < Simulation.Units.Count; i++)
            {
                var u = Simulation.Units[i];
                if (u.IsAlive && !_unitViews.ContainsKey(u.Id))
                {
                    CreateViewForSimUnit(u);
                }
            }

            bool selectionPruned = false;
            for (int i = _selectedUnitIds.Count - 1; i >= 0; i--)
            {
                var u = Simulation.FindUnit(_selectedUnitIds[i]);
                if (u == null || !u.IsAlive)
                {
                    _selectedUnitIds.RemoveAt(i);
                    selectionPruned = true;
                }
            }
            if (selectionPruned) SelectionChanged?.Invoke();

            foreach (var kv in _unitViews)
            {
                kv.Value.SyncWithSimulation(dt, _mainCamera);
            }
        }

        private void ConsumeSimulationEvents()
        {
            var events = Simulation.FrameEvents;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                Vector3 from = new Vector3(ev.From.x, 1.0f, ev.From.y);
                Vector3 to = new Vector3(ev.To.x, 0.8f, ev.To.y);

                if (_unitViews.TryGetValue(ev.SourceUnitId, out var srcView) && srcView != null && srcView.MuzzlePoint != null)
                {
                    from = srcView.MuzzlePoint.position;
                }

                switch (ev.Type)
                {
                    case CombatEventType.ShotFired:
                        if (srcView != null) srcView.NotifyShotFired();
                        var srcUnit = Simulation.FindUnit(ev.SourceUnitId);
                        bool isHeavy = srcUnit != null && (srcUnit.Archetype.IsIndirectFire || srcUnit.Archetype.Role == UnitRole.AntiTankGun || srcUnit.Archetype.IsArmored);
                        bool isMg = srcUnit != null && srcUnit.Archetype.Role == UnitRole.HeavyMachineGun;
                        Vfx?.SpawnTracer(from, to, isHeavy);
                        Audio?.PlayShot(isHeavy, isMg, from);
                        break;

                    case CombatEventType.Explosion:
                    case CombatEventType.AntiTankGrenade:
                        Vfx?.SpawnExplosion(new Vector3(ev.To.x, 0f, ev.To.y), Mathf.Max(2.2f, ev.Radius));
                        Audio?.PlayExplosion(to);
                        CameraRig?.TriggerExplosionShake(ev.Radius > 3.5f ? 0.85f : 0.48f);
                        if (!string.IsNullOrEmpty(ev.Message)) PublishNotice(ev.Message);
                        break;

                    case CombatEventType.Ricochet:
                        Vfx?.SpawnRicochetSparks(new Vector3(ev.To.x, 0f, ev.To.y));
                        Audio?.PlayRicochet();
                        if (!string.IsNullOrEmpty(ev.Message)) PublishNotice(ev.Message);
                        break;

                    case CombatEventType.SectorCaptured:
                        Audio?.PlaySectorCaptured();
                        if (!string.IsNullOrEmpty(ev.Message)) PublishNotice(ev.Message);
                        break;

                    case CombatEventType.UnitKilled:
                        Vfx?.SpawnExplosion(new Vector3(ev.To.x, 0f, ev.To.y), 2.5f);
                        if (!string.IsNullOrEmpty(ev.Message)) PublishNotice(ev.Message);
                        break;

                    case CombatEventType.UnitCalledIn:
                        if (!string.IsNullOrEmpty(ev.Message)) PublishNotice(ev.Message);
                        break;
                }
            }
            Simulation.ClearFrameEvents();
        }

        private void HandleGlobalHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (Simulation.State == MatchState.Title &&
                Time.timeSinceLevelLoad > 0.35f &&
                (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                StartBattle();
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (AttackMoveArmed || ReverseMoveArmed)
                {
                    AttackMoveArmed = false;
                    ReverseMoveArmed = false;
                    return;
                }
                if (Simulation.State == MatchState.Playing || Simulation.State == MatchState.Paused)
                {
                    TogglePause();
                }
                return;
            }

            if (Simulation.State != MatchState.Playing) return;

            if (kb.rKey.wasPressedThisFrame) IssueRetreatSelected();
            if (kb.gKey.wasPressedThisFrame) TriggerAntiTankGrenadeSelected();
            if (kb.uKey.wasPressedThisFrame) ArmReverseMove();
            if (kb.xKey.wasPressedThisFrame) IssueHoldSelected();

            // 数字键 1~5 快速选中前 5 支国军部队
            Key[] numKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
            for (int k = 0; k < numKeys.Length; k++)
            {
                if (kb[numKeys[k]].wasPressedThisFrame)
                {
                    SelectNationalistByIndex(k);
                }
            }
        }

        private void SelectNationalistByIndex(int index)
        {
            int seen = 0;
            for (int i = 0; i < Simulation.Units.Count; i++)
            {
                var u = Simulation.Units[i];
                if (!u.IsAlive || u.Faction != Faction.Nationalist) continue;
                if (seen == index)
                {
                    SelectSingleUnit(u.Id, focusCamera: false);
                    return;
                }
                seen++;
            }
        }

        private void HandleBattlefieldMouseInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || _mainCamera == null) return;

            // 鼠标停在 UI 面板上时不穿透到战场
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Vector2 screenPos = mouse.position.ReadValue();

            // 左键按下：启动框选或触发武装指令
            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (AttackMoveArmed || ReverseMoveArmed)
                {
                    if (TryRaycastBattlefield(screenPos, out var hitUnit, out var hitPoint))
                    {
                        if (AttackMoveArmed && hitUnit != null && hitUnit.SimUnit.Faction == Faction.ImperialJapan)
                        {
                            IssueAttackTargetSelected(hitUnit.UnitId, hitUnit.transform.position);
                        }
                        else
                        {
                            IssueMoveSelectedToWorld(hitPoint, ReverseMoveArmed ? OrderType.ReverseMove : OrderType.AttackMove);
                        }
                    }
                    AttackMoveArmed = false;
                    ReverseMoveArmed = false;
                    return;
                }

                IsDragSelecting = true;
                DragStartScreen = screenPos;
                DragCurrentScreen = screenPos;
            }

            if (IsDragSelecting && mouse.leftButton.isPressed)
            {
                DragCurrentScreen = screenPos;
            }

            if (IsDragSelecting && mouse.leftButton.wasReleasedThisFrame)
            {
                IsDragSelecting = false;
                bool shift = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
                if (Vector2.Distance(DragStartScreen, screenPos) < 12f)
                {
                    SelectAtPoint(screenPos, shift);
                }
                else
                {
                    SelectInScreenRect(DragStartScreen, screenPos, shift);
                }
            }

            // 右键：攻击敌军或移动到指定点（支持掩体吸附）
            if (mouse.rightButton.wasPressedThisFrame && !pointerOverUi && _selectedUnitIds.Count > 0)
            {
                AttackMoveArmed = false;
                if (TryRaycastBattlefield(screenPos, out var hitUnit, out var hitPoint))
                {
                    if (hitUnit != null && hitUnit.SimUnit.Faction == Faction.ImperialJapan)
                    {
                        IssueAttackTargetSelected(hitUnit.UnitId, hitUnit.transform.position);
                    }
                    else
                    {
                        OrderType order = ReverseMoveArmed ? OrderType.ReverseMove : OrderType.Move;
                        ReverseMoveArmed = false;
                        IssueMoveSelectedToWorld(hitPoint, order);
                    }
                }
            }
        }

        private void IssueAttackTargetSelected(int enemyUnitId, Vector3 enemyPos)
        {
            for (int i = 0; i < _selectedUnitIds.Count; i++)
            {
                Simulation.IssueAttackUnitOrder(_selectedUnitIds[i], enemyUnitId);
            }
            Vfx?.SpawnOrderRing(enemyPos, isAttackOrDanger: true, endRadius: 2.6f);
            Audio?.PlayOrderClick();
        }

        private void SelectAtPoint(Vector2 screenPos, bool additive)
        {
            if (!additive) ClearSelectionInternal();

            if (TryRaycastBattlefield(screenPos, out var hitUnit, out _) &&
                hitUnit != null &&
                hitUnit.SimUnit.IsAlive &&
                hitUnit.SimUnit.Faction == Faction.Nationalist)
            {
                if (!_selectedUnitIds.Contains(hitUnit.UnitId))
                {
                    _selectedUnitIds.Add(hitUnit.UnitId);
                    hitUnit.SetSelected(true);
                }
                Audio?.PlayOrderClick();
            }
            SelectionChanged?.Invoke();
        }

        private void SelectInScreenRect(Vector2 start, Vector2 end, bool additive)
        {
            if (!additive) ClearSelectionInternal();

            Vector2 min = Vector2.Min(start, end);
            Vector2 max = Vector2.Max(start, end);
            var rect = new Rect(min.x, min.y, max.x - min.x, max.y - min.y);

            foreach (var kv in _unitViews)
            {
                var view = kv.Value;
                if (view == null || !view.SimUnit.IsAlive || view.SimUnit.Faction != Faction.Nationalist) continue;
                Vector3 sp = _mainCamera.WorldToScreenPoint(view.transform.position);
                if (sp.z > 0f && rect.Contains(new Vector2(sp.x, sp.y)))
                {
                    if (!_selectedUnitIds.Contains(view.UnitId))
                    {
                        _selectedUnitIds.Add(view.UnitId);
                        view.SetSelected(true);
                    }
                }
            }
            if (_selectedUnitIds.Count > 0) Audio?.PlayOrderClick();
            SelectionChanged?.Invoke();
        }

        private void ClearSelectionInternal()
        {
            for (int i = 0; i < _selectedUnitIds.Count; i++)
            {
                if (_unitViews.TryGetValue(_selectedUnitIds[i], out var v) && v != null)
                {
                    v.SetSelected(false);
                }
            }
            _selectedUnitIds.Clear();
        }

        private bool TryRaycastBattlefield(Vector2 screenPos, out UnitView hitUnit, out Vector3 hitPoint)
        {
            hitUnit = null;
            hitPoint = Vector3.zero;
            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            var hits = Physics.RaycastAll(ray, 300f);
            if (hits == null || hits.Length == 0) return false;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var uv = hits[i].collider.GetComponentInParent<UnitView>();
                if (uv != null && uv.SimUnit != null && uv.SimUnit.IsAlive)
                {
                    hitUnit = uv;
                    hitPoint = hits[i].point;
                    return true;
                }
            }

            hitPoint = hits[0].point;
            hitPoint.y = 0f;
            return true;
        }

        private SimUnit FindNearestEnemyForGrenade(SimUnit attacker)
        {
            SimUnit best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < Simulation.Units.Count; i++)
            {
                var e = Simulation.Units[i];
                if (!e.IsAlive || e.Faction == attacker.Faction) continue;
                float dist = math.distance(attacker.Position, e.Position);
                // 优先瞄准日军九五式轻坦
                float score = (e.Archetype.IsArmored ? 100f : 0f) - dist;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private void OnSimulationStateChanged(MatchState state)
        {
            if (state == MatchState.Won)
            {
                Audio?.PlayMatchResult(true);
                PublishNotice("台儿庄大捷！日军濑谷支队攻势已被击溃！");
            }
            else if (state == MatchState.Lost)
            {
                Audio?.PlayMatchResult(false);
                PublishNotice("运河防线失守，重整兵力再战！");
            }
            MatchStateChanged?.Invoke(state);
        }

        private void PublishNotice(string message)
        {
            LatestCombatFeed = message;
            CombatNoticeReceived?.Invoke(message);
        }
    }
}
