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
    internal class PlanPreview : Control
    {
        public StockerConfig Config { get; set; }
        public StockerGen.Core.Layout.LayoutResult LayoutData { get; set; }

        public PlanPreview()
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

            PointF P(double x, double y) => new PointF(ox + (float)((x - g.XMin) * s), oy + (float)((g.YMax - y) * s));
            RectangleF R(double x0, double y0, double x1, double y1)
            {
                var a = P(Math.Min(x0, x1), Math.Max(y0, y1));
                return new RectangleF(a.X, a.Y, (float)(Math.Abs(x1 - x0) * s), (float)(Math.Abs(y1 - y0) * s));
            }
            void Fill(Color c, RectangleF r) { using var b = new SolidBrush(c); gr.FillRectangle(b, r); }
            void Outline(Color c, RectangleF r, float width = 1f) { using var p = new Pen(c, width); gr.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); }

            // 끝 구간 + 통로
            Fill(Palette.EndZone, R(g.XMin, g.YMin, 0, g.YMax));
            Fill(Palette.EndZone, R(g.RackLength, g.YMin, g.XMax, g.YMax));
            Fill(Palette.Aisle, R(g.XMin, -g.W_AISLE / 2, g.XMax, g.W_AISLE / 2));

            // 주행 레일 중심선
            using (var rail = new Pen(Color.DimGray, 1f) { DashStyle = DashStyle.Dash })
                gr.DrawLine(rail, P(g.XMin, 0), P(g.XMax, 0));

            // 크레인 (홈 위치)
            double homeX = g.XMin + g.L_END_L / 2;
            double cw = Math.Max(Math.Min(g.L_END_L * 0.5, g.W_AISLE * 0.8), g.P_COL * 0.6) / 2;
            double cd = g.W_AISLE * 0.35;
            Fill(Color.FromArgb(90, 90, 90), R(homeX - cw, -cd, homeX + cw, cd));

            // 랙: bay마다 바닥 단(1단) 셀 코드 색으로 칠한다
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                double yFront = side == Side.L ? -g.W_AISLE / 2 : g.W_AISLE / 2;
                double yBack = side == Side.L ? -(g.W_AISLE / 2 + g.D_RACK) : (g.W_AISLE / 2 + g.D_RACK);

                for (int c = 1; c <= g.N_COL; c++)
                {
                    var r = R((c - 1) * g.P_COL, yFront, c * g.P_COL, yBack);
                    var codes = Enumerable.Range(1, g.N_TIER).Select(t => cfg.GetCell(side, t, c)).ToList();
                    var shown = codes.Contains(CellCode.IO) ? CellCode.IO : codes.Contains(CellCode.P) ? CellCode.P : CellCode.S;
                    Fill(Palette.Of(shown), r);
                    Outline(Color.Gray, r);
                }

                var label = side == Side.L ? "L랙" : "R랙";
                var center = P(g.RackLength / 2, (yFront + yBack) / 2);
                var size = gr.MeasureString(label, Font);
                gr.DrawString(label, Font, Brushes.Black, center.X - size.Width / 2, center.Y - size.Height / 2);
            }

            // 좌·우 붙박이장 (끝 구간, 측면 안쪽으로 랙 깊이만큼)
            using (var cab = new System.Drawing.Drawing2D.HatchBrush(HatchStyle.LightUpwardDiagonal, Color.FromArgb(140, 100, 60), Color.FromArgb(222, 196, 160)))
            {
                foreach (var (f, y0) in new[] { (Side.L, g.YMin), (Side.R, g.YMax - g.D_RACK) })
                {
                    if (g.HasCab(f, CabPos.Left)) gr.FillRectangle(cab, R(g.XMin, y0, 0, y0 + g.D_RACK));
                    if (g.HasCab(f, CabPos.Right)) gr.FillRectangle(cab, R(g.RackLength, y0, g.XMax, y0 + g.D_RACK));
                }
            }

            // 외곽
            Outline(Color.Black, R(g.XMin, g.YMin, g.XMax, g.YMax), 1.5f);

            // 측면 컷팅(개구부): 배치 계산 결과의 컷팅 영역 가로 범위
            if (LayoutData != null)
                using (var open = new Pen(Palette.Opening, 4f))
                    foreach (var (f, c) in LayoutData.Cuts)
                    {
                        double y = f == Side.L ? g.YMin : g.YMax;
                        gr.DrawLine(open, P(c.X0, y), P(c.X1, y));
                    }

            // 끝면 도어
            using (var door = new Pen(Palette.Door, 4f))
            {
                if (cfg.Casing.Any(r => r.Face == CasingFace.END_L && r.Type == CasingType.DOOR))
                    gr.DrawLine(door, P(g.XMin, g.YMin), P(g.XMin, g.YMax));
                if (cfg.Casing.Any(r => r.Face == CasingFace.END_R && r.Type == CasingType.DOOR))
                    gr.DrawLine(door, P(g.XMax, g.YMin), P(g.XMax, g.YMax));
            }

            // 프레임 커버 (평면에서 보이는 기둥 선 커버, 모서리 커버)
            using (var cvr = new SolidBrush(Color.FromArgb(60, 60, 60)))
            {
                foreach (var (f, y) in new[] { (Side.L, g.YMin), (Side.R, g.YMax) })
                {
                    if (!g.CoverCol(f)) continue;
                    float k = Math.Max(3f, (float)(g.WCoverCol(f) * s));
                    for (int i = 0; i <= g.N_COL; i++)
                    {
                        var p = P(i * g.P_COL, y);
                        gr.FillRectangle(cvr, p.X - k / 2, p.Y - 2, k, 4);
                    }
                }
                if (g.COVER_CORNER)
                    foreach (var (x, y) in new[] { (g.XMin, g.YMin), (g.XMax, g.YMin), (g.XMin, g.YMax), (g.XMax, g.YMax) })
                    {
                        var p = P(x, y);
                        gr.FillRectangle(cvr, p.X - 4, p.Y - 4, 8, 8);
                    }
            }

            // 치수
            string dims = $"L {g.TotalLength:0} × W {g.TotalWidth:0} × H {g.RackHeight:0} mm   (빨강 = 개구부, 파랑 = 도어, 검정 = 커버, 갈색 = 붙박이장)";
            gr.DrawString(dims, Font, Brushes.Black, 8, Height - 22);
        }
    }
}
