using System;
using System.Collections.Generic;
using System.Linq;
using StockerGen.Core.Model;

namespace StockerGen.Core.Layout
{
    /// <summary>셀이 정면(X-Z)에서 차지하는 영역. 오프셋을 반영한다.</summary>
    public struct CellBox
    {
        public double X0, X1, Z0, Z1;

        public bool chk_overlap(CellBox o, double eps = 0.5) =>
            X0 < o.X1 - eps && o.X0 < X1 - eps && Z0 < o.Z1 - eps && o.Z0 < Z1 - eps;
    }

    public static class CellGeometry
    {
        public const double Eps = 0.5; // mm

        public static double get_col_x(GlobalParams g, int i) => i * g.P_COL;
        public static double get_tier_z(GlobalParams g, int tier) => g.H_BASE + (tier - 1) * g.P_TIER;

        public static CellBox get_cell_box(StockerConfig cfg, Side side, int tier, int col)
        {
            var g = cfg.Global;
            var off = cfg.get_offset(side, tier, col);
            double dx = off?.DX ?? 0, dz = off?.DZ ?? 0;
            double x0 = get_col_x(g, col - 1) + dx;
            double z0 = get_tier_z(g, tier) + dz;
            return new CellBox { X0 = x0, X1 = x0 + g.P_COL, Z0 = z0, Z1 = z0 + g.P_TIER };
        }

        /// <summary>
        /// 오프셋 셀 때문에 만들지 않을 빔 (bay 1..N_COL, 빔 단 1..N_TIER+1).
        /// 빔 높이가 셀 높이 범위 안쪽(경계 제외)에 있고, bay가 셀 X 범위와 겹치면 제거한다.
        /// </summary>
        public static HashSet<(int bay, int level)> get_removed_beams(StockerConfig cfg, Side side)
        {
            var g = cfg.Global;
            var removed = new HashSet<(int, int)>();
            foreach (var off in cfg.Offsets.Where(o => o.Side == side))
            {
                if (off.Tier < 1 || off.Tier > g.N_TIER || off.Col < 1 || off.Col > g.N_COL) continue;
                if (cfg.get_cell(side, off.Tier, off.Col) == CellCode.E) continue;
                var box = get_cell_box(cfg, side, off.Tier, off.Col);

                for (int level = 1; level <= g.N_TIER + 1; level++)
                {
                    double z = get_tier_z(g, level);
                    if (z <= box.Z0 + Eps || z >= box.Z1 - Eps) continue;
                    for (int bay = 1; bay <= g.N_COL; bay++)
                    {
                        double bx0 = get_col_x(g, bay - 1), bx1 = get_col_x(g, bay);
                        if (bx0 < box.X1 - Eps && box.X0 < bx1 - Eps)
                            removed.Add((bay, level));
                    }
                }
            }
            return removed;
        }
    }
}

namespace StockerGen.Core.Layout
{
    /// <summary>외장 면 위의 사각형 (전역 X, Z, mm).</summary>
    public struct Rect2
    {
        public double X0, X1, Z0, Z1;
        public Rect2(double x0, double x1, double z0, double z1) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; }

        public double W => X1 - X0;
        public double H => Z1 - Z0;

        public bool chk_overlap(Rect2 o, double eps = 0.5) =>
            X0 < o.X1 - eps && o.X0 < X1 - eps && Z0 < o.Z1 - eps && o.Z0 < Z1 - eps;

        public Rect2 get_clip(Rect2 o) =>
            new Rect2(Math.Max(X0, o.X0), Math.Min(X1, o.X1), Math.Max(Z0, o.Z0), Math.Min(Z1, o.Z1));

        public Rect2 get_union(Rect2 o) =>
            new Rect2(Math.Min(X0, o.X0), Math.Max(X1, o.X1), Math.Min(Z0, o.Z0), Math.Max(Z1, o.Z1));

        public override string ToString() => $"X {X0:0}~{X1:0}, Z {Z0:0}~{Z1:0}";
    }

    /// <summary>외장 컷팅 영역 계산과 띠(커버) 자르기.</summary>
    public static class CasingCuts
    {
        /// <summary>
        /// 한 면의 컷팅 영역: 셀 종류별 자동 컷팅 + CASING의 OPEN 규칙.
        /// 맞닿거나 겹치는 영역은 합친다 (예: 붙은 IO 두 칸 → 개구부 하나).
        /// </summary>
        public static List<Rect2> get_cuts(StockerConfig cfg, Side face)
        {
            var g = cfg.Global;
            var list = new List<Rect2>();
            bool hasRack = face == Side.L ? g.HasLeft : g.HasRight;
            if (!hasRack) return list;
            double m = g.OPEN_MARGIN;

            // 1) 셀 종류별 자동 컷팅 (오프셋 반영)
            for (int t = 1; t <= g.N_TIER; t++)
            for (int c = 1; c <= g.N_COL; c++)
            {
                var code = cfg.get_cell(face, t, c);
                if (!g.chk_cut_on(code)) continue;
                var box = CellGeometry.get_cell_box(cfg, face, t, c);
                double w = g.get_cut_w(code) > 0 ? g.get_cut_w(code) : g.P_COL - 2 * m;
                double h = g.get_cut_h(code) > 0 ? g.get_cut_h(code) : g.P_TIER - 2 * m;
                double z0 = box.Z0 + (g.get_cut_h(code) > 0 ? g.get_cut_z(code) : m);
                double cx = (box.X0 + box.X1) / 2;
                list.Add(new Rect2(cx - w / 2, cx + w / 2, z0, z0 + h));
            }

            // 2) CASING의 OPEN 규칙 (열·단 범위, bay마다)
            var cf = face == Side.L ? CasingFace.L : CasingFace.R;
            foreach (var r in cfg.Casing.Where(r => r.Face == cf && r.Type == CasingType.OPEN
                                                    && r.ColFrom != null && r.ColTo != null && r.TierFrom != null && r.TierTo != null))
                for (int c = r.ColFrom.Value; c <= r.ColTo.Value; c++)
                    list.Add(new Rect2(CellGeometry.get_col_x(g, c - 1) + m, CellGeometry.get_col_x(g, c) - m,
                                       CellGeometry.get_tier_z(g, r.TierFrom.Value) + m, CellGeometry.get_tier_z(g, r.TierTo.Value + 1) - m));

            return get_merged(list, 2 * m + 1);
        }

        /// <summary>겹치거나, 같은 높이(또는 같은 폭)로 gap 이하 간격에 붙은 사각형을 합친다.</summary>
        public static List<Rect2> get_merged(List<Rect2> input, double gap)
        {
            var list = new List<Rect2>(input);
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < list.Count && !changed; i++)
                for (int j = i + 1; j < list.Count && !changed; j++)
                {
                    var a = list[i];
                    var b = list[j];
                    bool overlap = a.chk_overlap(b, 0);
                    bool sameRow = Math.Abs(a.Z0 - b.Z0) < 1 && Math.Abs(a.Z1 - b.Z1) < 1 &&
                                   Math.Max(a.X0, b.X0) - Math.Min(a.X1, b.X1) <= gap;
                    bool sameCol = Math.Abs(a.X0 - b.X0) < 1 && Math.Abs(a.X1 - b.X1) < 1 &&
                                   Math.Max(a.Z0, b.Z0) - Math.Min(a.Z1, b.Z1) <= gap;
                    if (overlap || sameRow || sameCol)
                    {
                        list[i] = a.get_union(b);
                        list.RemoveAt(j);
                        changed = true;
                    }
                }
            }
            return list.OrderBy(r => r.Z0).ThenBy(r => r.X0).ToList();
        }

        /// <summary>구간 [a, b]에서 holes를 빼고 남는 구간 (1mm 미만 조각은 버림).</summary>
        public static List<(double a, double b)> get_subtracted(double a, double b, IEnumerable<(double a, double b)> holes)
        {
            var segs = new List<(double a, double b)> { (a, b) };
            foreach (var h in holes.OrderBy(h => h.a))
            {
                var next = new List<(double, double)>();
                foreach (var (sa, sb) in segs)
                {
                    if (h.b <= sa || h.a >= sb) { next.Add((sa, sb)); continue; }
                    if (h.a > sa) next.Add((sa, h.a));
                    if (h.b < sb) next.Add((h.b, sb));
                }
                segs = next;
            }
            return segs.Where(sg => sg.b - sg.a >= 1).ToList();
        }
    }
}
