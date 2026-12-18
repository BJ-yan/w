using System;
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
    /// 双单位数值对测与模型检视场 UI Toolkit 界面：
    /// - 顶部条：相机俯仰/旋转操作提示、快捷特写机位、变速/暂停、折叠面板、返回台儿庄主战场；
    /// - 左右双面板：自由选择任意两个 1938 单位、切换掩体（无/轻/重）、实时增减 9 项核心数值；
    /// - 底部控制与遥测栏：距离调节、仅生成看模型 / 开始对抗 / 复制数值快照、实时 TTK/血量/存活/压制/DPS。
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class UnitTestArenaHud : MonoBehaviour
    {
        private UIDocument _uiDoc;
        private UnitTestArenaController _arena;
        private Font _osFont;
        private FontAsset _cjkFont;

        private readonly List<UnitArchetype> _allUnits = new List<UnitArchetype>();
        private int _indexA;
        private int _indexB;

        private VisualElement _leftPanel;
        private VisualElement _rightPanel;
        private bool _panelsVisible = true;

        private Label _unitALabel;
        private Label _unitAWeapon;
        private Label _unitBLabel;
        private Label _unitBWeapon;
        private Button _coverABtn;
        private Button _coverBBtn;
        private Label _distLabel;
        private Label _telemetrySummary;
        private Label _telemetryA;
        private Label _telemetryB;
        private Button _pauseBtn;
        private Label _toastLabel;

        private readonly List<Action> _statRefreshers = new List<Action>();
        private float _toastTimer;

        private void Awake()
        {
            _uiDoc = GetComponent<UIDocument>();
            _arena = FindAnyObjectByType<UnitTestArenaController>();
            _allUnits.Clear();
            foreach (var u in TaierzhuangRoster.GetAll())
            {
                _allUnits.Add(u);
            }
            _indexA = FindArchetypeIndex(TaierzhuangRoster.RocRifleSquad, 0);
            _indexB = FindArchetypeIndex(TaierzhuangRoster.IjaRifleSquad, Mathf.Min(1, _allUnits.Count - 1));
        }

        private void OnEnable()
        {
            if (_uiDoc == null) _uiDoc = GetComponent<UIDocument>();
            if (_arena == null) _arena = FindAnyObjectByType<UnitTestArenaController>();
            if (_uiDoc == null || _uiDoc.rootVisualElement == null) return;

            BuildUi(_uiDoc.rootVisualElement);
            RefreshAllPanels();
        }

        private void Start()
        {
            if (_arena == null) _arena = FindAnyObjectByType<UnitTestArenaController>();
            RefreshAllPanels();
        }

        private void OnDestroy()
        {
            if (_cjkFont != null) Destroy(_cjkFont);
            if (_osFont != null) Destroy(_osFont);
        }

        private int FindArchetypeIndex(string id, int fallback)
        {
            for (int i = 0; i < _allUnits.Count; i++)
            {
                if (_allUnits[i].Id == id) return i;
            }
            return fallback;
        }

        private void ApplyDynamicCjkFont(VisualElement root)
        {
            string[] preferred = { "Hiragino Sans GB", "Heiti SC", "PingFang SC", "STHeiti", "Microsoft YaHei", "Noto Sans CJK SC" };
            _osFont = Font.CreateDynamicFontFromOSFont(preferred, 18);
            if (_osFont == null) return;
            _cjkFont = FontAsset.CreateFontAsset(_osFont);
            if (_cjkFont != null)
            {
                _cjkFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                _cjkFont.isMultiAtlasTexturesEnabled = true;
                root.style.unityFontDefinition = FontDefinition.FromSDFFont(_cjkFont);
            }
        }

        private void BuildUi(VisualElement root)
        {
            root.Clear();
            _statRefreshers.Clear();
            ApplyDynamicCjkFont(root);

            root.style.flexGrow = 1;
            root.style.justifyContent = Justify.SpaceBetween;
            root.pickingMode = PickingMode.Ignore;

            // ==================== 顶部工具栏 ====================
            var topBar = MakeRow(padding: 8, bg: new Color(0.09f, 0.10f, 0.11f, 0.86f));
            topBar.style.alignItems = Align.Center;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.borderBottomWidth = 1;
            topBar.style.borderBottomColor = new Color(0.55f, 0.49f, 0.36f, 0.45f);

            var titleGroup = MakeRow(0, Color.clear);
            titleGroup.style.alignItems = Align.Center;
            var title = MakeLabel("台儿庄 1938 · 双单位数值对测与模型检视场", 17, new Color(0.94f, 0.86f, 0.68f), FontStyle.Bold);
            title.style.marginRight = 14;
            var hint = MakeLabel("中键 / Alt+左键拖: 旋转+俯仰角 | Z/C: 俯仰 | 滚轮: 贴近缩放 | Home: 重置", 12, new Color(0.75f, 0.77f, 0.78f));
            titleGroup.Add(title);
            titleGroup.Add(hint);

            var camGroup = MakeRow(0, Color.clear);
            camGroup.style.alignItems = Align.Center;
            camGroup.Add(MakeBtn("全景", () => _arena?.FocusOverview(), new Color(0.24f, 0.27f, 0.30f)));
            camGroup.Add(MakeBtn("低角平视", () => _arena?.FocusLowAngle(), new Color(0.24f, 0.27f, 0.30f)));
            camGroup.Add(MakeBtn("特写 A", () => _arena?.FocusUnitA(), new Color(0.20f, 0.34f, 0.26f)));
            camGroup.Add(MakeBtn("特写 B", () => _arena?.FocusUnitB(), new Color(0.42f, 0.23f, 0.20f)));
            camGroup.Add(MakeBtn("0.5x", () => { _arena?.SetTimeScale(0.5f); ShowToast("倍速 0.5x"); }, new Color(0.22f, 0.24f, 0.26f)));
            camGroup.Add(MakeBtn("1x", () => { _arena?.SetTimeScale(1f); ShowToast("倍速 1x"); }, new Color(0.22f, 0.24f, 0.26f)));
            camGroup.Add(MakeBtn("2x", () => { _arena?.SetTimeScale(2f); ShowToast("倍速 2x"); }, new Color(0.22f, 0.24f, 0.26f)));
            camGroup.Add(MakeBtn("4x", () => { _arena?.SetTimeScale(4f); ShowToast("倍速 4x"); }, new Color(0.22f, 0.24f, 0.26f)));
            _pauseBtn = MakeBtn("暂停", () => { _arena?.TogglePause(); RefreshPauseButton(); }, new Color(0.36f, 0.30f, 0.18f));
            camGroup.Add(_pauseBtn);
            camGroup.Add(MakeBtn("显隐调参", ToggleSidePanels, new Color(0.28f, 0.28f, 0.32f)));
            camGroup.Add(MakeBtn("返回主战场", () => _arena?.ReturnToMainBattle(), new Color(0.48f, 0.22f, 0.18f)));

            topBar.Add(titleGroup);
            topBar.Add(camGroup);
            root.Add(topBar);

            // ==================== 中部左右调参面板（中间完全透明留空看3D战场！） ====================
            var midRow = new VisualElement();
            midRow.style.flexDirection = FlexDirection.Row;
            midRow.style.justifyContent = Justify.SpaceBetween;
            midRow.style.flexGrow = 1;
            midRow.style.paddingLeft = 10;
            midRow.style.paddingRight = 10;
            midRow.style.paddingTop = 8;
            midRow.style.paddingBottom = 8;
            midRow.pickingMode = PickingMode.Ignore;

            _leftPanel = BuildSideUnitPanel(isSideA: true);
            _rightPanel = BuildSideUnitPanel(isSideA: false);
            midRow.Add(_leftPanel);
            midRow.Add(_rightPanel);
            root.Add(midRow);

            // ==================== 底部控制与实时战斗遥测栏 ====================
            var bottomBar = new VisualElement();
            bottomBar.style.backgroundColor = new Color(0.09f, 0.10f, 0.11f, 0.88f);
            bottomBar.style.paddingLeft = 14;
            bottomBar.style.paddingRight = 14;
            bottomBar.style.paddingTop = 8;
            bottomBar.style.paddingBottom = 8;
            bottomBar.style.borderTopWidth = 1;
            bottomBar.style.borderTopColor = new Color(0.55f, 0.49f, 0.36f, 0.45f);

            var actionRow = MakeRow(0, Color.clear);
            actionRow.style.alignItems = Align.Center;
            actionRow.style.justifyContent = Justify.SpaceBetween;

            var distGroup = MakeRow(0, Color.clear);
            distGroup.style.alignItems = Align.Center;
            _distLabel = MakeLabel("交战距离: 16.0m", 13, new Color(0.92f, 0.87f, 0.72f), FontStyle.Bold);
            _distLabel.style.width = 130;
            var distSlider = new Slider(6f, 38f) { value = _arena != null ? _arena.EngagementDistance : 16f };
            distSlider.style.width = 170;
            distSlider.RegisterValueChangedCallback(evt =>
            {
                float d = Mathf.Round(evt.newValue);
                _distLabel.text = $"交战距离: {d:F0}m";
                _arena?.SetDistance(d);
            });
            distGroup.Add(_distLabel);
            distGroup.Add(distSlider);

            var btnGroup = MakeRow(0, Color.clear);
            btnGroup.style.alignItems = Align.Center;
            btnGroup.Add(MakeBtn("仅生成检视（站姿看模型）", () => { _arena?.SpawnPair(false); ShowToast("已重置站姿模型"); }, new Color(0.24f, 0.34f, 0.42f)));
            btnGroup.Add(MakeBtn("开始对抗（Spawn & Fight）", () => { _arena?.SpawnPair(true); ShowToast("双方开始交火对测！"); }, new Color(0.24f, 0.48f, 0.28f)));
            btnGroup.Add(MakeBtn("复制双边数值快照", () => { _arena?.BuildStatsExportSummary(); ShowToast("已复制数值参数到剪贴板并输出 Console"); }, new Color(0.42f, 0.34f, 0.20f)));

            _toastLabel = MakeLabel("", 12, new Color(0.98f, 0.84f, 0.42f));
            actionRow.Add(distGroup);
            actionRow.Add(btnGroup);
            actionRow.Add(_toastLabel);

            var teleRow = MakeRow(0, Color.clear);
            teleRow.style.justifyContent = Justify.SpaceBetween;
            teleRow.style.marginTop = 5;
            _telemetryA = MakeLabel("A方: --", 13, new Color(0.62f, 0.88f, 0.68f));
            _telemetrySummary = MakeLabel("待命", 13, new Color(0.96f, 0.88f, 0.66f), FontStyle.Bold);
            _telemetryB = MakeLabel("B方: --", 13, new Color(0.95f, 0.66f, 0.58f));
            teleRow.Add(_telemetryA);
            teleRow.Add(_telemetrySummary);
            teleRow.Add(_telemetryB);

            bottomBar.Add(actionRow);
            bottomBar.Add(teleRow);
            root.Add(bottomBar);
        }

        private VisualElement BuildSideUnitPanel(bool isSideA)
        {
            var panel = new VisualElement();
            panel.style.width = 305;
            panel.style.maxHeight = 520;
            panel.style.backgroundColor = new Color(0.08f, 0.09f, 0.10f, 0.82f);
            panel.style.paddingLeft = 10;
            panel.style.paddingRight = 10;
            panel.style.paddingTop = 8;
            panel.style.paddingBottom = 8;
            panel.style.borderTopLeftRadius = 6;
            panel.style.borderTopRightRadius = 6;
            panel.style.borderBottomLeftRadius = 6;
            panel.style.borderBottomRightRadius = 6;
            panel.style.borderLeftWidth = isSideA ? 3 : 1;
            panel.style.borderRightWidth = isSideA ? 1 : 3;
            panel.style.borderLeftColor = isSideA ? new Color(0.32f, 0.68f, 0.42f) : new Color(0.35f, 0.35f, 0.35f, 0.4f);
            panel.style.borderRightColor = isSideA ? new Color(0.35f, 0.35f, 0.35f, 0.4f) : new Color(0.78f, 0.32f, 0.28f);

            var header = MakeLabel(isSideA ? "A 方测试单位（左翼）" : "B 方测试单位（右翼）", 14,
                isSideA ? new Color(0.64f, 0.90f, 0.70f) : new Color(0.96f, 0.68f, 0.60f), FontStyle.Bold);
            panel.Add(header);

            // 单位切换器（上一兵种 / 名称 / 下一兵种）
            var selRow = MakeRow(0, Color.clear);
            selRow.style.alignItems = Align.Center;
            selRow.style.justifyContent = Justify.SpaceBetween;
            selRow.style.marginTop = 5;
            selRow.Add(MakeBtn("◀", () => CycleUnit(isSideA, -1), new Color(0.24f, 0.26f, 0.29f)));
            var nameLbl = MakeLabel("--", 14, Color.white, FontStyle.Bold);
            nameLbl.style.flexGrow = 1;
            nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            selRow.Add(nameLbl);
            selRow.Add(MakeBtn("▶", () => CycleUnit(isSideA, 1), new Color(0.24f, 0.26f, 0.29f)));
            panel.Add(selRow);

            var weaponLbl = MakeLabel("--", 11, new Color(0.76f, 0.77f, 0.74f));
            weaponLbl.style.whiteSpace = WhiteSpace.Normal;
            weaponLbl.style.marginTop = 3;
            weaponLbl.style.marginBottom = 6;
            panel.Add(weaponLbl);

            if (isSideA) { _unitALabel = nameLbl; _unitAWeapon = weaponLbl; }
            else { _unitBLabel = nameLbl; _unitBWeapon = weaponLbl; }

            // 掩体切换 + 恢复默认按钮
            var utilRow = MakeRow(0, Color.clear);
            utilRow.style.justifyContent = Justify.SpaceBetween;
            utilRow.style.marginBottom = 6;
            var covBtn = MakeBtn("掩体: 无", () => CycleCover(isSideA), new Color(0.26f, 0.31f, 0.36f));
            if (isSideA) _coverABtn = covBtn; else _coverBBtn = covBtn;
            utilRow.Add(covBtn);
            utilRow.Add(MakeBtn("恢复默认数值", () =>
            {
                if (isSideA) _arena?.ResetStatsA();
                else _arena?.ResetStatsB();
                RefreshAllPanels();
                ShowToast(isSideA ? "A方已恢复史料默认数值" : "B方已恢复史料默认数值");
            }, new Color(0.34f, 0.28f, 0.20f)));
            panel.Add(utilRow);

            // 9 项核心可调数值行
            Func<UnitArchetype> getStats = () => isSideA ? _arena?.StatsA : _arena?.StatsB;
            AddStatStepper(panel, "血量 MaxHP", getStats, a => a.MaxHealth, (a, v) => a.MaxHealth = Mathf.Clamp(v, 20f, 1500f), 20f, "F0");
            AddStatStepper(panel, "编制人数", getStats, a => a.SquadSize, (a, v) => a.SquadSize = Mathf.Clamp(Mathf.RoundToInt(v), 1, 12), 1f, "F0");
            AddStatStepper(panel, "单发伤害", getStats, a => a.DamagePerShot, (a, v) => a.DamagePerShot = Mathf.Clamp(v, 1f, 300f), 2f, "F1");
            AddStatStepper(panel, "射速间隔(s)", getStats, a => a.FireInterval, (a, v) => a.FireInterval = Mathf.Clamp(v, 0.15f, 8f), 0.10f, "F2");
            AddStatStepper(panel, "射程(m)", getStats, a => a.AttackRange, (a, v) => a.AttackRange = Mathf.Clamp(v, 5f, 60f), 2f, "F0");
            AddStatStepper(panel, "单发压制", getStats, a => a.SuppressionPerShot, (a, v) => a.SuppressionPerShot = Mathf.Clamp(v, 0f, 1f), 0.03f, "F2");
            AddStatStepper(panel, "穿甲(mm)", getStats, a => a.ArmorPenetrationMm, (a, v) => a.ArmorPenetrationMm = Mathf.Clamp(v, 0f, 120f), 4f, "F0");
            AddStatStepper(panel, "正面装甲(mm)", getStats, a => a.FrontArmorMm, (a, v) => a.FrontArmorMm = Mathf.Clamp(v, 0f, 120f), 2f, "F0");
            AddStatStepper(panel, "移速(m/s)", getStats, a => a.MoveSpeed, (a, v) => a.MoveSpeed = Mathf.Clamp(v, 1f, 12f), 0.4f, "F1");

            return panel;
        }

        private void AddStatStepper(
            VisualElement parent, string label, Func<UnitArchetype> getter,
            Func<UnitArchetype, float> read, Action<UnitArchetype, float> write, float step, string fmt)
        {
            var row = MakeRow(0, Color.clear);
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginTop = 2;

            var nameLbl = MakeLabel(label, 12, new Color(0.84f, 0.85f, 0.84f));
            nameLbl.style.width = 112;

            var valLbl = MakeLabel("--", 12, new Color(0.98f, 0.90f, 0.66f), FontStyle.Bold);
            valLbl.style.width = 58;
            valLbl.style.unityTextAlign = TextAnchor.MiddleCenter;

            void Refresh()
            {
                var s = getter();
                valLbl.text = s != null ? read(s).ToString(fmt) : "--";
            }

            var btnMinus = MakeBtn("-", () =>
            {
                var s = getter();
                if (s == null) return;
                write(s, read(s) - step);
                Refresh();
            }, new Color(0.24f, 0.25f, 0.28f));
            btnMinus.style.width = 28;

            var btnPlus = MakeBtn("+", () =>
            {
                var s = getter();
                if (s == null) return;
                write(s, read(s) + step);
                Refresh();
            }, new Color(0.24f, 0.25f, 0.28f));
            btnPlus.style.width = 28;

            row.Add(nameLbl);
            row.Add(btnMinus);
            row.Add(valLbl);
            row.Add(btnPlus);
            parent.Add(row);
            _statRefreshers.Add(Refresh);
        }

        private void CycleUnit(bool isSideA, int delta)
        {
            if (_allUnits.Count == 0 || _arena == null) return;
            if (isSideA)
            {
                _indexA = (_indexA + delta + _allUnits.Count) % _allUnits.Count;
                _arena.SelectUnitA(_allUnits[_indexA].Id);
            }
            else
            {
                _indexB = (_indexB + delta + _allUnits.Count) % _allUnits.Count;
                _arena.SelectUnitB(_allUnits[_indexB].Id);
            }
            RefreshAllPanels();
        }

        private void CycleCover(bool isSideA)
        {
            if (_arena == null) return;
            CoverLevel cur = isSideA ? _arena.CoverLevelA : _arena.CoverLevelB;
            CoverLevel next = cur == CoverLevel.None ? CoverLevel.Light : (cur == CoverLevel.Light ? CoverLevel.Heavy : CoverLevel.None);
            if (isSideA) _arena.SetCoverA(next);
            else _arena.SetCoverB(next);
            RefreshAllPanels();
        }

        private void ToggleSidePanels()
        {
            _panelsVisible = !_panelsVisible;
            if (_leftPanel != null) _leftPanel.style.display = _panelsVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_rightPanel != null) _rightPanel.style.display = _panelsVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshAllPanels()
        {
            if (_arena == null) return;
            if (_unitALabel != null && _arena.StatsA != null) _unitALabel.text = _arena.StatsA.DisplayName;
            if (_unitAWeapon != null && _arena.StatsA != null) _unitAWeapon.text = _arena.StatsA.WeaponSummary;
            if (_unitBLabel != null && _arena.StatsB != null) _unitBLabel.text = _arena.StatsB.DisplayName;
            if (_unitBWeapon != null && _arena.StatsB != null) _unitBWeapon.text = _arena.StatsB.WeaponSummary;
            if (_coverABtn != null) _coverABtn.text = $"掩体: {FormatCover(_arena.CoverLevelA)}";
            if (_coverBBtn != null) _coverBBtn.text = $"掩体: {FormatCover(_arena.CoverLevelB)}";
            if (_distLabel != null) _distLabel.text = $"交战距离: {_arena.EngagementDistance:F0}m";
            RefreshPauseButton();
            for (int i = 0; i < _statRefreshers.Count; i++) _statRefreshers[i]();
        }

        private void RefreshPauseButton()
        {
            if (_pauseBtn != null && _arena != null)
            {
                _pauseBtn.text = _arena.IsPaused ? "继续" : "暂停";
            }
        }

        private void ShowToast(string msg)
        {
            if (_toastLabel != null) _toastLabel.text = msg;
            _toastTimer = 3.2f;
        }

        private static string FormatCover(CoverLevel c)
        {
            return c == CoverLevel.Heavy ? "重掩体(沙袋)" : (c == CoverLevel.Light ? "轻掩体(木箱)" : "无掩体");
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastLabel != null) _toastLabel.text = "";
            }

            if (_arena == null || _arena.UnitA == null || _arena.UnitB == null) return;
            if (_unitALabel != null && _arena.StatsA != null && _unitALabel.text != _arena.StatsA.DisplayName)
            {
                RefreshAllPanels();
            }
            if (_coverABtn != null) _coverABtn.text = $"掩体: {FormatCover(_arena.CoverLevelA)}";
            if (_coverBBtn != null) _coverBBtn.text = $"掩体: {FormatCover(_arena.CoverLevelB)}";
            var a = _arena.UnitA;
            var b = _arena.UnitB;
            float elapsed = Mathf.Max(0.1f, _arena.DuelElapsed);
            float dpsA = _arena.DuelElapsed > 0.1f ? _arena.DamageDealtA / elapsed : 0f;
            float dpsB = _arena.DuelElapsed > 0.1f ? _arena.DamageDealtB / elapsed : 0f;

            if (_telemetryA != null)
            {
                _telemetryA.text = $"A方 兵力:{a.AliveMembers}/{a.Archetype.SquadSize} | 血:{a.Health:F0}/{a.Archetype.MaxHealth:F0} | 压制:{a.Suppression * 100f:F0}% | 输出:{_arena.DamageDealtA:F0} ({dpsA:F1} DPS)";
            }
            if (_telemetryB != null)
            {
                _telemetryB.text = $"B方 兵力:{b.AliveMembers}/{b.Archetype.SquadSize} | 血:{b.Health:F0}/{b.Archetype.MaxHealth:F0} | 压制:{b.Suppression * 100f:F0}% | 输出:{_arena.DamageDealtB:F0} ({dpsB:F1} DPS)";
            }
            if (_telemetrySummary != null)
            {
                _telemetrySummary.text = $"耗时 {_arena.DuelElapsed:F1}s · {_arena.WinnerSummary}";
            }
        }

        private static VisualElement MakeRow(int padding, Color bg)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.paddingLeft = padding;
            e.style.paddingRight = padding;
            e.style.paddingTop = padding;
            e.style.paddingBottom = padding;
            e.style.backgroundColor = bg;
            return e;
        }

        private static Label MakeLabel(string text, int fontSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var l = new Label(text);
            l.style.fontSize = fontSize;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = style;
            return l;
        }

        private static Button MakeBtn(string text, Action onClick, Color bg)
        {
            var b = new Button(onClick) { text = text };
            b.style.fontSize = 12;
            b.style.color = Color.white;
            b.style.backgroundColor = bg;
            b.style.paddingLeft = 8;
            b.style.paddingRight = 8;
            b.style.paddingTop = 4;
            b.style.paddingBottom = 4;
            b.style.marginLeft = 3;
            b.style.marginRight = 3;
            b.style.borderTopLeftRadius = 4;
            b.style.borderTopRightRadius = 4;
            b.style.borderBottomLeftRadius = 4;
            b.style.borderBottomRightRadius = 4;
            b.style.borderTopWidth = 1;
            b.style.borderBottomWidth = 1;
            b.style.borderLeftWidth = 1;
            b.style.borderRightWidth = 1;
            b.style.borderTopColor = new Color(1f, 1f, 1f, 0.16f);
            b.style.borderBottomColor = new Color(0f, 0f, 0f, 0.35f);
            b.style.borderLeftColor = new Color(1f, 1f, 1f, 0.12f);
            b.style.borderRightColor = new Color(1f, 1f, 1f, 0.12f);
            return b;
        }
    }
}
