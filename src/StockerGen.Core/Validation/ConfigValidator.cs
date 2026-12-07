using System;
using System.Collections.Generic;
using System.Linq;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;

namespace StockerGen.Core.Validation
{
    /// <summary>
    /// 모델 생성 전에 조건표의 논리 오류를 걸러낸다.
    /// Errors가 하나라도 있으면 생성하지 않는다. Warnings는 진행은 하되 알려준다.
    /// </summary>
    public static class ConfigValidator
    {
        public class Result
        {
            public List<string> Errors = new List<string>();
            public List<string> Warnings = new List<string>();
            public bool Ok => Errors.Count == 0;
        }

        public static Result chk_config(StockerConfig cfg)
        {
            var res = new Result();
            var g = cfg.Global;

            if (g.N_COL < 1) res.Errors.Add($"N_COL은 1 이상이어야 합니다 (현재 {g.N_COL}).");
            if (g.N_TIER < 1) res.Errors.Add($"N_TIER는 1 이상이어야 합니다 (현재 {g.N_TIER}).");
            foreach (var (name, v) in new[] {
                         ("P_COL", g.P_COL), ("P_TIER", g.P_TIER), ("W_AISLE", g.W_AISLE),
                         ("D_RACK", g.D_RACK) })
                if (v <= 0) res.Errors.Add($"{name}은(는) 0보다 커야 합니다 (현재 {v}).");

            foreach (var (name, v) in new[] {
                         ("H_BASE", g.H_BASE), ("H_TOP", g.H_TOP),
                         ("L_END_L", g.L_END_L), ("L_END_R", g.L_END_R), ("OPEN_MARGIN", g.OPEN_MARGIN) })
                if (v < 0) res.Errors.Add($"{name}은(는) 음수일 수 없습니다 (현재 {v}).");

            if (g.MIN_P_COL > 0 && g.P_COL < g.MIN_P_COL)
                res.Errors.Add($"P_COL({g.P_COL})이 최소 열 피치 MIN_P_COL({g.MIN_P_COL})보다 작습니다.");
            if (g.MIN_P_TIER > 0 && g.P_TIER < g.MIN_P_TIER)
                res.Errors.Add($"P_TIER({g.P_TIER})가 최소 단 피치 MIN_P_TIER({g.MIN_P_TIER})보다 작습니다. FOUP 높이 + 이송장치 여유를 확인하세요.");

            if (g.OPEN_MARGIN * 2 >= g.P_COL)
                res.Errors.Add($"OPEN_MARGIN({g.OPEN_MARGIN})이 너무 커서 개구부 폭이 0 이하가 됩니다.");

            // 외장 프레임 커버 (면별)
            foreach (var f in new[] { Side.L, Side.R })
            {
                if (g.chk_cover_col(f) && (g.get_w_cover_col(f) <= 0 || g.get_w_cover_col(f) >= g.P_COL))
                    res.Errors.Add($"{f}면 기둥 커버 폭({g.get_w_cover_col(f)})은 0보다 크고 열 피치({g.P_COL})보다 작아야 합니다.");
                if (g.chk_skirt(f) && g.get_h_skirt(f) <= 0) res.Errors.Add($"{f}면 스커트 높이({g.get_h_skirt(f)})는 0보다 커야 합니다.");
                if (g.chk_trim(f) && g.get_h_trim(f) <= 0) res.Errors.Add($"{f}면 트림 높이({g.get_h_trim(f)})는 0보다 커야 합니다.");
                if ((g.chk_skirt(f) ? g.get_h_skirt(f) : 0) + (g.chk_trim(f) ? g.get_h_trim(f) : 0) >= g.RackHeight)
                    res.Errors.Add($"{f}면 스커트 + 트림 높이가 전체 높이 이상입니다.");
            }
            if (g.COVER_SKIRT_END && g.H_SKIRT_END <= 0) res.Errors.Add($"끝면 스커트 높이({g.H_SKIRT_END})는 0보다 커야 합니다.");
            if (g.COVER_TRIM_END && g.H_TRIM_END <= 0) res.Errors.Add($"끝면 트림 높이({g.H_TRIM_END})는 0보다 커야 합니다.");
            if ((g.COVER_SKIRT_END ? g.H_SKIRT_END : 0) + (g.COVER_TRIM_END ? g.H_TRIM_END : 0) >= g.RackHeight)
                res.Errors.Add("끝면 스커트 + 트림 높이가 전체 높이 이상입니다.");

            chk_profiles(cfg, res);

            if (!res.Ok) return res; // 이후 검사는 기본 치수가 유효해야 의미가 있다

            // 붙박이장(두 면 공통): 켰는데 여유가 0이면 안내
            if (g.CAB_LEFT && g.L_END_L <= 0) res.Warnings.Add("좌측 붙박이장을 켰지만 좌측 끝 구간(L_END_L)이 0이라 만들지 않습니다.");
            if (g.CAB_RIGHT && g.L_END_R <= 0) res.Warnings.Add("우측 붙박이장을 켰지만 우측 끝 구간(L_END_R)이 0이라 만들지 않습니다.");
            if (g.CAB_BOTTOM && g.H_BASE <= 0) res.Warnings.Add("하부 붙박이장을 켰지만 1단 바닥 높이(H_BASE)가 0이라 만들지 않습니다.");
            if (g.CAB_TOP && g.H_TOP <= 0) res.Warnings.Add("상부 붙박이장을 켰지만 최상단 위 여유(H_TOP)가 0이라 만들지 않습니다.");

            // 외장 프로파일 (면별 열·단)
            foreach (var f in new[] { Side.L, Side.R })
            {
                int nc = g.get_cas_col(f), nt = g.get_cas_tier(f);
                bool first = f == Side.L;  // 공통 값 오류는 한 번만 표시
                if (nc < 0 || nt < 0) { if (first) res.Errors.Add("외장 열·단 수는 음수일 수 없습니다."); continue; }
                if (nc == 0) continue;
                if (nt < 1) { if (first) res.Errors.Add("외장 열 수를 쓰면 단 수도 1 이상이어야 합니다."); continue; }
                if (first && (g.W_CAS_V <= 0 || g.W_CAS_H <= 0)) res.Errors.Add("외장 프로파일 폭·높이(W_CAS_V, W_CAS_H)는 0보다 커야 합니다.");
                double cw = (g.get_mid_x1(f) - g.get_mid_x0(f) - g.W_CAS_V) / nc - g.W_CAS_V;  // 패널 칸 폭
                double ch = (g.get_mid_z1(f) - g.get_mid_z0(f) - g.W_CAS_H) / nt - g.W_CAS_H;  // 패널 칸 높이
                if (cw <= 0 || ch <= 0) res.Errors.Add($"{f}면 외장 {nc}열 x {nt}단은 너무 촘촘해 패널 칸이 0 이하가 됩니다 (칸 {cw:0} x {ch:0} mm).");
                var face = f == Side.L ? CasingFace.L : CasingFace.R;
                if (cfg.Casing.Any(r => r.Face == face && r.Type == CasingType.NONE))
                    res.Warnings.Add($"{f}면은 외장 프로파일 칸 단위 패널이라 NONE(패널 없음) 규칙을 무시합니다.");
            }

            // 컷팅 크기
            foreach (var code in new[] { CellCode.S, CellCode.P, CellCode.IO })
            {
                if (!g.chk_cut_on(code)) continue;
                if (g.get_cut_w(code) < 0 || g.get_cut_h(code) < 0 || g.get_cut_z(code) < 0)
                    res.Errors.Add($"{code} 셀 외장 컷팅 폭/높이/아래 여유는 음수일 수 없습니다.");
                if (g.get_cut_w(code) > 0 && g.get_cut_w(code) > g.P_COL * 3)
                    res.Warnings.Add($"{code} 셀 외장 컷팅 폭({g.get_cut_w(code):0})이 열 피치의 3배를 넘습니다.");
            }

            // 없는 쪽 랙에 셀 코드가 지정된 경우
            foreach (var side in new[] { Side.L, Side.R })
            {
                bool exists = side == Side.L ? g.HasLeft : g.HasRight;
                if (exists || !cfg.CellMap.TryGetValue(side, out var map)) continue;
                if (map.Cast<CellCode>().Any(c => c != CellCode.S))
                    res.Warnings.Add($"RACK_SIDES={g.RACK_SIDES}인데 CELL_MAP에 {side}랙 지정이 있습니다. 무시합니다.");
            }

            // IO 셀이 하나도 없으면 반입/반출이 불가능
            bool anyIo = new[] { Side.L, Side.R }
                .Where(s => s == Side.L ? g.HasLeft : g.HasRight)
                .Any(s => cfg.CellMap.TryGetValue(s, out var m) && m.Cast<CellCode>().Contains(CellCode.IO));
            if (!anyIo) res.Warnings.Add("입출고 포트(IO) 셀이 하나도 없습니다.");

            // CASING 범위 검사
            foreach (var r in cfg.Casing)
            {
                string at = $"외장(CASING) {r.SourceLine}행";
                switch (r.Face)
                {
                    case CasingFace.L:
                    case CasingFace.R:
                        if (r.Face == CasingFace.L && !g.HasLeft || r.Face == CasingFace.R && !g.HasRight)
                        {
                            res.Warnings.Add($"{at}: {r.Face}면에 랙이 없어 무시합니다.");
                            break;
                        }
                        if (r.Type != CasingType.OPEN && r.Type != CasingType.NONE)
                            res.Errors.Add($"{at}: 측면(L/R)에는 OPEN 또는 NONE만 쓸 수 있습니다.");
                        if (r.ColFrom == null || r.ColTo == null || r.ColFrom < 1 || r.ColTo > g.N_COL || r.ColFrom > r.ColTo)
                            res.Errors.Add($"{at}: COL_FROM~COL_TO가 1~{g.N_COL} 범위가 아닙니다.");
                        if (r.Type == CasingType.OPEN &&
                            (r.TierFrom == null || r.TierTo == null || r.TierFrom < 1 || r.TierTo > g.N_TIER || r.TierFrom > r.TierTo))
                            res.Errors.Add($"{at}: TIER_FROM~TIER_TO가 1~{g.N_TIER} 범위가 아닙니다.");
                        break;

                    case CasingFace.END_L:
                    case CasingFace.END_R:
                        if (r.Type != CasingType.DOOR && r.Type != CasingType.NONE)
                            res.Errors.Add($"{at}: 끝면(END_L/END_R)에는 DOOR 또는 NONE만 쓸 수 있습니다.");
                        break;

                    case CasingFace.TOP:
                        if (r.Type != CasingType.COVER && r.Type != CasingType.NONE)
                            res.Errors.Add($"{at}: 상부(TOP)에는 COVER 또는 NONE만 쓸 수 있습니다.");
                        break;
                }
            }

            // IO 셀 바깥면이 열려 있지 않으면 경고 (IO 자동 컷팅을 끈 경우만)
            foreach (var side in g.CUT_IO ? new Side[0] : new[] { Side.L, Side.R })
            {
                bool exists = side == Side.L ? g.HasLeft : g.HasRight;
                if (!exists) continue;
                var face = side == Side.L ? CasingFace.L : CasingFace.R;
                for (int t = 1; t <= g.N_TIER; t++)
                for (int c = 1; c <= g.N_COL; c++)
                {
                    if (cfg.get_cell(side, t, c) != CellCode.IO) continue;
                    bool open = cfg.Casing.Any(r => r.Face == face && r.Type == CasingType.OPEN
                                                    && r.ColFrom <= c && c <= r.ColTo
                                                    && r.TierFrom <= t && t <= r.TierTo);
                    if (!open)
                        res.Warnings.Add($"{side}랙 {c}열 {t}단은 IO 셀인데 외장 개구부(OPEN)가 지정되지 않았습니다.");
                }
            }

            chk_offsets(cfg, res);
            return res;
        }

        private static void chk_profiles(StockerConfig cfg, Result res)
        {
            var g = cfg.Global;
            cfg.refresh_profiles();
            string get_where(ProfileSpec p) => p.SourceLine > 0 ? $"PROFILE.csv {p.SourceLine}행 {p.Name}" : $"프로파일 {p.Name}";

            foreach (var dup in cfg.Profiles.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1))
                res.Errors.Add($"프로파일 이름 {dup.Key}가 중복됩니다.");
            foreach (var p in cfg.Profiles)
            {
                if (string.IsNullOrWhiteSpace(p.Template)) res.Errors.Add($"{get_where(p)}: 템플릿 파일 이름(TEMPLATE)이 비어 있습니다.");
                if (p.Kind == ProfileKind.COL && (p.W <= 0 || p.D <= 0)) res.Errors.Add($"{get_where(p)}: 기둥 프로파일은 W, D가 0보다 커야 합니다.");
                if (p.Kind == ProfileKind.BEAM && (p.D <= 0 || p.H <= 0)) res.Errors.Add($"{get_where(p)}: 빔 프로파일은 D, H가 0보다 커야 합니다.");
                if (p.Kind == ProfileKind.BEAM && p.H >= g.P_TIER) res.Warnings.Add($"{get_where(p)}: 빔 높이 H({p.H})가 단 피치({g.P_TIER}) 이상입니다.");
            }
            if (!cfg.Profiles.Any(p => p.Kind == ProfileKind.COL)) res.Errors.Add("기둥(COL) 프로파일이 하나도 없습니다.");
            if (!cfg.Profiles.Any(p => p.Kind == ProfileKind.BEAM)) res.Errors.Add("빔(BEAM) 프로파일이 하나도 없습니다.");

            foreach (var side in new[] { Side.L, Side.R })
            foreach (ProfilePos pos in Enum.GetValues(typeof(ProfilePos)))
            {
                var name = cfg.get_assigned_name(side, pos);
                if (name.Length == 0) continue;
                var p = cfg.get_profile(name);
                if (p == null) res.Errors.Add($"{side}랙 {ProfileDefaults.get_label(pos)}: 프로파일 '{name}'이(가) 목록에 없습니다.");
                else if (p.Kind != ProfileDefaults.get_kind(pos)) res.Errors.Add($"{side}랙 {ProfileDefaults.get_label(pos)}: '{name}'은(는) {p.Kind} 프로파일이라 쓸 수 없습니다.");
            }
            if (!res.Ok || g.N_COL < 1 || g.N_TIER < 1) return;

            // 프로파일 크기가 다른 부품에 주는 영향
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L ? !g.HasLeft : !g.HasRight) continue;
                double minW = Enumerable.Range(1, g.N_COL).Min(c => g.P_COL - cfg.get_column_w(side, c - 1) / 2 - cfg.get_column_w(side, c) / 2);
                if (minW <= 0) res.Errors.Add($"{side}랙: 기둥 폭 때문에 셀 안쪽 폭이 0 이하가 됩니다 (열 피치 {g.P_COL}).");
                double depth = g.D_RACK - cfg.get_max_column_d(side, true) / 2 - cfg.get_max_column_d(side, false) / 2;
                if (depth <= 0) res.Errors.Add($"{side}랙: 앞·뒤 기둥 깊이 때문에 셀 안쪽 깊이가 0 이하가 됩니다 (랙 깊이 {g.D_RACK}).");
            }
            if (cfg.ClearAisle <= 0)
                res.Errors.Add($"앞 기둥이 통로로 튀어나와 남는 크레인 통로 폭이 0 이하입니다 (통로 {g.W_AISLE}, 남는 폭 {cfg.ClearAisle:0}).");
        }

        private static void chk_offsets(StockerConfig cfg, Result res)
        {
            var g = cfg.Global;
            double eps = CellGeometry.Eps;
            double topZ = g.H_BASE + g.N_TIER * g.P_TIER;
            bool anyDx = false;

            foreach (var o in cfg.Offsets)
            {
                string at = $"{o.Side}랙 {o.Col}열 {o.Tier}단 오프셋";
                if (o.Tier < 1 || o.Tier > g.N_TIER || o.Col < 1 || o.Col > g.N_COL)
                {
                    res.Errors.Add($"{at}: 셀 범위(1~{g.N_COL}열, 1~{g.N_TIER}단)를 벗어난 칸입니다.");
                    continue;
                }
                bool exists = o.Side == Side.L ? g.HasLeft : g.HasRight;
                if (!exists) { res.Warnings.Add($"{at}: 이 쪽 랙이 없어 무시합니다."); continue; }
                if (cfg.get_cell(o.Side, o.Tier, o.Col) == CellCode.E)
                {
                    res.Warnings.Add($"{at}: 빈 칸(E)이라 오프셋이 의미 없습니다.");
                    continue;
                }

                var b = CellGeometry.get_cell_box(cfg, o.Side, o.Tier, o.Col);
                if (b.X0 < -eps || b.X1 > g.RackLength + eps)
                    res.Errors.Add($"{at}: ΔX {o.DX:0.#}mm 때문에 셀이 랙 좌우 범위(0~{g.RackLength:0}mm)를 벗어납니다.");
                if (b.Z0 < -eps || b.Z1 > topZ + eps)
                    res.Errors.Add($"{at}: ΔZ {o.DZ:0.#}mm 때문에 셀이 랙 높이 범위(0~{topZ:0}mm)를 벗어납니다.");
                if (Math.Abs(o.DX) > eps) anyDx = true;
            }

            if (anyDx)
                res.Warnings.Add("열 방향(ΔX) 오프셋 셀이 있습니다. 기둥은 그대로 두므로 기둥과 간섭하지 않는지 템플릿 형상을 확인하세요.");

            // 오프셋 셀과 다른 셀이 겹치는지 (빈 칸 제외)
            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                var moved = cfg.Offsets.Where(o => o.Side == side && o.Tier >= 1 && o.Tier <= g.N_TIER && o.Col >= 1 && o.Col <= g.N_COL
                                                   && cfg.get_cell(side, o.Tier, o.Col) != CellCode.E).ToList();
                var reported = new HashSet<string>();
                foreach (var o in moved)
                {
                    var box = CellGeometry.get_cell_box(cfg, side, o.Tier, o.Col);
                    for (int t = 1; t <= g.N_TIER; t++)
                    for (int c = 1; c <= g.N_COL; c++)
                    {
                        if (t == o.Tier && c == o.Col) continue;
                        if (cfg.get_cell(side, t, c) == CellCode.E) continue;
                        if (!box.chk_overlap(CellGeometry.get_cell_box(cfg, side, t, c))) continue;

                        var a = (o.Tier, o.Col);
                        var key = string.Join("|", new[] { $"{a.Tier}-{a.Col}", $"{t}-{c}" }.OrderBy(x => x));
                        if (reported.Add(key))
                            res.Warnings.Add($"{side}랙 {o.Col}열 {o.Tier}단(오프셋)과 {c}열 {t}단 셀이 겹칩니다. 겹치는 칸을 빈 칸(E)으로 바꾸거나 오프셋을 줄이세요.");
                    }
                }
            }
        }
    }
}
