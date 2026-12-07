using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using StockerGen.Core;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;

namespace StockerGen.UI
{
    /// <summary>
    /// 프로파일 탭.
    ///   위: 프로파일 목록 (이름, 종류, 템플릿 파일, 크기 W/D/H) = PROFILE.csv
    ///   아래: L랙/R랙 위치별 지정 (기둥 앞·뒤·양 끝, 빔 앞·뒤·최하단·최상단) = GLOBAL의 PRF_*
    ///   오른쪽 아래: 프로파일 크기가 다른 부품에 주는 영향 (셀 안쪽 크기, 남는 통로 폭, 외장 간격)
    /// </summary>
    internal class uc_profile : UserControl
    {
        public event EventHandler Changed;

        /// <summary>"템플릿 폴더에서 추가"에 쓸 폴더 (실행 설정 탭 값).</summary>
        public Func<string> TemplateDir { get; set; }

        private readonly BindingList<ProfileRow> _rows = new BindingList<ProfileRow>();
        private readonly DataGridView dgv_catalog;
        private readonly DataGridView dgv_assign;
        private readonly Label lbl_info;
        private bool _loading;

        private static readonly ProfilePos[] Positions = (ProfilePos[])Enum.GetValues(typeof(ProfilePos));

        public uc_profile()
        {
            Dock = DockStyle.Fill;

            // ---- 프로파일 목록 ----
            var catBox = new GroupBox { Text = "프로파일 목록 (단면은 템플릿 파트에 직접 모델링, 프로그램은 길이만 바꿈)", Dock = DockStyle.Fill };
            var catBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36 };
            var addFromDir = new Button { Text = "템플릿 폴더에서 추가", Width = 150, Height = 28 };
            var del = new Button { Text = "선택 행 삭제", Width = 100, Height = 28 };
            catBar.Controls.Add(addFromDir);
            catBar.Controls.Add(del);
            catBar.Controls.Add(new Label
            {
                AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(12, 8, 0, 0),
                Text = "기둥: W = 열 방향 폭, D = 깊이 방향 폭 (원점 = 단면 중심)   빔: D = 깊이 방향 폭, H = 단면 높이 (윗면 = 단 바닥)"
            });

            dgv_catalog = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = Color.White,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            var kind = new DataGridViewComboBoxColumn { DataPropertyName = nameof(ProfileRow.Kind), HeaderText = "종류", FlatStyle = FlatStyle.Flat, FillWeight = 50 };
            kind.Items.AddRange("COL", "BEAM");
            dgv_catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProfileRow.Name), HeaderText = "이름", FillWeight = 80 });
            dgv_catalog.Columns.Add(kind);
            dgv_catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProfileRow.Template), HeaderText = "템플릿 파일 (.prt 제외)", FillWeight = 140 });
            dgv_catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProfileRow.W), HeaderText = "W (mm)", FillWeight = 50 });
            dgv_catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProfileRow.D), HeaderText = "D (mm)", FillWeight = 50 });
            dgv_catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProfileRow.H), HeaderText = "H (mm)", FillWeight = 50 });
            dgv_catalog.DataSource = _rows;
            dgv_catalog.DataError += (s, e) => e.ThrowException = false;
            dgv_catalog.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgv_catalog.IsCurrentCellDirty && dgv_catalog.CurrentCell is DataGridViewComboBoxCell)
                    dgv_catalog.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            dgv_catalog.CellValueChanged += (s, e) => on_catalog_changed();
            dgv_catalog.RowsRemoved += (s, e) => on_catalog_changed();
            _rows.ListChanged += (s, e) => on_catalog_changed();
            catBox.Controls.Add(dgv_catalog);
            catBox.Controls.Add(catBar);

            addFromDir.Click += (s, e) => add_from_template_dir();
            del.Click += (s, e) =>
            {
                foreach (DataGridViewRow r in dgv_catalog.SelectedRows)
                    if (!r.IsNewRow && r.DataBoundItem is ProfileRow pr) _rows.Remove(pr);
            };

            // ---- 위치별 지정 ----
            var asgBox = new GroupBox { Text = "위치별 프로파일 (L랙 / R랙 따로, 비우면 괄호 안 규칙)", Dock = DockStyle.Fill };
            dgv_assign = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, BackgroundColor = Color.White, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.CellSelect
            };
            dgv_assign.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "위치", ReadOnly = true, FillWeight = 140 });
            dgv_assign.Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "L랙", FlatStyle = FlatStyle.Flat, FillWeight = 80 });
            dgv_assign.Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "R랙", FlatStyle = FlatStyle.Flat, FillWeight = 80 });
            foreach (var pos in Positions)
            {
                int r = dgv_assign.Rows.Add();
                dgv_assign.Rows[r].Cells[0].Value = ProfileDefaults.get_label(pos);
                dgv_assign.Rows[r].Tag = pos;
            }
            dgv_assign.DataError += (s, e) => e.ThrowException = false;
            dgv_assign.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgv_assign.IsCurrentCellDirty) dgv_assign.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            dgv_assign.CellValueChanged += (s, e) => { if (!_loading) Changed?.Invoke(this, EventArgs.Empty); };
            asgBox.Controls.Add(dgv_assign);

            var infoBox = new GroupBox { Text = "프로파일 크기가 주는 영향", Dock = DockStyle.Fill };
            lbl_info = new Label { Dock = DockStyle.Fill, Padding = new Padding(6) };
            infoBox.Controls.Add(lbl_info);

            // 배치: 위 = 목록, 아래 = 지정 | 영향
            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            bottom.Controls.Add(asgBox, 0, 0);
            bottom.Controls.Add(infoBox, 1, 0);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            root.Controls.Add(catBox, 0, 0);
            root.Controls.Add(bottom, 0, 1);
            Controls.Add(root);
        }

        // ------------------------------------------------------------------

        public void load_from(StockerConfig cfg)
        {
            _loading = true;
            try
            {
                _rows.Clear();
                foreach (var p in cfg.Profiles) _rows.Add(ProfileRow.make_from_spec(p));
                refresh_assign_choices();
                foreach (DataGridViewRow r in dgv_assign.Rows)
                {
                    var pos = (ProfilePos)r.Tag;
                    set_combo(r.Cells[1], cfg.get_assigned_name(Side.L, pos));
                    set_combo(r.Cells[2], cfg.get_assigned_name(Side.R, pos));
                }
            }
            finally { _loading = false; }
        }

        public void save_to(StockerConfig cfg)
        {
            cfg.Profiles = _rows.Where(r => !string.IsNullOrWhiteSpace(r.Name)).Select(r => r.get_spec()).ToList();
            foreach (DataGridViewRow r in dgv_assign.Rows)
            {
                var pos = (ProfilePos)r.Tag;
                cfg.set_profile(Side.L, pos, r.Cells[1].Value as string ?? "");
                cfg.set_profile(Side.R, pos, r.Cells[2].Value as string ?? "");
            }
        }

        /// <summary>프로파일 크기 영향 표시. 배치 검증 후 MainForm이 부른다.</summary>
        public void refresh_info(StockerConfig cfg)
        {
            var g = cfg.Global;
            var lines = new List<string>();
            try
            {
                cfg.refresh_profiles();
                foreach (var side in new[] { Side.L, Side.R })
                {
                    if (side == Side.L ? !g.HasLeft : !g.HasRight) continue;
                    var widths = Enumerable.Range(1, Math.Max(g.N_COL, 1))
                        .Select(c => g.P_COL - cfg.get_column_w(side, c - 1) / 2 - cfg.get_column_w(side, c) / 2).ToList();
                    double depth = g.D_RACK - cfg.get_max_column_d(side, true) / 2 - cfg.get_max_column_d(side, false) / 2;
                    lines.Add($"{side}랙 셀 안쪽 폭: {widths.Min():0}~{widths.Max():0} mm (열 피치 {g.P_COL:0})");
                    lines.Add($"{side}랙 셀 안쪽 깊이: 최소 {depth:0} mm (랙 깊이 {g.D_RACK:0})");
                    lines.Add($"{side}면 외장 간격(뒤 기둥 돌출): {(side == Side.L ? g.CasingGapL : g.CasingGapR):0} mm");
                    lines.Add("");
                }
                lines.Add($"남는 크레인 통로 폭: {cfg.ClearAisle:0} mm (통로 {g.W_AISLE:0})");
                lines.Add($"외곽 폭: {g.TotalWidth:0} mm");
                lines.Add("");
                lines.Add("빔은 양쪽 기둥 폭의 절반씩 짧아지고, 셀은 기둥 사이 안쪽 크기로 줄어듭니다.");
            }
            catch (Exception ex)
            {
                lines.Add("계산할 수 없음: " + ex.Message);
            }
            lbl_info.Text = string.Join(Environment.NewLine, lines);
        }

        // ------------------------------------------------------------------

        private void on_catalog_changed()
        {
            if (_loading) return;
            refresh_assign_choices();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>위치별 콤보 목록을 현재 목록(종류 맞는 것)으로 다시 채운다. 지금 값은 목록에 없어도 남겨 검증이 알려주게 한다.</summary>
        private void refresh_assign_choices()
        {
            foreach (DataGridViewRow r in dgv_assign.Rows)
            {
                var kind = ProfileDefaults.get_kind((ProfilePos)r.Tag);
                var names = _rows.Where(p => !string.IsNullOrWhiteSpace(p.Name) && string.Equals(p.Kind, kind.ToString(), StringComparison.OrdinalIgnoreCase))
                                 .Select(p => p.Name.Trim()).Distinct().ToList();
                foreach (var c in new[] { 1, 2 })
                {
                    var cell = (DataGridViewComboBoxCell)r.Cells[c];
                    var current = cell.Value as string ?? "";
                    cell.Items.Clear();
                    cell.Items.Add("");
                    foreach (var n in names) cell.Items.Add(n);
                    if (current.Length > 0 && !names.Contains(current)) cell.Items.Add(current);
                    cell.Value = current;
                }
            }
        }

        private static void set_combo(DataGridViewCell cell, string value)
        {
            var combo = (DataGridViewComboBoxCell)cell;
            if (!combo.Items.Contains(value)) combo.Items.Add(value);
            combo.Value = value;
        }

        /// <summary>템플릿 폴더의 .prt 중 기본 템플릿이 아니고 목록에 없는 것을 프로파일로 추가 (크기는 직접 입력).</summary>
        private void add_from_template_dir()
        {
            string dir = TemplateDir?.Invoke();
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                MessageBox.Show(this, "'실행 설정' 탭에서 템플릿 폴더를 먼저 지정하세요.", "프로파일");
                return;
            }
            var known = new HashSet<string>(Templates.All.Except(new[] { Templates.Column, Templates.Beam }), StringComparer.OrdinalIgnoreCase);
            var inList = new HashSet<string>(_rows.Select(r => r.Template ?? ""), StringComparer.OrdinalIgnoreCase);
            int added = 0;
            foreach (var f in Directory.GetFiles(dir, "*.prt").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n))
            {
                if (known.Contains(f) || inList.Contains(f)) continue;
                bool beam = f.IndexOf("BEAM", StringComparison.OrdinalIgnoreCase) >= 0;
                _rows.Add(new ProfileRow { Name = f, Kind = beam ? "BEAM" : "COL", Template = f, W = "0", D = "0", H = "0" });
                added++;
            }
            MessageBox.Show(this, added == 0 ? "추가할 파일이 없습니다." : $"{added}개를 추가했습니다. 종류와 크기(W/D/H)를 입력하세요.", "프로파일");
        }
    }

    /// <summary>프로파일 표 한 행. 숫자도 문자열로 받아 오타가 있어도 표가 깨지지 않게 한다.</summary>
    public class ProfileRow
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "COL";
        public string Template { get; set; } = "";
        public string W { get; set; } = "0";
        public string D { get; set; } = "0";
        public string H { get; set; } = "0";

        public static ProfileRow make_from_spec(ProfileSpec p) => new ProfileRow
        {
            Name = p.Name, Kind = p.Kind.ToString(), Template = p.Template,
            W = p.W.ToString("0.###", CultureInfo.InvariantCulture),
            D = p.D.ToString("0.###", CultureInfo.InvariantCulture),
            H = p.H.ToString("0.###", CultureInfo.InvariantCulture)
        };

        public ProfileSpec get_spec()
        {
            double get_num(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
            return new ProfileSpec
            {
                Name = (Name ?? "").Trim(),
                Kind = string.Equals(Kind, "BEAM", StringComparison.OrdinalIgnoreCase) ? ProfileKind.BEAM : ProfileKind.COL,
                Template = (Template ?? "").Trim(),
                W = get_num(W), D = get_num(D), H = get_num(H)
            };
        }
    }
}
