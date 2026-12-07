using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using StockerGen.Core;
using StockerGen.Core.Input;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;
using StockerGen.Core.Output;
using StockerGen.Core.Validation;

namespace StockerGen.UI
{
    /// <summary>
    /// 스토커 조건 입력 화면.
    ///   탭 1 기본 치수: 상위 변수 + 평면 미리보기
    ///   탭 2 셀 배치: 랙 정면도 형태의 표. 코드를 고르고 칸을 클릭/드래그하면 칠해진다
    ///   탭 3 외장: 측면 개구부 표 + 끝면 도어/상부 커버
    ///   탭 4 실행 설정: 템플릿/결과 폴더
    /// 아래쪽에 검증 결과가 실시간으로 나온다. 오류가 없어야 "NX 생성"이 켜진다.
    /// </summary>
    public class frm_main : Form
    {
        private readonly bool _nxMode;
        private readonly string _settingsPath;
        private StockerConfig _cfg;
        private bool _loading;

        public StockerConfig Config => _cfg;
        public RunOptions Options { get; }

        private readonly Timer _revalidateTimer = new Timer { Interval = 300 };

        // 기본 치수 탭
        private readonly Dictionary<string, NumericUpDown> _num = new Dictionary<string, NumericUpDown>(StringComparer.OrdinalIgnoreCase);
        private ComboBox _rackSides;
        private TextBox _portType;
        private uc_profile _profilePanel;
        private uc_plan_view _preview;

        // 셀 배치 탭
        private DataGridView _cellGrid;
        private RadioButton _sideL, _sideR;
        private CellCode _paint = CellCode.S;
        private readonly Dictionary<CellCode, RadioButton> _paintButtons = new Dictionary<CellCode, RadioButton>();
        private Label _cellCounts, _cellHelp;
        private RadioButton _modePaint, _modeOffset;
        private GroupBox _paintBox, _offsetBox;
        private NumericUpDown _dx, _dz;
        private uc_rack_view _elevation;

        // 외장 탭
        private DataGridView _casingGrid;
        private readonly BindingList<CasingRow> _casingRows = new BindingList<CasingRow>();
        private CheckBox _doorL, _doorR, _topCover;
        private readonly Dictionary<string, CheckBox> _bool = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
        private uc_face_view _facePreview;
        /// <summary>치수 입력 → 그 입력을 켜고 끄는 체크박스 이름</summary>
        private readonly Dictionary<string, string> _numEnabledBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 실행 설정 탭
        private TextBox _templateDir, _outputDir, _jobName;
        private ComboBox _refSet;
        private CheckBox _csys;
        private Label _templateStatus;

        // 하단
        private ListBox _messages;
        private Label _status;
        private Button _btnGenerate;

        private class FieldSpec
        {
            public string Field, Label, Unit;
            public decimal Min, Max, Inc;
            public int Decimals;
        }

        private static readonly FieldSpec[] NumFields =
        {
            new FieldSpec { Field = "N_COL", Label = "열 수", Unit = "개", Min = 1, Max = 200, Inc = 1 },
            new FieldSpec { Field = "N_TIER", Label = "단 수", Unit = "개", Min = 1, Max = 50, Inc = 1 },
            new FieldSpec { Field = "P_COL", Label = "열 피치", Unit = "mm", Min = 50, Max = 5000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "P_TIER", Label = "단 피치", Unit = "mm", Min = 50, Max = 5000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "W_AISLE", Label = "크레인 통로 폭", Unit = "mm", Min = 100, Max = 10000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "D_RACK", Label = "랙 깊이", Unit = "mm", Min = 50, Max = 5000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "H_BASE", Label = "1단 바닥 높이", Unit = "mm", Min = 0, Max = 10000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "H_TOP", Label = "최상단 위 여유", Unit = "mm", Min = 0, Max = 10000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "L_END_L", Label = "좌측 끝 구간 (크레인 정지)", Unit = "mm", Min = 0, Max = 20000, Inc = 50, Decimals = 1 },
            new FieldSpec { Field = "L_END_R", Label = "우측 끝 구간", Unit = "mm", Min = 0, Max = 20000, Inc = 50, Decimals = 1 },
            new FieldSpec { Field = "OPEN_MARGIN", Label = "개구부 테두리 여유", Unit = "mm", Min = 0, Max = 500, Inc = 5, Decimals = 1 },
            new FieldSpec { Field = "MIN_COVER_PIECE", Label = "커버 최소 조각 길이", Unit = "mm", Min = 0, Max = 1000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "MIN_P_COL", Label = "최소 열 피치 (0 = 검사 안 함)", Unit = "mm", Min = 0, Max = 5000, Inc = 10, Decimals = 1 },
            new FieldSpec { Field = "MIN_P_TIER", Label = "최소 단 피치 (0 = 검사 안 함)", Unit = "mm", Min = 0, Max = 5000, Inc = 10, Decimals = 1 },
        };

        public frm_main(bool nxMode, StockerConfig initial, RunOptions options, string settingsPath)
        {
            _loading = true; // 컨트롤 생성 중 ValueChanged 등이 처리되지 않도록
            _nxMode = nxMode;
            _settingsPath = settingsPath;
            _cfg = initial ?? StockerConfig.make_default();
            _cfg.set_cell_map_size();
            Options = options?.make_clone() ?? new RunOptions();

            Text = nxMode ? "StockerGen - 스토커 생성 (NX)" : "StockerGen - 조건표 편집";
            Font = new Font("맑은 고딕", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1200, 880);
            MinimumSize = new Size(900, 640);

            make_screen();
            load_controls();

            _revalidateTimer.Tick += (s, e) => { _revalidateTimer.Stop(); chk_all(); };
            FormClosing += (s, e) => save_options();
        }

        /// <summary>마지막 조건표 폴더를 읽는다. 없거나 오류면 기본값과 안내 문구를 돌려준다.</summary>
        public static StockerConfig load_initial_config(RunOptions options, out string note)
        {
            note = null;
            if (!string.IsNullOrWhiteSpace(options?.LastInputDir) && Directory.Exists(options.LastInputDir))
            {
                try
                {
                    var cfg = ConfigLoader.load_config(options.LastInputDir);
                    cfg.set_cell_map_size();
                    return cfg;
                }
                catch (Exception ex)
                {
                    note = $"마지막 조건표를 읽지 못해 기본값으로 시작합니다.\n{options.LastInputDir}\n\n{ex.Message}";
                }
            }
            return StockerConfig.make_default();
        }

        // ==================================================================
        // 화면 구성
        // ==================================================================

        private void make_screen()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(root);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(make_basic_tab());
            tabs.TabPages.Add(make_profile_tab());
            tabs.TabPages.Add(make_cell_tab());
            tabs.TabPages.Add(make_casing_tab());
            tabs.TabPages.Add(make_run_tab());
            root.Controls.Add(tabs, 0, 0);

            var msgBox = new GroupBox { Text = "검증 결과", Dock = DockStyle.Fill };
            _messages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
            msgBox.Controls.Add(_messages);
            root.Controls.Add(msgBox, 0, 1);

            root.Controls.Add(make_button_bar(), 0, 2);
        }

        private TabPage make_basic_tab()
        {
            var page = new TabPage("1. 기본 치수");
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            page.Controls.Add(split);
            // 크기가 정해지기 전에 SplitterDistance를 넣으면 예외가 나므로 Load 이후에 지정
            Load += (s, e) => { try { split.SplitterDistance = 420; } catch (InvalidOperationException) { } };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, AutoScroll = true, Padding = new Padding(4)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            split.Panel1.Controls.Add(grid);

            void add_row(string label, Control input, string unit)
            {
                int r = grid.RowCount++;
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                grid.Controls.Add(new Label { Text = label, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, r);
                input.Dock = DockStyle.Fill;
                grid.Controls.Add(input, 1, r);
                grid.Controls.Add(new Label { Text = unit, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, r);
            }

            _rackSides = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            _rackSides.Items.AddRange(new object[] { "LR", "L", "R" });
            _rackSides.SelectedIndexChanged += (s, e) => on_global_changed();
            add_row("랙 배치 (LR = 양쪽)", _rackSides, "");

            foreach (var f in NumFields)
            {
                var nud = new NumericUpDown
                {
                    Minimum = f.Min, Maximum = f.Max, Increment = f.Inc, DecimalPlaces = f.Decimals,
                    ThousandsSeparator = true
                };
                nud.ValueChanged += (s, e) => on_global_changed();
                _num[f.Field] = nud;
                add_row(f.Label, nud, f.Unit);
            }


            _portType = new TextBox();
            _portType.TextChanged += (s, e) => on_global_changed();
            add_row("입출고 포트 유형", _portType, "");
            grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 남는 공간은 마지막 빈 행이 차지

            _preview = new uc_plan_view { Dock = DockStyle.Fill, Config = _cfg };
            var previewBox = new GroupBox { Text = "평면 미리보기 (위에서 본 모습)", Dock = DockStyle.Fill };
            previewBox.Controls.Add(_preview);
            split.Panel2.Controls.Add(previewBox);

            return page;
        }

        private TabPage make_profile_tab()
        {
            var page = new TabPage("2. 프로파일");
            _profilePanel = new uc_profile { TemplateDir = () => _templateDir?.Text.Trim() };
            _profilePanel.Changed += (s, e) =>
            {
                if (_loading) return;
                _profilePanel.save_to(_cfg);
                _cfg.refresh_profiles();
                _preview.Invalidate();
                set_check_timer();
            };
            page.Controls.Add(_profilePanel);
            return page;
        }

        private TabPage make_cell_tab()
        {
            var page = new TabPage("3. 셀 배치");

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 136, Padding = new Padding(4), WrapContents = true };

            var sideBox = new GroupBox { Text = "랙", Width = 140, Height = 60 };
            _sideL = new RadioButton { Text = "L랙", Left = 10, Top = 22, Width = 55, Checked = true };
            _sideR = new RadioButton { Text = "R랙", Left = 70, Top = 22, Width = 55 };
            _sideL.CheckedChanged += (s, e) => { if (_sideL.Checked) on_side_changed(); };
            _sideR.CheckedChanged += (s, e) => { if (_sideR.Checked) on_side_changed(); };
            sideBox.Controls.AddRange(new Control[] { _sideL, _sideR });
            top.Controls.Add(sideBox);

            var modeBox = new GroupBox { Text = "편집 모드", Width = 210, Height = 60 };
            _modePaint = new RadioButton { Text = "칠하기", Left = 10, Top = 22, Width = 80, Checked = true };
            _modeOffset = new RadioButton { Text = "오프셋 편집", Left = 95, Top = 22, Width = 105 };
            _modePaint.CheckedChanged += (s, e) => on_mode_changed();
            modeBox.Controls.AddRange(new Control[] { _modePaint, _modeOffset });
            top.Controls.Add(modeBox);

            _paintBox = new GroupBox { Text = "칠할 셀 종류 (단축키 S / P / I / E)", Width = 420, Height = 60 };
            int x = 10;
            foreach (CellCode code in Enum.GetValues(typeof(CellCode)))
            {
                var rb = new RadioButton
                {
                    Text = $"{code} {Palette.get_name(code)}", Left = x, Top = 22, Width = 95,
                    Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = Palette.get_color(code), FlatStyle = FlatStyle.Flat, Checked = code == CellCode.S
                };
                var c = code;
                rb.CheckedChanged += (s, e) => { if (rb.Checked) _paint = c; };
                _paintButtons[code] = rb;
                _paintBox.Controls.Add(rb);
                x += 100;
            }
            top.Controls.Add(_paintBox);

            var resetBtn = new Button { Text = "이 랙 전체 보관(S)으로", Width = 160, Height = 30, Margin = new Padding(8, 24, 4, 4) };
            resetBtn.Click += (s, e) => { set_side_cells(CellCode.S); };
            top.Controls.Add(resetBtn);

            // 오프셋 편집
            _offsetBox = new GroupBox { Text = "셀 오프셋 (mm) - 격자 위치에서 옮길 거리", Width = 760, Height = 60, Enabled = false };
            var lx = new Label { Text = "ΔX (열 번호 커지는 쪽 +)", Left = 10, Top = 26, Width = 150 };
            _dx = new NumericUpDown { Left = 160, Top = 22, Width = 90, Minimum = -5000, Maximum = 5000, DecimalPlaces = 1, Increment = 10 };
            var lz = new Label { Text = "ΔZ (위 +)", Left = 262, Top = 26, Width = 62 };
            _dz = new NumericUpDown { Left = 324, Top = 22, Width = 90, Minimum = -5000, Maximum = 5000, DecimalPlaces = 1, Increment = 10 };
            var apply = new Button { Text = "선택 칸에 적용", Left = 426, Top = 20, Width = 115, Height = 28 };
            var clear = new Button { Text = "오프셋 해제", Left = 546, Top = 20, Width = 95, Height = 28 };
            var half = new Button { Text = "ΔZ = 반 단", Left = 646, Top = 20, Width = 100, Height = 28 };
            apply.Click += (s, e) => set_offset_to_selection((double)_dx.Value, (double)_dz.Value);
            clear.Click += (s, e) => set_offset_to_selection(0, 0);
            half.Click += (s, e) => _dz.Value = get_clamped(_dz, (decimal)(_cfg.Global.P_TIER / 2));
            _offsetBox.Controls.AddRange(new Control[] { lx, _dx, lz, _dz, apply, clear, half });
            top.Controls.Add(_offsetBox);

            _cellHelp = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Color.DimGray };

            _cellGrid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, AllowUserToResizeColumns = false, AllowUserToOrderColumns = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true, ShowCellToolTips = true,
                RowHeadersWidth = 64, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.None
            };
            _cellGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _cellGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(70, 110, 180);
            _cellGrid.RowTemplate.Height = 28;
            // 칸 위에서 버튼을 뗄 때만 칠한다 (빈 공간 클릭으로 자동 선택된 칸이 칠해지는 것 방지)
            _cellGrid.MouseUp += (s, e) =>
            {
                if (IsPaintMode && e.Button == MouseButtons.Left && _cellGrid.HitTest(e.X, e.Y).Type == DataGridViewHitTestType.Cell)
                    set_selected_cells();
            };
            _cellGrid.VisibleChanged += (s, e) => _cellGrid.ClearSelection();
            _cellGrid.RowHeaderMouseClick += (s, e) => { if (IsPaintMode) set_row_cells(e.RowIndex); else select_row(e.RowIndex); };
            _cellGrid.ColumnHeaderMouseClick += (s, e) => { if (IsPaintMode) set_column_cells(e.ColumnIndex); else select_column(e.ColumnIndex); };
            _cellGrid.SelectionChanged += (s, e) => { if (!IsPaintMode) show_selected_offset(); };
            _cellGrid.KeyDown += on_cell_grid_key_down;

            _elevation = new uc_rack_view { Dock = DockStyle.Fill, Config = _cfg };

            // 왼쪽 = 표, 오른쪽 = 정면도. 표 폭은 열 수에 맞추되 정면도에 최소 320px을 남긴다
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
            split.Panel1.Controls.Add(_cellGrid);
            split.Panel2.Controls.Add(_elevation);
            Load += (s, e) =>
            {
                try
                {
                    int want = _cellGrid.RowHeadersWidth + 48 * _cfg.Global.N_COL + SystemInformation.VerticalScrollBarWidth + 4;
                    split.SplitterDistance = Math.Max(200, Math.Min(want, split.Width - 320));
                }
                catch (InvalidOperationException) { }
            };

            _cellCounts = new Label { Dock = DockStyle.Bottom, Height = 24, TextAlign = ContentAlignment.MiddleLeft };

            page.Controls.Add(split);
            page.Controls.Add(_cellCounts);
            page.Controls.Add(_cellHelp);
            page.Controls.Add(top);
            on_mode_changed();
            return page;
        }

        private TabPage make_casing_tab()
        {
            var page = new TabPage("4. 외장");

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(4) };
            _doorL = new CheckBox { Text = "좌측 끝면(END_L) 도어", AutoSize = true, Margin = new Padding(4, 10, 16, 4) };
            _doorR = new CheckBox { Text = "우측 끝면(END_R) 도어", AutoSize = true, Margin = new Padding(4, 10, 16, 4) };
            _topCover = new CheckBox { Text = "상부 커버", AutoSize = true, Margin = new Padding(4, 10, 16, 4) };
            foreach (var cb in new[] { _doorL, _doorR, _topCover })
            {
                cb.CheckedChanged += (s, e) => on_casing_changed();
                top.Controls.Add(cb);
            }


            var delBtn = new Button { Text = "선택 행 삭제", Width = 110, Height = 30, Margin = new Padding(4) };
            delBtn.Click += (s, e) =>
            {
                foreach (DataGridViewRow row in _casingGrid.SelectedRows)
                    if (!row.IsNewRow && row.DataBoundItem is CasingRow cr) _casingRows.Remove(cr);
            };
            top.Controls.Add(delBtn);

            // 면별 외장 설정: 왼쪽 = ① 붙박이장, 오른쪽 = ② 프레임 커버. 행 = L면 / R면 (/ 끝면)
            var band = new TableLayoutPanel { Dock = DockStyle.Top, Height = 118, ColumnCount = 2, Padding = new Padding(0) };
            band.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var cabBox = new GroupBox { Text = "① 여유 공간 붙박이장 (L·R면 공통, 먼저 배치, 좌 = 1열 쪽)", Dock = DockStyle.Fill };
            var cabGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 3 };
            cabGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            for (int i = 0; i < 4; i++) cabGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            cabBox.Controls.Add(cabGrid);
            string[] cabHead = { "", "좌 끝 구간", "우 끝 구간", "하부", "상부" };
            for (int c = 0; c < 5; c++)
                cabGrid.Controls.Add(new Label { Text = cabHead[c], AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 2, 3, 0) }, c, 0);
            // 붙박이장은 L면·R면 공통이라 한 줄만 둔다
            int row = 1;
            cabGrid.Controls.Add(new Label { Text = "L·R면", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 6, 3, 0) }, 0, row);
            int col = 1;
            foreach (var pos in new[] { "LEFT", "RIGHT", "BOTTOM", "TOP" })
            {
                var cb = new CheckBox { Text = "", AutoSize = true, Margin = new Padding(12, 4, 3, 0) };
                cb.CheckedChanged += (s, e) => on_global_changed();
                _bool[$"CAB_{pos}"] = cb;
                cabGrid.Controls.Add(cb, col++, row);
            }

            var coverBox = new GroupBox { Text = "② 프레임 커버 (붙박이장 사이 영역에 조립)", Dock = DockStyle.Fill };
            var coverGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 3 };
            coverGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            for (int i = 0; i < 4; i++) coverGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            coverBox.Controls.Add(coverGrid);

            Control make_cover_item(string boolField, string label, string numField, string numLabel, decimal max)
            {
                var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                var cb = new CheckBox { Text = label, AutoSize = true, Margin = new Padding(3, 5, 2, 0) };
                cb.CheckedChanged += (s, e) => on_global_changed();
                _bool[boolField] = cb;
                flow.Controls.Add(cb);
                if (numField != null)
                {
                    flow.Controls.Add(new Label { Text = numLabel, AutoSize = true, Margin = new Padding(0, 7, 1, 0) });
                    var nud = new NumericUpDown { Minimum = 0, Maximum = max, DecimalPlaces = 1, Increment = 5, Width = 64, Margin = new Padding(0, 2, 14, 0) };
                    nud.ValueChanged += (s, e) => on_global_changed();
                    cb.CheckedChanged += (s, e) => nud.Enabled = cb.Checked;
                    _num[numField] = nud;
                    _numEnabledBy[numField] = boolField;
                    flow.Controls.Add(nud);
                }
                return flow;
            }

            row = 0;
            foreach (var fc in new[] { "L", "R" })
            {
                coverGrid.Controls.Add(new Label { Text = fc + "면", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 7, 3, 0) }, 0, row);
                coverGrid.Controls.Add(make_cover_item($"COVER_COL_{fc}", "기둥 선", $"W_COVER_COL_{fc}", "폭", 1000), 1, row);
                coverGrid.Controls.Add(make_cover_item($"COVER_SKIRT_{fc}", "스커트", $"H_SKIRT_{fc}", "높이", 2000), 2, row);
                coverGrid.Controls.Add(make_cover_item($"COVER_TRIM_{fc}", "트림", $"H_TRIM_{fc}", "높이", 2000), 3, row);
                row++;
            }
            coverGrid.Controls.Add(new Label { Text = "끝면", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 7, 3, 0) }, 0, row);
            coverGrid.Controls.Add(make_cover_item("COVER_CORNER", "모서리 (공통)", null, null, 0), 1, row);
            coverGrid.Controls.Add(make_cover_item("COVER_SKIRT_END", "스커트", "H_SKIRT_END", "높이", 2000), 2, row);
            coverGrid.Controls.Add(make_cover_item("COVER_TRIM_END", "트림", "H_TRIM_END", "높이", 2000), 3, row);

            band.Controls.Add(cabBox, 0, 0);
            band.Controls.Add(coverBox, 1, 0);

            // ③ 셀 종류별 외장 컷팅: 켜진 셀 앞 외장에 개구부를 만들고, 걸리는 패널·커버도 같이 자른다
            // 외장 프로파일: 면별 열·단 수 (0 = 사용 안 함), 폭·높이는 공통
            var casBox = new GroupBox { Text = "외장 프로파일 (붙박이장 사이를 열·단으로 균등 분할, 칸마다 패널 한 장, 열 0 = 랙 열 단위 패널)", Dock = DockStyle.Top, Height = 58 };
            var casFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            casBox.Controls.Add(casFlow);
            void add_cas_num(string field, string label, decimal max, int decimals)
            {
                casFlow.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(6, 8, 2, 0) });
                var nud = new NumericUpDown { Minimum = 0, Maximum = max, DecimalPlaces = decimals, Width = 56, Margin = new Padding(0, 3, 4, 0) };
                nud.ValueChanged += (s, e) => on_global_changed();
                _num[field] = nud;
                casFlow.Controls.Add(nud);
            }
            add_cas_num("CAS_COL_L", "L면 열", 50, 0);
            add_cas_num("CAS_TIER_L", "단", 50, 0);
            casFlow.Controls.Add(new Label { Width = 16 });
            add_cas_num("CAS_COL_R", "R면 열", 50, 0);
            add_cas_num("CAS_TIER_R", "단", 50, 0);
            casFlow.Controls.Add(new Label { Width = 16 });
            add_cas_num("W_CAS_V", "세로 프로파일 폭", 500, 1);
            add_cas_num("W_CAS_H", "가로 프로파일 높이", 500, 1);
            casFlow.Controls.Add(new Label { Text = "mm", AutoSize = true, Margin = new Padding(0, 8, 0, 0) });

            var cutBox = new GroupBox { Text = "③ 셀 종류별 외장 컷팅 (켜진 셀 앞 패널·커버를 자름, 크기 0 = 셀 크기 - 개구부 여유)", Dock = DockStyle.Top, Height = 58 };
            var cutFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            cutBox.Controls.Add(cutFlow);
            foreach (var code in new[] { CellCode.IO, CellCode.P, CellCode.S })
            {
                var cb = new CheckBox { Text = $"{code} {Palette.get_name(code)}", AutoSize = true, BackColor = Palette.get_color(code), Margin = new Padding(4, 6, 4, 0) };
                cb.CheckedChanged += (s, e) => on_global_changed();
                _bool["CUT_" + code] = cb;
                cutFlow.Controls.Add(cb);
                foreach (var (key, lbl) in new[] { ("CUT_W_", "폭"), ("CUT_H_", "높이"), ("CUT_Z_", "아래") })
                {
                    cutFlow.Controls.Add(new Label { Text = lbl, AutoSize = true, Margin = new Padding(2, 8, 1, 0) });
                    var nud = new NumericUpDown { Minimum = 0, Maximum = 5000, DecimalPlaces = 0, Increment = 10, Width = 56, Margin = new Padding(0, 3, 2, 0) };
                    nud.ValueChanged += (s, e) => on_global_changed();
                    cb.CheckedChanged += (s, e) => nud.Enabled = cb.Checked;
                    _num[key + code] = nud;
                    _numEnabledBy[key + code] = "CUT_" + code;
                    cutFlow.Controls.Add(nud);
                }
                cutFlow.Controls.Add(new Label { Width = 14 });
            }

            var help = new Label
            {
                Dock = DockStyle.Top, Height = 22, ForeColor = Color.DimGray,
                Text = "추가 예외만 표에 적습니다. OPEN = 셀 종류와 상관없이 해당 열·단 범위에 개구부(③과 같이 패널·커버를 자름), NONE = 해당 열에 패널 없음."
            };

            _casingGrid = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = Color.White,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            var face = new DataGridViewComboBoxColumn { DataPropertyName = nameof(CasingRow.Face), HeaderText = "면 (L/R)", FlatStyle = FlatStyle.Flat };
            face.Items.AddRange("L", "R");
            var type = new DataGridViewComboBoxColumn { DataPropertyName = nameof(CasingRow.Type), HeaderText = "유형", FlatStyle = FlatStyle.Flat };
            type.Items.AddRange("OPEN", "NONE");
            _casingGrid.Columns.Add(face);
            _casingGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(CasingRow.ColFrom), HeaderText = "시작 열" });
            _casingGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(CasingRow.ColTo), HeaderText = "끝 열" });
            _casingGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(CasingRow.TierFrom), HeaderText = "시작 단" });
            _casingGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(CasingRow.TierTo), HeaderText = "끝 단" });
            _casingGrid.Columns.Add(type);
            _casingGrid.DataSource = _casingRows;
            _casingGrid.DataError += (s, e) => { e.ThrowException = false; };
            _casingGrid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_casingGrid.IsCurrentCellDirty && _casingGrid.CurrentCell is DataGridViewComboBoxCell)
                    _casingGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _casingRows.ListChanged += (s, e) => on_casing_changed();
            // BindingList는 셀 편집(속성 변경)을 알려주지 않으므로 표 이벤트도 받는다
            _casingGrid.CellValueChanged += (s, e) => on_casing_changed();
            _casingGrid.RowsRemoved += (s, e) => on_casing_changed();

            // 위 = 측면 예외 표, 아래 = 외장 정면도
            _facePreview = new uc_face_view { Dock = DockStyle.Fill, Config = _cfg };
            var faceL = new RadioButton { Text = "L면", AutoSize = true, Checked = true, Margin = new Padding(4, 4, 8, 0) };
            var faceR = new RadioButton { Text = "R면", AutoSize = true, Margin = new Padding(4, 4, 8, 0) };
            faceL.CheckedChanged += (s, e) => { _facePreview.Face = faceL.Checked ? CasingFace.L : CasingFace.R; _facePreview.Invalidate(); };
            var faceBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 26 };
            faceBar.Controls.Add(new Label { Text = "외장 정면도:", AutoSize = true, Margin = new Padding(4, 6, 4, 0) });
            faceBar.Controls.Add(faceL);
            faceBar.Controls.Add(faceR);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(_casingGrid);
            split.Panel2.Controls.Add(_facePreview);
            split.Panel2.Controls.Add(faceBar);
            Load += (s, e) => { try { split.SplitterDistance = Math.Max(80, Math.Min(120, split.Height / 3)); } catch (InvalidOperationException) { } };

            page.Controls.Add(split);
            page.Controls.Add(help);
            page.Controls.Add(cutBox);
            page.Controls.Add(casBox);
            page.Controls.Add(band);
            page.Controls.Add(top);
            return page;
        }

        private TabPage make_run_tab()
        {
            var page = new TabPage("5. 실행 설정");
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, Padding = new Padding(8), AutoSize = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            page.Controls.Add(grid);

            void add_row(string label, Control input, Control extra = null)
            {
                int r = grid.RowCount++;
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
                grid.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, r);
                input.Dock = DockStyle.Fill;
                grid.Controls.Add(input, 1, r);
                if (extra != null) grid.Controls.Add(extra, 2, r);
            }

            Button make_browse_button(TextBox target)
            {
                var b = new Button { Text = "찾기...", Dock = DockStyle.Fill };
                b.Click += (s, e) =>
                {
                    using var dlg = new FolderBrowserDialog { SelectedPath = target.Text };
                    if (dlg.ShowDialog(this) == DialogResult.OK) target.Text = dlg.SelectedPath;
                };
                return b;
            }

            _templateDir = new TextBox();
            _templateDir.TextChanged += (s, e) => on_run_options_changed();
            add_row("템플릿 폴더", _templateDir, make_browse_button(_templateDir));

            _outputDir = new TextBox();
            _outputDir.TextChanged += (s, e) => on_run_options_changed();
            add_row("결과 폴더", _outputDir, make_browse_button(_outputDir));

            _jobName = new TextBox();
            _jobName.TextChanged += (s, e) => on_run_options_changed();
            add_row("작업 이름 (비우면 날짜시간)", _jobName);

            _refSet = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
            _refSet.Items.AddRange(new object[] { "Entire Part", "MODEL" });
            _refSet.TextChanged += (s, e) => on_run_options_changed();
            add_row("참조 세트", _refSet);

            _csys = new CheckBox { Text = "레이아웃 파트에 셀별 기준 CSYS 생성" };
            _csys.CheckedChanged += (s, e) => on_run_options_changed();
            add_row("", _csys);

            _templateStatus = new Label { Dock = DockStyle.Fill, AutoSize = false, Height = 120, Padding = new Padding(12), ForeColor = Color.DimGray };
            page.Controls.Add(_templateStatus);
            _templateStatus.BringToFront();
            return page;
        }

        private Control make_button_bar()
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 0, 0) };

            Button add_button(string text, int width, EventHandler click)
            {
                var b = new Button { Text = text, Width = width, Height = 32 };
                b.Click += click;
                bar.Controls.Add(b);
                return b;
            }

            add_button("닫기", 90, (s, e) => { DialogResult = DialogResult.Cancel; Close(); });
            if (_nxMode)
            {
                _btnGenerate = add_button("NX 생성", 120, (s, e) => on_generate());
                _btnGenerate.Font = new Font(Font, FontStyle.Bold);
                AcceptButton = _btnGenerate;
            }
            add_button("요약 보기", 100, (s, e) => show_summary());
            add_button("조건표 저장...", 120, (s, e) => save_config_dialog());
            add_button("조건표 불러오기...", 130, (s, e) => load_config_dialog());

            _status = new Label { AutoSize = false, Width = 420, Height = 32, TextAlign = ContentAlignment.MiddleLeft };
            bar.Controls.Add(_status);
            return bar;
        }

        // ==================================================================
        // 값 <-> 화면
        // ==================================================================

        private static FieldInfo get_field(string name) => typeof(GlobalParams).GetField(name);

        private void load_controls()
        {
            _loading = true;
            try
            {
                var g = _cfg.Global;
                _rackSides.SelectedItem = g.RACK_SIDES.ToString();
                foreach (var kv in _num)
                {
                    var nud = kv.Value;
                    decimal v = Convert.ToDecimal(get_field(kv.Key).GetValue(g));
                    nud.Value = Math.Max(nud.Minimum, Math.Min(nud.Maximum, v));
                }
                foreach (var kv in _bool)
                    kv.Value.Checked = (bool)get_field(kv.Key).GetValue(g);
                foreach (var kv in _numEnabledBy) // 체크 해제된 항목의 치수 입력은 비활성
                    _num[kv.Key].Enabled = _bool[kv.Value].Checked;
                _profilePanel.load_from(_cfg);
                _portType.Text = g.PORT_TYPE;

                _doorL.Checked = _cfg.Casing.Any(r => r.Face == CasingFace.END_L && r.Type == CasingType.DOOR);
                _doorR.Checked = _cfg.Casing.Any(r => r.Face == CasingFace.END_R && r.Type == CasingType.DOOR);
                _topCover.Checked = !_cfg.Casing.Any(r => r.Face == CasingFace.TOP && r.Type == CasingType.NONE);
                _casingRows.Clear();
                foreach (var r in _cfg.Casing.Where(r => r.Face == CasingFace.L || r.Face == CasingFace.R))
                    _casingRows.Add(CasingRow.make_from_rule(r));

                _templateDir.Text = Options.TemplateDir;
                _outputDir.Text = Options.OutputDir;
                _jobName.Text = Options.JobName;
                _refSet.Text = Options.ReferenceSet;
                _csys.Checked = Options.CreateCellCsys;
            }
            finally { _loading = false; }

            read_global();
            read_casing();
            make_cell_grid();
            chk_all();
        }

        private void read_global()
        {
            var g = _cfg.Global;
            if (_rackSides.SelectedItem is string sides) g.RACK_SIDES = (RackSides)Enum.Parse(typeof(RackSides), sides);
            foreach (var kv in _num)
            {
                var f = get_field(kv.Key);
                if (f.FieldType == typeof(int)) f.SetValue(g, (int)kv.Value.Value);
                else f.SetValue(g, (double)kv.Value.Value);
            }
            foreach (var kv in _bool)
                get_field(kv.Key).SetValue(g, kv.Value.Checked);
            _profilePanel.save_to(_cfg);
            _cfg.refresh_profiles();
            g.PORT_TYPE = _portType.Text.Trim();
        }

        private void read_casing()
        {
            var rules = new List<CasingRule>();
            int line = 1;
            foreach (var row in _casingRows)
            {
                var r = row.get_rule(line++);
                if (r != null) rules.Add(r);
            }
            if (_doorL.Checked) rules.Add(new CasingRule { Face = CasingFace.END_L, Type = CasingType.DOOR, SourceLine = line++ });
            if (_doorR.Checked) rules.Add(new CasingRule { Face = CasingFace.END_R, Type = CasingType.DOOR, SourceLine = line++ });
            if (!_topCover.Checked) rules.Add(new CasingRule { Face = CasingFace.TOP, Type = CasingType.NONE, SourceLine = line++ });
            _cfg.Casing = rules;
        }

        private void read_run_options()
        {
            Options.TemplateDir = _templateDir.Text.Trim();
            Options.OutputDir = _outputDir.Text.Trim();
            Options.JobName = _jobName.Text.Trim();
            Options.ReferenceSet = string.IsNullOrWhiteSpace(_refSet.Text) ? "Entire Part" : _refSet.Text.Trim();
            Options.CreateCellCsys = _csys.Checked;
        }

        // ==================================================================
        // 이벤트
        // ==================================================================

        private void on_global_changed()
        {
            if (_loading) return;
            int oldCols = _cfg.Global.N_COL, oldTiers = _cfg.Global.N_TIER;
            var oldSides = _cfg.Global.RACK_SIDES;
            read_global();

            if (oldCols != _cfg.Global.N_COL || oldTiers != _cfg.Global.N_TIER)
            {
                _cfg.set_cell_map_size();
                make_cell_grid();
            }
            else if (oldSides != _cfg.Global.RACK_SIDES)
            {
                refresh_cell_grid();
            }
            _preview.Invalidate();
            set_check_timer();
        }

        private void on_casing_changed()
        {
            if (_loading) return;
            read_casing();
            _preview.Invalidate();
            set_check_timer();
        }

        private void on_run_options_changed()
        {
            if (_loading) return;
            set_check_timer();
        }

        private void set_check_timer()
        {
            _revalidateTimer.Stop();
            _revalidateTimer.Start();
        }

        // ==================================================================
        // 셀 배치
        // ==================================================================

        private Side CurrentSide => _sideR.Checked ? Side.R : Side.L;

        private void make_cell_grid()
        {
            var g = _cfg.Global;
            _cellGrid.SuspendLayout();
            _cellGrid.Rows.Clear();
            _cellGrid.Columns.Clear();

            for (int c = 1; c <= g.N_COL; c++)
                _cellGrid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = c + "열", Width = 48, SortMode = DataGridViewColumnSortMode.NotSortable
                });

            for (int t = g.N_TIER; t >= 1; t--)
            {
                int r = _cellGrid.Rows.Add();
                _cellGrid.Rows[r].HeaderCell.Value = t + "단";
                _cellGrid.Rows[r].Tag = t;
            }
            _cellGrid.ResumeLayout();
            refresh_cell_grid();
        }

        private void refresh_cell_grid()
        {
            var g = _cfg.Global;

            // 없는 쪽 랙은 고를 수 없게
            _sideL.Enabled = g.HasLeft;
            _sideR.Enabled = g.HasRight;
            if (!g.HasLeft && _sideL.Checked) _sideR.Checked = true;
            if (!g.HasRight && _sideR.Checked) _sideL.Checked = true;

            var side = CurrentSide;
            foreach (DataGridViewRow row in _cellGrid.Rows)
            {
                int tier = (int)row.Tag;
                for (int c = 0; c < _cellGrid.Columns.Count; c++)
                {
                    var code = _cfg.get_cell(side, tier, c + 1);
                    var off = _cfg.get_offset(side, tier, c + 1);
                    var cell = row.Cells[c];
                    cell.Value = off == null ? code.ToString() : code + " *";
                    cell.Style.BackColor = Palette.get_color(code);
                    cell.Style.ForeColor = off == null ? Color.Black : Color.Firebrick;
                    cell.ToolTipText = off == null
                        ? $"{c + 1}열 {tier}단: {Palette.get_name(code)}"
                        : $"{c + 1}열 {tier}단: {Palette.get_name(code)}, 오프셋 ΔX {off.DX:0.#} / ΔZ {off.DZ:0.#} mm";
                }
            }
            if (IsPaintMode) _cellGrid.ClearSelection();
            refresh_cell_counts();
            if (_elevation != null) { _elevation.Side = side; _elevation.Invalidate(); }
        }

        private void refresh_cell_counts()
        {
            var g = _cfg.Global;
            var parts = new List<string>();
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                var map = _cfg.CellMap[side];
                var counts = Enum.GetValues(typeof(CellCode)).Cast<CellCode>()
                    .Select(code => $"{Palette.get_name(code)} {map.Cast<CellCode>().Count(x => x == code)}");
                parts.Add($"{side}랙: " + string.Join(" · ", counts));
            }
            _cellCounts.Text = "  " + string.Join("     ", parts);
        }

        private void set_cells(IEnumerable<(int tier, int col)> cells)
        {
            var map = _cfg.CellMap[CurrentSide];
            bool any = false;
            foreach (var (tier, col) in cells)
            {
                map[tier - 1, col - 1] = _paint;
                any = true;
            }
            if (!any) return;
            refresh_cell_grid();
            _preview.Invalidate();
            set_check_timer();
        }

        private void set_selected_cells() =>
            set_cells(_cellGrid.SelectedCells.Cast<DataGridViewCell>()
                .Select(c => ((int)_cellGrid.Rows[c.RowIndex].Tag, c.ColumnIndex + 1)).ToList());

        private void set_row_cells(int rowIndex)
        {
            if (rowIndex < 0) return;
            int tier = (int)_cellGrid.Rows[rowIndex].Tag;
            set_cells(Enumerable.Range(1, _cfg.Global.N_COL).Select(c => (tier, c)).ToList());
        }

        private void set_column_cells(int colIndex)
        {
            if (colIndex < 0) return;
            set_cells(Enumerable.Range(1, _cfg.Global.N_TIER).Select(t => (t, colIndex + 1)).ToList());
        }

        private void set_side_cells(CellCode code)
        {
            var prev = _paint;
            _paint = code;
            set_cells(from t in Enumerable.Range(1, _cfg.Global.N_TIER)
                     from c in Enumerable.Range(1, _cfg.Global.N_COL)
                     select (t, c));
            _paint = prev;
        }

        private void on_cell_grid_key_down(object sender, KeyEventArgs e)
        {
            if (!IsPaintMode) return;
            CellCode? code = e.KeyCode switch
            {
                Keys.S => CellCode.S,
                Keys.P => CellCode.P,
                Keys.I => CellCode.IO,
                Keys.E => CellCode.E,
                _ => null
            };
            if (code == null) return;
            _paintButtons[code.Value].Checked = true;
            set_selected_cells();
            e.Handled = true;
        }

        // ------------------------------------------------------------------
        // 오프셋 편집
        // ------------------------------------------------------------------

        private bool IsPaintMode => _modePaint == null || _modePaint.Checked;

        private void on_side_changed()
        {
            refresh_cell_grid();
            if (!IsPaintMode) show_selected_offset();
        }

        private void on_mode_changed()
        {
            bool paint = IsPaintMode;
            _paintBox.Enabled = paint;
            _offsetBox.Enabled = !paint;
            _cellHelp.Text = paint
                ? "칸을 클릭하거나 드래그하면 선택한 종류로 칠해집니다. 단 머리 = 그 단 전체, 열 머리 = 그 열 전체. 표는 정면에서 본 모습입니다 (위가 최상단)."
                : "칸을 선택하고(드래그, Ctrl+클릭 가능) ΔX/ΔZ를 넣은 뒤 '선택 칸에 적용'. 오프셋 칸은 * 표시, 오른쪽 정면도에서 실제 위치를 확인하세요. 단 경계에 걸리면 그 사이 빔은 빠집니다.";
            _cellGrid?.ClearSelection();
        }

        private List<(int tier, int col)> get_selected_cells() =>
            _cellGrid.SelectedCells.Cast<DataGridViewCell>()
                .Select(c => ((int)_cellGrid.Rows[c.RowIndex].Tag, c.ColumnIndex + 1))
                .Distinct().ToList();

        private void show_selected_offset()
        {
            var sel = get_selected_cells();
            if (sel.Count == 0) { _offsetBox.Text = "셀 오프셋 (mm) - 칸을 선택하세요"; return; }

            var side = CurrentSide;
            var first = _cfg.get_offset(side, sel[0].tier, sel[0].col);
            _dx.Value = get_clamped(_dx, (decimal)(first?.DX ?? 0));
            _dz.Value = get_clamped(_dz, (decimal)(first?.DZ ?? 0));
            _offsetBox.Text = sel.Count == 1
                ? $"셀 오프셋 (mm) - {side}랙 {sel[0].col}열 {sel[0].tier}단"
                : $"셀 오프셋 (mm) - {sel.Count}칸 선택 (첫 칸 값 표시)";
        }

        private void set_offset_to_selection(double dx, double dz)
        {
            var sel = get_selected_cells();
            if (sel.Count == 0)
            {
                MessageBox.Show(this, "오프셋을 적용할 칸을 먼저 선택하세요.", "셀 오프셋");
                return;
            }
            foreach (var (tier, col) in sel)
                _cfg.set_offset(CurrentSide, tier, col, dx, dz);

            refresh_cell_grid();
            _preview.Invalidate();
            set_check_timer();
        }

        private void select_row(int rowIndex)
        {
            if (rowIndex < 0) return;
            _cellGrid.ClearSelection();
            foreach (DataGridViewCell c in _cellGrid.Rows[rowIndex].Cells) c.Selected = true;
        }

        private void select_column(int colIndex)
        {
            if (colIndex < 0) return;
            _cellGrid.ClearSelection();
            foreach (DataGridViewRow r in _cellGrid.Rows) r.Cells[colIndex].Selected = true;
        }

        private static decimal get_clamped(NumericUpDown n, decimal v) => Math.Max(n.Minimum, Math.Min(n.Maximum, v));

        // ==================================================================
        // 외장
        // ==================================================================

        /// <summary>IO 셀이 연속된 구간마다 바깥면 개구부(OPEN) 행을 추가한다. 이미 덮여 있는 칸은 건너뛴다.</summary>
        private void add_io_openings()
        {
            var g = _cfg.Global;
            int added = 0;
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                var face = side == Side.L ? CasingFace.L : CasingFace.R;

                for (int t = 1; t <= g.N_TIER; t++)
                {
                    int c = 1;
                    while (c <= g.N_COL)
                    {
                        if (_cfg.get_cell(side, t, c) != CellCode.IO || chk_covered(face, t, c)) { c++; continue; }
                        int start = c;
                        while (c + 1 <= g.N_COL && _cfg.get_cell(side, t, c + 1) == CellCode.IO && !chk_covered(face, t, c + 1)) c++;
                        _casingRows.Add(new CasingRow
                        {
                            Face = face.ToString(), ColFrom = start.ToString(), ColTo = c.ToString(),
                            TierFrom = t.ToString(), TierTo = t.ToString(), Type = "OPEN"
                        });
                        added++;
                        c++;
                    }
                }
            }
            MessageBox.Show(this, added == 0 ? "추가할 개구부가 없습니다." : $"개구부 {added}건을 추가했습니다.", "외장");
        }

        private bool chk_covered(CasingFace face, int tier, int col) =>
            _cfg.Casing.Any(r => r.Face == face && r.Type == CasingType.OPEN
                                 && r.ColFrom <= col && col <= r.ColTo && r.TierFrom <= tier && tier <= r.TierTo);

        // ==================================================================
        // 검증
        // ==================================================================

        private void chk_all()
        {
            read_run_options();
            _messages.BeginUpdate();
            _messages.Items.Clear();

            var res = ConfigValidator.chk_config(_cfg);
            foreach (var e in res.Errors) _messages.Items.Add("[오류] " + e);
            foreach (var w in res.Warnings) _messages.Items.Add("[경고] " + w);

            LayoutResult layout = null;
            int warnCount = res.Warnings.Count;
            if (res.Ok)
            {
                var builder = new LayoutBuilder(_cfg);
                layout = builder.make_layout();
                foreach (var w in builder.Warnings) _messages.Items.Add("[경고] " + w);
                warnCount += builder.Warnings.Count;
            }

            // 템플릿 확인 (실제로 쓰는 템플릿만)
            var needed = layout == null
                ? Templates.All
                : layout.DistinctVariants.Select(v => v.Template).Concat(new[] { Templates.Assy, Templates.Layout }).Distinct().ToArray();
            var missingTemplates = Options.get_missing_templates(needed);
            _templateStatus.Text = missingTemplates.Count == 0
                ? $"템플릿 확인 완료: 필요한 {needed.Length}종이 모두 있습니다."
                : $"템플릿 폴더에 없는 파일 ({missingTemplates.Count}):\n" + string.Join(", ", missingTemplates.Select(t => t + ".prt"));
            _templateStatus.ForeColor = missingTemplates.Count == 0 ? Color.DarkGreen : Color.Firebrick;

            bool outputOk = !string.IsNullOrWhiteSpace(Options.OutputDir);
            if (_nxMode)
            {
                if (missingTemplates.Count > 0) _messages.Items.Add($"[오류] 템플릿 {missingTemplates.Count}종이 없습니다. '5. 실행 설정' 탭을 확인하세요.");
                if (!outputOk) _messages.Items.Add("[오류] 결과 폴더를 지정하세요. '5. 실행 설정' 탭.");
            }

            if (_messages.Items.Count == 0) _messages.Items.Add("문제 없음");
            _messages.EndUpdate();

            int errCount = res.Errors.Count + (_nxMode ? (missingTemplates.Count > 0 ? 1 : 0) + (outputOk ? 0 : 1) : 0);
            _status.Text = layout == null
                ? $"오류 {errCount} · 경고 {warnCount}"
                : $"오류 {errCount} · 경고 {warnCount} · 컴포넌트 {layout.Placements.Count} · 고유 파트 {layout.DistinctVariants.Count()}";
            _status.ForeColor = errCount > 0 ? Color.Firebrick : Color.Black;

            if (_btnGenerate != null) _btnGenerate.Enabled = errCount == 0;
            _preview.Invalidate();
            _preview.LayoutData = layout;
            _preview.Invalidate();
            _profilePanel.refresh_info(_cfg);
            _facePreview.Config = _cfg;
            _facePreview.LayoutData = layout;
            _facePreview.Invalidate();
            _elevation.Config = _cfg;
            _elevation.LayoutData = layout;
            _elevation.Side = CurrentSide;
            _elevation.Invalidate();
        }

        // ==================================================================
        // 버튼
        // ==================================================================

        private void on_generate()
        {
            _revalidateTimer.Stop();
            read_global();
            read_casing();
            chk_all();
            if (!_btnGenerate.Enabled) return;

            var g = _cfg.Global;
            var msg = $"다음 조건으로 NX 모델을 생성합니다.\n\n" +
                      $"랙 {g.RACK_SIDES}, {g.N_COL}열 x {g.N_TIER}단\n" +
                      $"외곽 L {g.TotalLength:0} x W {g.TotalWidth:0} x H {g.RackHeight:0} mm\n\n" +
                      $"결과 폴더: {Path.Combine(Options.OutputDir, string.IsNullOrWhiteSpace(Options.JobName) ? "(날짜시간)" : Options.JobName)}";
            if (MessageBox.Show(this, msg, "NX 생성", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            save_options();
            DialogResult = DialogResult.OK;
            Close();
        }

        private void load_config_dialog()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "GLOBAL.csv, CELL_MAP.csv, CASING.csv 가 있는 폴더",
                SelectedPath = Options.LastInputDir
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var cfg = ConfigLoader.load_config(dlg.SelectedPath);
                cfg.set_cell_map_size();
                _cfg = cfg;
                _preview.Config = _cfg;
                _elevation.Config = _cfg;
                Options.LastInputDir = dlg.SelectedPath;
                load_controls();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "조건표 불러오기", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void save_config_dialog()
        {
            using var dlg = new FolderBrowserDialog { Description = "조건표를 저장할 폴더", SelectedPath = Options.LastInputDir };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                read_global();
                read_casing();
                ConfigWriter.save_config(_cfg, dlg.SelectedPath);
                Options.LastInputDir = dlg.SelectedPath;
                save_options();
                MessageBox.Show(this, "저장했습니다.\n" + dlg.SelectedPath, "조건표 저장");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "조건표 저장", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void show_summary()
        {
            read_global();
            read_casing();
            var res = ConfigValidator.chk_config(_cfg);
            if (!res.Ok)
            {
                MessageBox.Show(this, "오류를 먼저 고쳐 주세요.\n\n" + string.Join("\n", res.Errors), "요약", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var layout = new LayoutBuilder(_cfg).make_layout();
            var g = _cfg.Global;
            var lines = new List<string>
            {
                $"랙 {g.RACK_SIDES}, {g.N_COL}열 x {g.N_TIER}단",
                $"외곽 L {g.TotalLength:0} x W {g.TotalWidth:0} x H {g.RackHeight:0} mm",
                $"컴포넌트 {layout.Placements.Count}개, 고유 파트 {layout.DistinctVariants.Count()}개",
                ""
            };
            foreach (var grp in layout.Placements.GroupBy(p => p.Variant.Template).OrderBy(x => x.Key))
                lines.Add($"{grp.Key}   {grp.Count()}개 (변형 {grp.Select(p => p.Variant).Distinct().Count()})");
            MessageBox.Show(this, string.Join("\n", lines), "요약");
        }

        private void save_options()
        {
            if (string.IsNullOrEmpty(_settingsPath)) return;
            try
            {
                read_run_options();
                Options.save_options(_settingsPath);
            }
            catch
            {
                // 설정 저장 실패는 작업을 막지 않는다 (예: 설치 폴더 쓰기 권한 없음)
            }
        }
    }

    /// <summary>외장 표 한 행. 숫자도 문자열로 받아 빈칸/오타가 있어도 표가 깨지지 않게 한다.</summary>
    public class CasingRow
    {
        public string Face { get; set; } = "L";
        public string ColFrom { get; set; } = "1";
        public string ColTo { get; set; } = "1";
        public string TierFrom { get; set; } = "1";
        public string TierTo { get; set; } = "1";
        public string Type { get; set; } = "OPEN";

        public static CasingRow make_from_rule(CasingRule r) => new CasingRow
        {
            Face = r.Face.ToString(),
            ColFrom = r.ColFrom?.ToString() ?? "",
            ColTo = r.ColTo?.ToString() ?? "",
            TierFrom = r.TierFrom?.ToString() ?? "",
            TierTo = r.TierTo?.ToString() ?? "",
            Type = r.Type.ToString()
        };

        public CasingRule get_rule(int line)
        {
            if (!Enum.TryParse(Face, true, out CasingFace face)) return null;
            if (!Enum.TryParse(Type, true, out CasingType type)) return null;
            int? get_int(string s) => int.TryParse(s?.Trim(), out var v) ? v : (int?)null;
            return new CasingRule
            {
                Face = face, Type = type, SourceLine = line,
                ColFrom = get_int(ColFrom), ColTo = get_int(ColTo), TierFrom = get_int(TierFrom), TierTo = get_int(TierTo)
            };
        }
    }
}
