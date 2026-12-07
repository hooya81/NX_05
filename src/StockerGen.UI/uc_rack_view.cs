using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;

namespace StockerGen.UI
{
    /// <summary>
    /// 랙 정면도 미리보기. 배치 계산 결과(LayoutResult)를 그대로 그리므로 오프셋 셀 위치와
    /// 빠진 빔(빨간 점선)이 실제 생성 결과와 같다. 1열이 왼쪽, 1단이 아래.
    /// </summary>
    internal class uc_rack_view : Control
    {
        public StockerConfig Config { get; set; }
        public LayoutResult LayoutData { get; set; }
        public Side Side { get; set; } = Side.L;

        public uc_rack_view()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var gr = e.Graphics;
            var cfg = Config;
            if (cfg == null) return;
            var g = cfg.Global;

            if (LayoutData == null)
            {
                gr.DrawString("오류를 고치면 정면도가 표시됩니다.", Font, Brushes.Gray, 10, 10);
                return;
            }
            bool exists = Side == Side.L ? g.HasLeft : g.HasRight;
            if (!exists) return;

            gr.SmoothingMode = SmoothingMode.AntiAlias;
            const float left = 44, right = 12, top = 12, bottom = 42;
            double w = g.RackLength, h = g.RackHeight;
            float s = (float)Math.Min((Width - left - right) / w, (Height - top - bottom) / h);
            if (s <= 0) return;
            float ox = left + (float)((Width - left - right - w * s) / 2);
            float baseY = top + (float)(h * s);

            PointF get_point(double x, double z) => new PointF(ox + (float)(x * s), baseY - (float)(z * s));

            var grp = Side == Side.L ? Group.RACK_L : Group.RACK_R;
            string sd = Side.ToString();
            var items = LayoutData.Placements.Where(p => p.Group == grp).ToList();

            // 바닥선
            gr.DrawLine(Pens.Black, get_point(-g.P_COL * 0.1, 0), get_point(w + g.P_COL * 0.1, 0));

            // 기둥 (앞쪽만)
            using (var colPen = new Pen(Color.FromArgb(90, 90, 90), 2f))
                foreach (var c in items.Where(p => p.Variant.Template == Templates.Column && p.Name.StartsWith(sd + "_COL_F_")))
                    gr.DrawLine(colPen, get_point(c.Origin.X, 0), get_point(c.Origin.X, g.RackHeight));

            // 빔 (앞쪽만). 우측 랙은 원점이 bay 오른쪽 끝
            using (var beamPen = new Pen(Color.FromArgb(120, 120, 120), 1.5f))
                foreach (var b in items.Where(p => p.Variant.Template == Templates.Beam && p.Name.StartsWith(sd + "_BEAM_F_")))
                {
                    double x0 = Side == Side.L ? b.Origin.X : b.Origin.X - g.P_COL;
                    gr.DrawLine(beamPen, get_point(x0, b.Origin.Z), get_point(x0 + g.P_COL, b.Origin.Z));
                }

            // 셀
            using var offsetPen = new Pen(Color.Firebrick, 2f);
            foreach (var c in items.Where(p => p.Name.StartsWith("CELL_")))
            {
                var code = get_cell_code(c.Variant.Template);
                double x0 = Side == Side.L ? c.Origin.X : c.Origin.X - g.P_COL;
                double insetX = g.P_COL * 0.06, shelfH = g.P_TIER * 0.72;
                var a = get_point(x0 + insetX, c.Origin.Z + shelfH);
                var rect = new RectangleF(a.X, a.Y, (float)((g.P_COL - 2 * insetX) * s), (float)(shelfH * s));

                if (code == CellCode.E)
                {
                    using var hatch = new HatchBrush(HatchStyle.BackwardDiagonal, Color.Silver, Color.White);
                    gr.FillRectangle(hatch, rect);
                    continue;
                }

                using (var fill = new SolidBrush(Palette.get_color(code))) gr.FillRectangle(fill, rect);

                // 이름에서 열/단을 찾아 오프셋 여부 확인: CELL_L_C05_T04
                var parts = c.Name.Split('_');
                int col = int.Parse(parts[2].Substring(1)), tier = int.Parse(parts[3].Substring(1));
                bool moved = cfg.get_offset(Side, tier, col) != null;
                if (moved) gr.DrawRectangle(offsetPen, rect.X, rect.Y, rect.Width, rect.Height);
                else gr.DrawRectangle(Pens.Gray, rect.X, rect.Y, rect.Width, rect.Height);

                if (rect.Height > 12)
                {
                    var txt = code.ToString();
                    var sz = gr.MeasureString(txt, Font);
                    gr.DrawString(txt, Font, Brushes.Black, rect.X + (rect.Width - sz.Width) / 2, rect.Y + (rect.Height - sz.Height) / 2);
                }
            }

            // 오프셋 때문에 빠진 빔 (셀 위에 보이도록 마지막에)
            using (var gone = new Pen(Color.Firebrick, 2f) { DashStyle = DashStyle.Dash })
                foreach (var (bay, level) in CellGeometry.get_removed_beams(cfg, Side))
                {
                    double z = CellGeometry.get_tier_z(g, level);
                    gr.DrawLine(gone, get_point((bay - 1) * g.P_COL, z), get_point(bay * g.P_COL, z));
                }

            // 열 번호, 단 번호
            for (int c = 1; c <= g.N_COL; c++)
            {
                var p = get_point((c - 0.5) * g.P_COL, 0);
                var txt = c.ToString();
                var sz = gr.MeasureString(txt, Font);
                gr.DrawString(txt, Font, Brushes.DimGray, p.X - sz.Width / 2, p.Y + 4);
            }
            for (int t = 1; t <= g.N_TIER; t++)
            {
                var p = get_point(0, CellGeometry.get_tier_z(g, t) + g.P_TIER / 2);
                var txt = t + "단";
                var sz = gr.MeasureString(txt, Font);
                gr.DrawString(txt, Font, Brushes.DimGray, p.X - sz.Width - 6, p.Y - sz.Height / 2);
            }

            gr.DrawString($"{sd}랙 정면도  (빨간 테두리 = 오프셋 셀, 빨간 점선 = 빠진 빔)", Font, Brushes.Black, 4, Height - 18);
        }

        private static CellCode get_cell_code(string template) =>
            template == Templates.CellPurge ? CellCode.P :
            template == Templates.CellPort ? CellCode.IO :
            template == Templates.CellEmpty ? CellCode.E : CellCode.S;
    }
}
