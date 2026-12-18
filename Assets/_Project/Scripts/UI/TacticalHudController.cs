using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using W.Core;
using W.Presentation;
using W.Simulation;

namespace W.UI
{
    /// <summary>
    /// UI Toolkit 战术 HUD 与 4 态游戏壳控制器（Title / Playing / Paused / Ended）。
    /// 自动挂载中文字体动态 SDF FontAsset（防豆腐块），并绑定战局票数、据点、编制卡片、战术指令、增援呼叫与音频滑块。
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TacticalHudController : MonoBehaviour
    {
        public VisualElement Root { get; private set; }

        private UIDocument _document;
        private BattlefieldController _controller;

        private VisualElement _titleOverlay;
        private VisualElement _hudRoot;
        private VisualElement _pauseOverlay;
        private VisualElement _endOverlay;
        private VisualElement _fadeOverlay;
        private VisualElement _selectionBox;

        private Button _startBattleBtn;
        private Label _rocTicketValue;
        private Label _ijaTicketValue;
        private VisualElement _rocTicketBar;
        private VisualElement _ijaTicketBar;
        private readonly Label[] _sectorPills = new Label[3];
        private Label _matchTimerLabel;
        private Label _combatFeedLabel;

        private VisualElement _squadRosterList;
        private Label _selectedUnitName;
        private Label _selectedUnitWeapon;
        private Label _badgeCover;
        private Label _badgeSuppression;
        private Label _badgeAmmo;
        private Label _badgeSupply;
        private Button _btnAttackMove;
        private Button _btnAtGrenade;
        private Button _btnReverseMove;
        private Button _btnHold;
        private Button _btnRetreat;

        private Label _commandPointsLabel;
        private Button _callInRifle;
        private Button _callInMg;
        private Button _callInAt;
        private Button _callInMortar;
        private Button _callInAssault;

        private Slider _musicVolSlider;
        private Slider _sfxVolSlider;
        private Label _endTitleLabel;
        private Label _endSubtitleLabel;
        private Label _endDurationLabel;
        private Label _endKillsLabel;
        private Label _endLossesLabel;
        private Label _endTicketsLabel;

        private float _displayedRocTickets = TacticalConstants.DefaultStartingTickets;
        private float _displayedIjaTickets = TacticalConstants.DefaultStartingTickets;
        private float _rosterRefreshTimer;
        private int _lastClickedSquadId = -1;
        private float _lastSquadClickTime;

        private FontAsset _runtimeCjkFontAsset;
        private Font _runtimeOsFont;
        private Coroutine _fadeCoroutine;

        private readonly Dictionary<int, Button> _rosterButtons = new Dictionary<int, Button>();

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            _controller = FindAnyObjectByType<BattlefieldController>();
            if (_document == null || _document.rootVisualElement == null) return;

            Root = _document.rootVisualElement;
            ApplyDynamicCjkFont(Root);
            BindElements();
            WireCallbacks();

            if (_controller != null)
            {
                _controller.MatchStateChanged += OnMatchStateChanged;
                _controller.CombatNoticeReceived += OnCombatNotice;
                _controller.SelectionChanged += OnSelectionChanged;
                if (_controller.Simulation != null)
                {
                    ApplyStateVisibility(_controller.Simulation.State, animateFade: false);
                }
            }
        }

        private void Start()
        {
            if (_controller != null && _controller.Simulation != null)
            {
                ApplyStateVisibility(_controller.Simulation.State, animateFade: false);
                RefreshRosterCards(_controller.Simulation);
                RefreshSelectionPanel();
            }
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.MatchStateChanged -= OnMatchStateChanged;
                _controller.CombatNoticeReceived -= OnCombatNotice;
                _controller.SelectionChanged -= OnSelectionChanged;
            }
        }

        private void OnSelectionChanged()
        {
            if (_controller != null && _controller.Simulation != null)
            {
                RefreshRosterCards(_controller.Simulation);
            }
            RefreshSelectionPanel();
        }

        private void OnDestroy()
        {
            if (_runtimeCjkFontAsset != null) Destroy(_runtimeCjkFontAsset);
            if (_runtimeOsFont != null) Destroy(_runtimeOsFont);
        }

        private void ApplyDynamicCjkFont(VisualElement root)
        {
            string[] preferred =
            {
                "PingFang SC",
                "Heiti SC",
                "Hiragino Sans GB",
                "Microsoft YaHei",
                "Noto Sans CJK SC",
                "SimHei",
                "STHeiti"
            };

            _runtimeOsFont = Font.CreateDynamicFontFromOSFont(preferred, 20);
            if (_runtimeOsFont == null) return;

            _runtimeCjkFontAsset = FontAsset.CreateFontAsset(_runtimeOsFont);
            if (_runtimeCjkFontAsset != null)
            {
                _runtimeCjkFontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                _runtimeCjkFontAsset.isMultiAtlasTexturesEnabled = true;
                root.style.unityFontDefinition = FontDefinition.FromSDFFont(_runtimeCjkFontAsset);
            }
        }

        private void BindElements()
        {
            _titleOverlay = Root.Q<VisualElement>("TitleOverlay");
            _hudRoot = Root.Q<VisualElement>("HudRoot");
            _pauseOverlay = Root.Q<VisualElement>("PauseOverlay");
            _endOverlay = Root.Q<VisualElement>("EndOverlay");
            _fadeOverlay = Root.Q<VisualElement>("FadeOverlay");
            _selectionBox = Root.Q<VisualElement>("SelectionBox");

            _startBattleBtn = Root.Q<Button>("StartBattleButton");
            _rocTicketValue = Root.Q<Label>("RocTicketValue");
            _ijaTicketValue = Root.Q<Label>("IjaTicketValue");
            _rocTicketBar = Root.Q<VisualElement>("RocTicketBar");
            _ijaTicketBar = Root.Q<VisualElement>("IjaTicketBar");
            _sectorPills[0] = Root.Q<Label>("Sector0Pill");
            _sectorPills[1] = Root.Q<Label>("Sector1Pill");
            _sectorPills[2] = Root.Q<Label>("Sector2Pill");
            _matchTimerLabel = Root.Q<Label>("MatchTimerLabel");
            _combatFeedLabel = Root.Q<Label>("CombatFeedLabel");

            _squadRosterList = Root.Q<VisualElement>("SquadRosterList");
            _selectedUnitName = Root.Q<Label>("SelectedUnitName");
            _selectedUnitWeapon = Root.Q<Label>("SelectedUnitWeapon");
            _badgeCover = Root.Q<Label>("BadgeCover");
            _badgeSuppression = Root.Q<Label>("BadgeSuppression");
            _badgeAmmo = Root.Q<Label>("BadgeAmmo");
            _badgeSupply = Root.Q<Label>("BadgeSupply");

            _btnAttackMove = Root.Q<Button>("BtnAttackMove");
            _btnAtGrenade = Root.Q<Button>("BtnAtGrenade");
            _btnReverseMove = Root.Q<Button>("BtnReverseMove");
            _btnHold = Root.Q<Button>("BtnHold");
            _btnRetreat = Root.Q<Button>("BtnRetreat");

            _commandPointsLabel = Root.Q<Label>("CommandPointsLabel");
            _callInRifle = Root.Q<Button>("CallInRifle");
            _callInMg = Root.Q<Button>("CallInMg");
            _callInAt = Root.Q<Button>("CallInAt");
            _callInMortar = Root.Q<Button>("CallInMortar");
            _callInAssault = Root.Q<Button>("CallInAssault");

            _musicVolSlider = Root.Q<Slider>("MusicVolSlider");
            _sfxVolSlider = Root.Q<Slider>("SfxVolSlider");
            _endTitleLabel = Root.Q<Label>("EndTitleLabel");
            _endSubtitleLabel = Root.Q<Label>("EndSubtitleLabel");
            _endDurationLabel = Root.Q<Label>("EndDurationLabel");
            _endKillsLabel = Root.Q<Label>("EndKillsLabel");
            _endLossesLabel = Root.Q<Label>("EndLossesLabel");
            _endTicketsLabel = Root.Q<Label>("EndTicketsLabel");
        }

        private void WireCallbacks()
        {
            if (_startBattleBtn != null) _startBattleBtn.clicked += () => _controller?.StartBattle();

            var openArenaBtn = Root.Q<Button>("OpenTestArenaButton");
            if (openArenaBtn != null) openArenaBtn.clicked += LoadUnitTestArena;

            var pauseArenaBtn = Root.Q<Button>("PauseTestArenaButton");
            if (pauseArenaBtn != null) pauseArenaBtn.clicked += LoadUnitTestArena;

            var pauseBtn = Root.Q<Button>("PauseButton");
            if (pauseBtn != null) pauseBtn.clicked += () => _controller?.TogglePause();

            var resumeBtn = Root.Q<Button>("ResumeButton");
            if (resumeBtn != null) resumeBtn.clicked += () => _controller?.TogglePause();

            var pauseRestart = Root.Q<Button>("PauseRestartButton");
            if (pauseRestart != null) pauseRestart.clicked += () => _controller?.RestartBattle();

            var pauseTitle = Root.Q<Button>("PauseTitleButton");
            if (pauseTitle != null) pauseTitle.clicked += () => _controller?.ReturnToTitle();

            var endRestart = Root.Q<Button>("EndRestartButton");
            if (endRestart != null) endRestart.clicked += () => _controller?.RestartBattle();

            var endTitle = Root.Q<Button>("EndTitleButton");
            if (endTitle != null) endTitle.clicked += () => _controller?.ReturnToTitle();

            if (_btnAttackMove != null) _btnAttackMove.clicked += () => _controller?.ArmAttackMove();
            if (_btnAtGrenade != null) _btnAtGrenade.clicked += () => _controller?.TriggerAntiTankGrenadeSelected();
            if (_btnReverseMove != null) _btnReverseMove.clicked += () => _controller?.ArmReverseMove();
            if (_btnHold != null) _btnHold.clicked += () => _controller?.IssueHoldSelected();
            if (_btnRetreat != null) _btnRetreat.clicked += () => _controller?.IssueRetreatSelected();

            if (_callInRifle != null) _callInRifle.clicked += () => _controller?.CallInReinforcement(TaierzhuangRoster.RocRifleSquad);
            if (_callInMg != null) _callInMg.clicked += () => _controller?.CallInReinforcement(TaierzhuangRoster.RocHeavyMg);
            if (_callInAt != null) _callInAt.clicked += () => _controller?.CallInReinforcement(TaierzhuangRoster.RocAtGun);
            if (_callInMortar != null) _callInMortar.clicked += () => _controller?.CallInReinforcement(TaierzhuangRoster.RocMortar);
            if (_callInAssault != null) _callInAssault.clicked += () => _controller?.CallInReinforcement(TaierzhuangRoster.RocAssaultSquad);

            if (_musicVolSlider != null)
            {
                _musicVolSlider.RegisterValueChangedCallback(evt => _controller?.Audio?.SetMusicVolume(evt.newValue));
            }
            if (_sfxVolSlider != null)
            {
                _sfxVolSlider.RegisterValueChangedCallback(evt => _controller?.Audio?.SetSfxVolume(evt.newValue));
            }
        }

        private static void LoadUnitTestArena()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("UnitTestArena");
        }

        private void Update()
        {
            if (_controller == null || _controller.Simulation == null) return;
            var sim = _controller.Simulation;

            if (sim.State == MatchState.Title && _startBattleBtn != null)
            {
                // 标题按钮柔和呼吸脉冲，明确可交互
                float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 3.8f);
                _startBattleBtn.style.opacity = pulse;
                return;
            }

            if (sim.State != MatchState.Playing) return;

            UpdateTopCommandBar(sim, Time.unscaledDeltaTime);
            UpdateDragSelectionBox();
            UpdateOrderButtonHighlights();
            UpdateReinforcementButtons(sim);

            _rosterRefreshTimer += Time.unscaledDeltaTime;
            if (_rosterRefreshTimer >= 0.15f)
            {
                _rosterRefreshTimer = 0f;
                RefreshRosterCards(sim);
                RefreshSelectionPanel();
            }
        }

        private void UpdateTopCommandBar(BattleSimulation sim, float dt)
        {
            // 数值平滑插值动画，拒绝生硬跳变
            _displayedRocTickets = Mathf.Lerp(_displayedRocTickets, sim.NationalistTickets, Mathf.Clamp01(dt * 8f));
            _displayedIjaTickets = Mathf.Lerp(_displayedIjaTickets, sim.ImperialTickets, Mathf.Clamp01(dt * 8f));

            if (_rocTicketValue != null) _rocTicketValue.text = Mathf.CeilToInt(_displayedRocTickets).ToString();
            if (_ijaTicketValue != null) _ijaTicketValue.text = Mathf.CeilToInt(_displayedIjaTickets).ToString();

            if (_rocTicketBar != null)
            {
                float pct = Mathf.Clamp01(_displayedRocTickets / TacticalConstants.DefaultStartingTickets) * 100f;
                _rocTicketBar.style.width = Length.Percent(pct);
            }
            if (_ijaTicketBar != null)
            {
                float pct = Mathf.Clamp01(_displayedIjaTickets / TacticalConstants.DefaultStartingTickets) * 100f;
                _ijaTicketBar.style.width = Length.Percent(pct);
            }

            for (int i = 0; i < _sectorPills.Length && i < sim.CapturePoints.Count; i++)
            {
                var pill = _sectorPills[i];
                var cp = sim.CapturePoints[i];
                if (pill == null) continue;

                pill.text = cp.Name;
                pill.EnableInClassList("sector-pill-roc", cp.Owner == Faction.Nationalist);
                pill.EnableInClassList("sector-pill-ija", cp.Owner == Faction.ImperialJapan);
            }

            if (_matchTimerLabel != null)
            {
                int totalSec = Mathf.FloorToInt(sim.MatchElapsedSeconds);
                _matchTimerLabel.text = $"{totalSec / 60:00}:{totalSec % 60:00}";
            }
        }

        private void UpdateDragSelectionBox()
        {
            if (_selectionBox == null) return;
            bool dragging = _controller.IsDragSelecting &&
                            Vector2.Distance(_controller.DragStartScreen, _controller.DragCurrentScreen) > 10f;
            _selectionBox.EnableInClassList("hidden", !dragging);
            if (!dragging || Root.panel == null) return;

            Vector2 p1 = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(_controller.DragStartScreen.x, Screen.height - _controller.DragStartScreen.y));
            Vector2 p2 = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(_controller.DragCurrentScreen.x, Screen.height - _controller.DragCurrentScreen.y));
            float left = Mathf.Min(p1.x, p2.x);
            float top = Mathf.Min(p1.y, p2.y);
            _selectionBox.style.left = left;
            _selectionBox.style.top = top;
            _selectionBox.style.width = Mathf.Abs(p2.x - p1.x);
            _selectionBox.style.height = Mathf.Abs(p2.y - p1.y);
        }

        private void UpdateOrderButtonHighlights()
        {
            if (_btnAttackMove != null) _btnAttackMove.EnableInClassList("order-btn-armed", _controller.AttackMoveArmed);
            if (_btnReverseMove != null) _btnReverseMove.EnableInClassList("order-btn-armed", _controller.ReverseMoveArmed);
        }

        private void UpdateReinforcementButtons(BattleSimulation sim)
        {
            float cp = sim.NationalistCommandPoints;
            bool atCap = sim.CountAliveUnits(Faction.Nationalist) >= TacticalConstants.MaxUnitsPerFaction;

            if (_commandPointsLabel != null)
            {
                _commandPointsLabel.text = $"征召点 {Mathf.FloorToInt(cp)}";
            }

            _callInRifle?.SetEnabled(!atCap && cp >= TaierzhuangRoster.Get(TaierzhuangRoster.RocRifleSquad).CallInCost);
            _callInMg?.SetEnabled(!atCap && cp >= TaierzhuangRoster.Get(TaierzhuangRoster.RocHeavyMg).CallInCost);
            _callInAt?.SetEnabled(!atCap && cp >= TaierzhuangRoster.Get(TaierzhuangRoster.RocAtGun).CallInCost);
            _callInMortar?.SetEnabled(!atCap && cp >= TaierzhuangRoster.Get(TaierzhuangRoster.RocMortar).CallInCost);
            _callInAssault?.SetEnabled(!atCap && cp >= TaierzhuangRoster.Get(TaierzhuangRoster.RocAssaultSquad).CallInCost);
        }

        private void RefreshRosterCards(BattleSimulation sim)
        {
            if (_squadRosterList == null) return;

            var aliveIds = new HashSet<int>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Faction != Faction.Nationalist) continue;
                aliveIds.Add(u.Id);

                if (!_rosterButtons.TryGetValue(u.Id, out var card))
                {
                    int capturedId = u.Id;
                    card = new Button(() => OnSquadCardClicked(capturedId));
                    card.AddToClassList("squad-card");
                    var titleLbl = new Label { name = "CardTitle" };
                    titleLbl.AddToClassList("squad-card-title");
                    var metaLbl = new Label { name = "CardMeta" };
                    metaLbl.AddToClassList("squad-card-meta");
                    card.Add(titleLbl);
                    card.Add(metaLbl);
                    _squadRosterList.Add(card);
                    _rosterButtons[u.Id] = card;
                }

                bool selected = IsUnitSelected(u.Id);
                card.EnableInClassList("squad-card-selected", selected);

                var tLbl = card.Q<Label>("CardTitle");
                var mLbl = card.Q<Label>("CardMeta");
                if (tLbl != null) tLbl.text = u.Archetype.DisplayName;
                if (mLbl != null)
                {
                    string suppTag = u.SuppressionState == SuppressionState.Pinned ? " [钉死]" : (u.SuppressionState == SuppressionState.Suppressed ? " [受压]" : "");
                    string coverTag = u.CurrentCover >= CoverLevel.Heavy ? " [重掩]" : (u.CurrentCover == CoverLevel.Light ? " [轻掩]" : "");
                    int hpPct = Mathf.CeilToInt(100f * u.Health / u.Archetype.MaxHealth);
                    mLbl.text = $"兵力 {u.AliveMembers}/{u.Archetype.SquadSize} · 血{hpPct}% · 弹{u.Ammo}{coverTag}{suppTag}";
                }
            }

            // 清理阵亡卡片
            var toRemove = new List<int>();
            foreach (var kv in _rosterButtons)
            {
                if (!aliveIds.Contains(kv.Key))
                {
                    kv.Value.RemoveFromHierarchy();
                    toRemove.Add(kv.Key);
                }
            }
            for (int i = 0; i < toRemove.Count; i++) _rosterButtons.Remove(toRemove[i]);
        }

        private void OnSquadCardClicked(int unitId)
        {
            bool doubleClick = _lastClickedSquadId == unitId && (Time.unscaledTime - _lastSquadClickTime) < 0.35f;
            _lastClickedSquadId = unitId;
            _lastSquadClickTime = Time.unscaledTime;
            _controller?.SelectSingleUnit(unitId, focusCamera: doubleClick);
        }

        private bool IsUnitSelected(int unitId)
        {
            var sel = _controller.SelectedUnitIds;
            for (int i = 0; i < sel.Count; i++)
            {
                if (sel[i] == unitId) return true;
            }
            return false;
        }

        private void RefreshSelectionPanel()
        {
            if (_controller == null || _controller.Simulation == null) return;
            var sel = _controller.SelectedUnitIds;
            if (sel.Count == 0)
            {
                if (_selectedUnitName != null) _selectedUnitName.text = "未选中部队";
                if (_selectedUnitWeapon != null) _selectedUnitWeapon.text = "左键框选或点击左下角编制卡片，右键下达进攻/掩体移动指令";
                if (_badgeCover != null) _badgeCover.text = "掩体：--";
                if (_badgeSuppression != null) _badgeSuppression.text = "压制：--";
                if (_badgeAmmo != null) _badgeAmmo.text = "弹药：--";
                if (_badgeSupply != null) _badgeSupply.text = "补给：--";
                _btnAtGrenade?.SetEnabled(false);
                return;
            }

            var lead = _controller.Simulation.FindUnit(sel[0]);
            if (lead == null) return;

            if (_selectedUnitName != null)
            {
                _selectedUnitName.text = sel.Count == 1
                    ? $"{lead.Archetype.DisplayName}（{lead.AliveMembers}/{lead.Archetype.SquadSize}人）"
                    : $"已编组选中 {sel.Count} 支部队（主：{lead.Archetype.DisplayName}）";
            }
            if (_selectedUnitWeapon != null)
            {
                _selectedUnitWeapon.text = lead.Archetype.WeaponSummary;
            }
            if (_badgeCover != null)
            {
                string coverText = lead.CurrentCover switch
                {
                    CoverLevel.Heavy => "掩体：重掩体 (-50%伤)",
                    CoverLevel.Light => "掩体：轻掩体 (-25%伤)",
                    _ => "掩体：开阔地"
                };
                _badgeCover.text = coverText;
                _badgeCover.style.color = lead.CurrentCover >= CoverLevel.Heavy
                    ? BattlefieldPalette.CoverHeavyGreen
                    : (lead.CurrentCover == CoverLevel.Light ? BattlefieldPalette.CoverLightYellow : BattlefieldPalette.NeutralBanner);
            }
            if (_badgeSuppression != null)
            {
                string suppText = lead.SuppressionState switch
                {
                    SuppressionState.Pinned => "士气：钉死！建议撤退或烟雾破局",
                    SuppressionState.Suppressed => "士气：受火力压制",
                    _ => "士气：正常"
                };
                _badgeSuppression.text = suppText;
                _badgeSuppression.style.color = lead.SuppressionState == SuppressionState.Pinned
                    ? BattlefieldPalette.PinnedDangerRed
                    : (lead.SuppressionState == SuppressionState.Suppressed ? BattlefieldPalette.CoverLightYellow : BattlefieldPalette.CoverHeavyGreen);
            }
            if (_badgeAmmo != null)
            {
                _badgeAmmo.text = $"弹药：{lead.Ammo}/{lead.Archetype.MaxAmmo}";
                _badgeAmmo.style.color = lead.Ammo <= 3 ? BattlefieldPalette.TracerAccent : BattlefieldPalette.KeySunlight;
            }
            if (_badgeSupply != null)
            {
                _badgeSupply.text = lead.IsInSupplyAura ? "后勤：辎重站补给中" : "后勤：前线作战";
                _badgeSupply.style.color = lead.IsInSupplyAura ? BattlefieldPalette.SupplyCyan : BattlefieldPalette.NeutralBanner;
            }

            if (_btnAtGrenade != null)
            {
                bool hasGrenade = lead.Archetype.HasAntiTankGrenade && lead.GrenadeCooldown <= 0.01f;
                _btnAtGrenade.SetEnabled(hasGrenade);
                _btnAtGrenade.text = lead.Archetype.HasAntiTankGrenade && lead.GrenadeCooldown > 0.1f
                    ? $"集束手榴弹 ({Mathf.CeilToInt(lead.GrenadeCooldown)}s)"
                    : "集束手榴弹 [G]";
            }
        }

        private void OnCombatNotice(string msg)
        {
            if (_combatFeedLabel != null)
            {
                _combatFeedLabel.text = msg;
            }
        }

        private void OnMatchStateChanged(MatchState state)
        {
            ApplyStateVisibility(state, animateFade: true);
        }

        private void ApplyStateVisibility(MatchState state, bool animateFade)
        {
            if (_titleOverlay != null) _titleOverlay.EnableInClassList("hidden", state != MatchState.Title);
            if (_hudRoot != null) _hudRoot.EnableInClassList("hidden", state != MatchState.Playing && state != MatchState.Paused);
            if (_pauseOverlay != null) _pauseOverlay.EnableInClassList("hidden", state != MatchState.Paused);
            if (_endOverlay != null) _endOverlay.EnableInClassList("hidden", state != MatchState.Won && state != MatchState.Lost);

            if (state == MatchState.Paused && _controller?.Audio != null)
            {
                _musicVolSlider?.SetValueWithoutNotify(_controller.Audio.MusicVolume);
                _sfxVolSlider?.SetValueWithoutNotify(_controller.Audio.SfxVolume);
            }

            if (state == MatchState.Won || state == MatchState.Lost)
            {
                PopulateEndScreen(state == MatchState.Won);
            }

            if (animateFade && _fadeOverlay != null && isActiveAndEnabled)
            {
                if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = StartCoroutine(Ease.Tween(0.3f, u => _fadeOverlay.style.opacity = 1f - u, Ease.OutCubic, unscaled: true));
            }
        }

        private void PopulateEndScreen(bool won)
        {
            var sim = _controller.Simulation;
            if (_endTitleLabel != null)
            {
                _endTitleLabel.text = won ? "台儿庄大捷" : "运河防线失守";
                _endTitleLabel.style.color = won ? BattlefieldPalette.SelectionGold : BattlefieldPalette.PinnedDangerRed;
            }
            if (_endSubtitleLabel != null)
            {
                _endSubtitleLabel.text = won
                    ? "运河古城三处要塞尽数稳固，日军濑谷支队攻势被彻底粉碎！"
                    : "日军突破运河防线，请调整掩体部署与战防炮站位后重整再战。";
            }
            int sec = Mathf.FloorToInt(sim.MatchElapsedSeconds);
            if (_endDurationLabel != null) _endDurationLabel.text = $"战斗用时：{sec / 60:00}:{sec % 60:00}";
            if (_endKillsLabel != null) _endKillsLabel.text = $"击溃日军编制：{sim.NationalistKills}";
            if (_endLossesLabel != null) _endLossesLabel.text = $"国军阵亡编制：{sim.NationalistLosses}";
            if (_endTicketsLabel != null) _endTicketsLabel.text = $"最终点数：国军 {Mathf.CeilToInt(sim.NationalistTickets)} : 日军 {Mathf.CeilToInt(sim.ImperialTickets)}";
        }
    }
}
