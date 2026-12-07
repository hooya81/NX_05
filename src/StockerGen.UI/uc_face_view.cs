using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;

namespace StockerGen.UI
{
    /// <summary>
    /// 측면 외장 정면도 (바깥에서 본 L면 또는 R면). 배치 계산 결과를 그대로 그린다.
    /// 붙박이장(갈색) → 패널(회색, 개구부 빨강) → 커버류(진회색) 순서로 겹쳐 그린다.
    /// 가로축은 전역 X (1열 쪽이 왼쪽). 셀 배치 탭과 같은 방향이다.
    /// </summary>
    internal class uc_face_view : Control
    {
        public StockerConfig Config { get; set; }
        public LayoutResult LayoutData { get; set; }
        public CasingFace Face { get; set; } = CasingFace.L;

        private static readonly Color CabFill = Color.FromArgb(222, 196, 160);
        private static readonly Color CabLine = Color.FromArgb(140, 100, 60);
        private static readonly Color PanelFill = Color.FromArgb(236, 238, 241);
        private static readonly Color CoverFill = Color.FromArgb(80, 80, 80);

        public uc_face_view()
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
            if (LayoutData == null)
            {
                gr.DrawString("오류를 고치면 외장 정면도가 표시됩니다.", Font, Brushes.Gray, 10, 10);
                return;
            }
            var g = cfg.Global;
            gr.SmoothingMode = SmoothingMode.AntiAlias;

            const float left = 12, right = 12, top = 12, bottom = 40;
            double w = g.TotalLength, h = g.RackHeight;
            float s = (float)Math.Min((Width - left - right) / w, (Height - top - bottom) / h);
            if (s <= 0) return;
            float ox = (float)((Width - w * s) / 2);
            float baseY = top + (float)(h * s);

            RectangleF get_rect(double x0, double z0, double ww, double hh) =>
                new RectangleF(ox + (float)((x0 - g.XMin) * s), baseY - (float)((z0 + hh) * s), (float)(ww * s), (float)(hh * s));

            string fd = Face.ToString();
            bool leftFace = Face == CasingFace.L;
            var items = LayoutData.Placements
                .Where(p => (p.Group == Group.CABINET || p.Group == Group.CASING) && p.Name.StartsWith(fd + "_"))
                .ToList();

            // 면 위 박스의 전역 X 시작점: L면은 원점이 왼쪽 끝, R면(180°)은 원점이 오른쪽 끝
            double get_x0(Placement p, double width) => leftFace ? p.Origin.X : p.Origin.X - width;
            double get_param(Placement p, string key) =>
                p.Variant.Params.TryGetValue(key, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : 0;

            // 외곽
            gr.DrawRectangle(Pens.Black, ox, top, (float)(w * s), (float)(h * s));

            // 1) 붙박이장
            using (var cabBrush = new HatchBrush(HatchStyle.LightUpwardDiagonal, CabLine, CabFill))
            using (var cabPen = new Pen(CabLine, 1.5f))
                foreach (var p in items.Where(p => p.Group == Group.CABINET))
                {
                    double cw = get_param(p, "W_CAB"), ch = get_param(p, "H_CAB");
                    var r = get_rect(get_x0(p, cw), p.Origin.Z, cw, ch);
                    gr.FillRectangle(cabBrush, r);
                    gr.DrawRectangle(cabPen, r.X, r.Y, r.Width, r.Height);
                    if (!draw_label(gr, r, $"붙박이장 {cw:0}×{ch:0}")) draw_label(gr, r, $"{cw:0}×{ch:0}");
                }

            // 2) 패널 + 개구부
            using (var panelBrush = new SolidBrush(PanelFill))
            using (var openBrush = new SolidBrush(Color.White))
            using (var openPen = new Pen(Palette.Opening, 2f))
                foreach (var p in items.Where(p => p.Name.Contains("_PANEL_")))
                {
                    double pw = get_param(p, "W_PANEL"), ph = get_param(p, "H_PANEL");
                    double x0 = get_x0(p, pw);
                    var r = get_rect(x0, p.Origin.Z, pw, ph);
                    gr.FillRectangle(panelBrush, r);
                    gr.DrawRectangle(Pens.Silver, r.X, r.Y, r.Width, r.Height);

                    if (p.Variant.Template == Templates.PanelOpen)
                    {
                        double oxL = get_param(p, "OPEN_X"), oz = get_param(p, "OPEN_Z"), ow = get_param(p, "OPEN_W"), oh = get_param(p, "OPEN_H");
                        // R면은 로컬 X가 전역 -X: 로컬 [oxL, oxL+ow] → 전역 [x1-oxL-ow, x1-oxL]
                        double gx = leftFace ? x0 + oxL : x0 + pw - oxL - ow;
                        var o = get_rect(gx, p.Origin.Z + oz, ow, oh);
                        gr.FillRectangle(openBrush, o);
                        gr.DrawRectangle(openPen, o.X, o.Y, o.Width, o.Height);
                    }
                }

            // 3) 커버류
            using (var cover = new SolidBrush(CoverFill))
                foreach (var p in items.Where(p => p.Name.Contains("_CVR_")))
                {
                    if (p.Variant.Template == Templates.CoverCol)
                    {
                        double cw = get_param(p, "W_CVR"), ch = get_param(p, "H_CVR");
                        gr.FillRectangle(cover, get_rect(p.Origin.X - cw / 2, p.Origin.Z, cw, ch));
                    }
                    else
                    {
                        double len = get_param(p, "L_CVR"), ch = get_param(p, "H_CVR");
                        gr.FillRectangle(cover, get_rect(get_x0(p, len), p.Origin.Z, len, ch));
                    }
                }

            // 외장 프로파일: 실제로는 패널 안쪽에 있지만 보이도록 커버 위에 그린다 (세로 = 폭 중심 원점, 가로 = 끝 원점·높이 중심)
            using (var cas = new SolidBrush(Color.FromArgb(200, 70, 90, 200)))
                foreach (var p in items.Where(p => p.Name.Contains("_CAS_")))
                {
                    double len = get_param(p, "L_PRF"), pw = get_param(p, "W_PRF");
                    var r = p.Variant.Template == Templates.CasV
                        ? get_rect(p.Origin.X - pw / 2, p.Origin.Z, pw, len)
                        : get_rect(get_x0(p, len), p.Origin.Z - pw / 2, len, pw);
                    gr.FillRectangle(cas, r);
                }

            // 컷팅 영역 (셀 종류별 자동 + OPEN). 커버가 이 영역에서 잘린 것을 확인할 수 있다
            using (var cutPen = new Pen(Palette.Opening, 1.5f) { DashStyle = DashStyle.Dash })
                foreach (var (f, c) in LayoutData.Cuts)
                    if ((f == Side.L) == leftFace)
                    {
                        var r = get_rect(c.X0, c.Z0, c.W, c.H);
                        gr.DrawRectangle(cutPen, r.X, r.Y, r.Width, r.Height);
                    }

            // 모서리 커버 (이 면의 양 끝)
            if (g.COVER_CORNER)
                using (var cover = new SolidBrush(CoverFill))
                {
                    double cw = Math.Max(g.get_w_cover_col(Face == CasingFace.R ? Side.R : Side.L), 40);
                    gr.FillRectangle(cover, get_rect(g.XMin, 0, cw / 2, h));
                    gr.FillRectangle(cover, get_rect(g.XMax - cw / 2, 0, cw / 2, h));
                }

            string caption = $"{fd}면 외장 정면도 (가로 = 열 방향, 1열 쪽이 왼쪽)   갈색 빗금 = 붙박이장, 회색 = 패널, 빨강 = 개구부/컷팅, 파랑 = 외장 프로파일, 검정 = 커버";
            gr.DrawString(caption, Font, Brushes.Black, 4, Height - 20);
        }

        /// <summary>칸 안에 들어가면 가운데에 쓰고 true. 안 들어가면 false.</summary>
        private bool draw_label(Graphics gr, RectangleF r, string text)
        {
            var sz = gr.MeasureString(text, Font);
            if (sz.Width + 4 > r.Width || sz.Height + 2 > r.Height) return false;
            gr.DrawString(text, Font, Brushes.Black, r.X + (r.Width - sz.Width) / 2, r.Y + (r.Height - sz.Height) / 2);
            return true;
        }
    }
}
