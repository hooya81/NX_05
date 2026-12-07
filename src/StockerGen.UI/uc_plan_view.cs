using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using StockerGen.Core.Model;

namespace StockerGen.UI
{
    /// <summary>
    /// 평면도(위에서 본 모습) 미리보기. 랙, 크레인 통로, 끝 구간, 외장 개구부(빨강), 도어(파랑)를 그린다.
    /// 화면 아래쪽이 L랙(-Y), 위쪽이 R랙(+Y).
    /// </summary>
    internal class uc_plan_view : Control
    {
        public StockerConfig Config { get; set; }
        public StockerGen.Core.Layout.LayoutResult LayoutData { get; set; }

        public uc_plan_view()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var cfg = Config;
            if (cfg == null) return;
            var g = cfg.Global;
            if (g.N_COL < 1 || g.N_TIER < 1 || g.P_COL <= 0 || g.D_RACK <= 0 || g.W_AISLE <= 0) return;

            var gr = e.Graphics;
            gr.SmoothingMode = SmoothingMode.AntiAlias;

            const float margin = 36f;
            double w = g.TotalLength, h = g.TotalWidth;
            float s = (float)Math.Min((Width - 2 * margin) / w, (Height - 2 * margin - 20) / h);
            if (s <= 0) return;
            float ox = (float)((Width - w * s) / 2);
            float oy = (float)((Height - 20 - h * s) / 2);

            PointF get_point(double x, double y) => new PointF(ox + (float)((x - g.XMin) * s), oy + (float)((g.YMax - y) * s));
            RectangleF get_rect(double x0, double y0, double x1, double y1)
            {
                var a = get_point(Math.Min(x0, x1), Math.Max(y0, y1));
                return new RectangleF(a.X, a.Y, (float)(Math.Abs(x1 - x0) * s), (float)(Math.Abs(y1 - y0) * s));
            }
            void draw_fill(Color c, RectangleF r) { using var b = new SolidBrush(c); gr.FillRectangle(b, r); }
            void draw_outline(Color c, RectangleF r, float width = 1f) { using var p = new Pen(c, width); gr.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); }

            // 끝 구간 + 통로
            draw_fill(Palette.EndZone, get_rect(g.XMin, g.YMin, 0, g.YMax));
            draw_fill(Palette.EndZone, get_rect(g.RackLength, g.YMin, g.XMax, g.YMax));
            draw_fill(Palette.Aisle, get_rect(g.XMin, -g.W_AISLE / 2, g.XMax, g.W_AISLE / 2));

            // 주행 레일 중심선
            using (var rail = new Pen(Color.DimGray, 1f) { DashStyle = DashStyle.Dash })
                gr.DrawLine(rail, get_point(g.XMin, 0), get_point(g.XMax, 0));

            // 크레인 (홈 위치)
            double homeX = g.XMin + g.L_END_L / 2;
            double cw = Math.Max(Math.Min(g.L_END_L * 0.5, g.W_AISLE * 0.8), g.P_COL * 0.6) / 2;
            double cd = g.W_AISLE * 0.35;
            draw_fill(Color.FromArgb(90, 90, 90), get_rect(homeX - cw, -cd, homeX + cw, cd));

            // 랙: bay마다 바닥 단(1단) 셀 코드 색으로 칠한다
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                double yFront = side == Side.L ? -g.W_AISLE / 2 : g.W_AISLE / 2;
                double yBack = side == Side.L ? -(g.W_AISLE / 2 + g.D_RACK) : (g.W_AISLE / 2 + g.D_RACK);

                for (int c = 1; c <= g.N_COL; c++)
                {
                    var r = get_rect((c - 1) * g.P_COL, yFront, c * g.P_COL, yBack);
                    var codes = Enumerable.Range(1, g.N_TIER).Select(t => cfg.get_cell(side, t, c)).ToList();
                    var shown = codes.Contains(CellCode.IO) ? CellCode.IO : codes.Contains(CellCode.P) ? CellCode.P : CellCode.S;
                    draw_fill(Palette.get_color(shown), r);
                    draw_outline(Color.Gray, r);
                }

                var label = side == Side.L ? "L랙" : "R랙";
                var center = get_point(g.RackLength / 2, (yFront + yBack) / 2);
                var size = gr.MeasureString(label, Font);
                gr.DrawString(label, Font, Brushes.Black, center.X - size.Width / 2, center.Y - size.Height / 2);
            }

            // 좌·우 붙박이장 (끝 구간, 측면 안쪽으로 랙 깊이만큼)
            using (var cab = new System.Drawing.Drawing2D.HatchBrush(HatchStyle.LightUpwardDiagonal, Color.FromArgb(140, 100, 60), Color.FromArgb(222, 196, 160)))
            {
                foreach (var (f, y0) in new[] { (Side.L, g.YMin), (Side.R, g.YMax - g.D_RACK) })
                {
                    if (g.chk_has_cab(f, CabPos.Left)) gr.FillRectangle(cab, get_rect(g.XMin, y0, 0, y0 + g.D_RACK));
                    if (g.chk_has_cab(f, CabPos.Right)) gr.FillRectangle(cab, get_rect(g.RackLength, y0, g.XMax, y0 + g.D_RACK));
                }
            }

            // 외곽
            draw_outline(Color.Black, get_rect(g.XMin, g.YMin, g.XMax, g.YMax), 1.5f);

            // 측면 컷팅(개구부): 배치 계산 결과의 컷팅 영역 가로 범위
            if (LayoutData != null)
                using (var open = new Pen(Palette.Opening, 4f))
                    foreach (var (f, c) in LayoutData.Cuts)
                    {
                        double y = f == Side.L ? g.YMin : g.YMax;
                        gr.DrawLine(open, get_point(c.X0, y), get_point(c.X1, y));
                    }

            // 끝면 도어
            using (var door = new Pen(Palette.Door, 4f))
            {
                if (cfg.Casing.Any(r => r.Face == CasingFace.END_L && r.Type == CasingType.DOOR))
                    gr.DrawLine(door, get_point(g.XMin, g.YMin), get_point(g.XMin, g.YMax));
                if (cfg.Casing.Any(r => r.Face == CasingFace.END_R && r.Type == CasingType.DOOR))
                    gr.DrawLine(door, get_point(g.XMax, g.YMin), get_point(g.XMax, g.YMax));
            }

            // 프레임 커버 (평면에서 보이는 기둥 선 커버, 모서리 커버)
            using (var cvr = new SolidBrush(Color.FromArgb(60, 60, 60)))
            {
                foreach (var (f, y) in new[] { (Side.L, g.YMin), (Side.R, g.YMax) })
                {
                    if (!g.chk_cover_col(f)) continue;
                    float k = Math.Max(3f, (float)(g.get_w_cover_col(f) * s));
                    for (int i = 0; i <= g.N_COL; i++)
                    {
                        var p = get_point(i * g.P_COL, y);
                        gr.FillRectangle(cvr, p.X - k / 2, p.Y - 2, k, 4);
                    }
                }
                if (g.COVER_CORNER)
                    foreach (var (x, y) in new[] { (g.XMin, g.YMin), (g.XMax, g.YMin), (g.XMin, g.YMax), (g.XMax, g.YMax) })
                    {
                        var p = get_point(x, y);
                        gr.FillRectangle(cvr, p.X - 4, p.Y - 4, 8, 8);
                    }
            }

            // 치수
            string dims = $"L {g.TotalLength:0} × W {g.TotalWidth:0} × H {g.RackHeight:0} mm   (빨강 = 개구부, 파랑 = 도어, 검정 = 커버, 갈색 = 붙박이장)";
            gr.DrawString(dims, Font, Brushes.Black, 8, Height - 22);
        }
    }
}
