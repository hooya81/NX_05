using System;
using System.Collections.Generic;
using System.Linq;
using StockerGen.Core.Model;

namespace StockerGen.Core.Layout
{
    /// <summary>
    /// 조건표로부터 모든 컴포넌트의 배치를 계산한다. NX를 쓰지 않으므로 단독으로 테스트할 수 있다.
    ///
    /// 전역 좌표계
    ///   X: 열 진행 방향. x = 0 은 1열 왼쪽 기둥 선.
    ///   Y: 0 = 크레인 통로 중심. 좌측 랙은 -Y, 우측 랙은 +Y.
    ///   Z: 0 = 바닥.
    ///
    /// 템플릿 로컬 규칙 (README의 템플릿 규칙 참고)
    ///   로컬 X = 부품 폭/길이 방향, 로컬 Y = 통로(안쪽) 방향, 로컬 Z = 위.
    ///   좌측 랙은 회전 없음, 우측 랙은 Z축 180° 회전.
    /// </summary>
    public class LayoutBuilder
    {
        private readonly StockerConfig _cfg;
        private readonly GlobalParams _g;
        private readonly LayoutResult _r = new LayoutResult();
        public List<string> Warnings { get; } = new List<string>();

        public LayoutBuilder(StockerConfig cfg)
        {
            _cfg = cfg;
            _g = cfg.Global;
            _cfg.ResolveProfiles(); // 외장 간격(뒤 기둥 돌출) 계산
        }

        public LayoutResult Build()
        {
            AddLayoutExpressions();
            if (_g.HasLeft) BuildRack(Side.L);
            if (_g.HasRight) BuildRack(Side.R);
            BuildCrane();
            BuildCasing();
            return _r;
        }

        // ------------------------------------------------------------------
        // 레이아웃 파트 Expression
        // ------------------------------------------------------------------

        private void AddLayoutExpressions()
        {
            void Num(string n, double v, bool len = true) =>
                _r.LayoutExpressions.Add((n, v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), len, false));
            void Str(string n, string v) => _r.LayoutExpressions.Add((n, v, false, true));

            Num("N_COL", _g.N_COL, false);
            Num("N_TIER", _g.N_TIER, false);
            Num("P_COL", _g.P_COL);
            Num("P_TIER", _g.P_TIER);
            Num("W_AISLE", _g.W_AISLE);
            Num("D_RACK", _g.D_RACK);
            Num("H_BASE", _g.H_BASE);
            Num("H_TOP", _g.H_TOP);
            Num("L_END_L", _g.L_END_L);
            Num("L_END_R", _g.L_END_R);
            Num("H_TOTAL", _g.RackHeight);
            Num("L_TOTAL", _g.TotalLength);
            Num("W_TOTAL", _g.TotalWidth);
            Str("RACK_SIDES", _g.RACK_SIDES.ToString());
            Num("W_AISLE_CLEAR", _cfg.ClearAisle);
        }

        // ------------------------------------------------------------------
        // 랙
        // ------------------------------------------------------------------

        private double ColX(int i) => i * _g.P_COL;                       // i = 0..N_COL (기둥 선)
        private double TierZ(int tier) => _g.H_BASE + (tier - 1) * _g.P_TIER; // tier = 1..N_TIER+1

        private double FrontY(Side s) => s == Side.L ? -_g.W_AISLE / 2 : _g.W_AISLE / 2;
        private double BackY(Side s) => s == Side.L ? -(_g.W_AISLE / 2 + _g.D_RACK) : (_g.W_AISLE / 2 + _g.D_RACK);
        private static Rot SideRot(Side s) => s == Side.L ? Rot.Identity : Rot.RotZ180;
        private static Group SideGroup(Side s) => s == Side.L ? Group.RACK_L : Group.RACK_R;

        /// <summary>bay(1..N_COL)의 "좌하단" X. 우측 랙은 180° 회전이므로 bay 오른쪽 끝이 원점.</summary>
        private double BayOriginX(Side s, int col) => s == Side.L ? ColX(col - 1) : ColX(col);

        private void BuildRack(Side s)
        {
            var grp = SideGroup(s);
            var rot = SideRot(s);
            string sd = s.ToString();

            // 기둥: 열 선마다 앞·뒤 2개. 프로파일(템플릿)은 위치별 지정, 길이만 바꾼다
            for (int i = 0; i <= _g.N_COL; i++)
            {
                foreach (var front in new[] { true, false })
                {
                    var prof = _cfg.ColumnProfile(s, i, front);
                    var column = new Variant(prof.Template, new Dictionary<string, object> { ["L_COL"] = _g.RackHeight });
                    Add(grp, $"{sd}_COL_{(front ? "F" : "B")}_{i:00}", column, new Vec3(ColX(i), front ? FrontY(s) : BackY(s), 0), rot);
                }
            }

            // 가로 빔: 각 단 바닥 + 최상단 위, bay마다 앞·뒤. 양쪽 기둥 폭의 절반씩 짧아진다
            // 오프셋 셀이 단 경계에 걸리면 그 사이 빔은 만들지 않는다
            var removed = CellGeometry.RemovedBeams(_cfg, s);
            if (removed.Count > 0)
                Warnings.Add($"{sd}랙: 셀 오프셋 때문에 가로 빔 {removed.Count * 2}개(앞·뒤)를 만들지 않습니다 - " +
                             string.Join(", ", removed.OrderBy(r => r.level).ThenBy(r => r.bay).Select(r => $"{r.bay}열 {r.level}단 바닥")));

            for (int t = 1; t <= _g.N_TIER + 1; t++)
            for (int c = 1; c <= _g.N_COL; c++)
            {
                if (removed.Contains((c, t))) continue;
                foreach (var front in new[] { true, false })
                {
                    double wl = _cfg.ColumnProfile(s, c - 1, front)?.W ?? 0;
                    double wr = _cfg.ColumnProfile(s, c, front)?.W ?? 0;
                    double len = _g.P_COL - wl / 2 - wr / 2;
                    var prof = _cfg.BeamProfile(s, t, front);
                    var beam = new Variant(prof.Template, new Dictionary<string, object> { ["L_BEAM"] = len });
                    // 좌측 랙: 원점 = 빔 왼쪽 끝, 우측 랙(180°): 원점 = 빔 오른쪽 끝
                    double x = s == Side.L ? ColX(c - 1) + wl / 2 : ColX(c) - wr / 2;
                    Add(grp, $"{sd}_BEAM_{(front ? "F" : "B")}_C{c:00}_T{t:00}", beam, new Vec3(x, front ? FrontY(s) : BackY(s), TierZ(t)), rot);
                }
            }

            // 셀 모듈 + 셀 기준 CSYS
            for (int t = 1; t <= _g.N_TIER; t++)
            for (int c = 1; c <= _g.N_COL; c++)
            {
                // 셀 안쪽 크기: 양옆 기둥 폭의 절반, 앞·뒤 기둥 깊이의 절반씩 줄어든다
                double wl = _cfg.ColumnW(s, c - 1), wr = _cfg.ColumnW(s, c);
                double dF = Math.Max(_cfg.ColumnProfile(s, c - 1, true)?.D ?? 0, _cfg.ColumnProfile(s, c, true)?.D ?? 0);
                double dB = Math.Max(_cfg.ColumnProfile(s, c - 1, false)?.D ?? 0, _cfg.ColumnProfile(s, c, false)?.D ?? 0);
                double wCell = _g.P_COL - wl / 2 - wr / 2;
                double dCell = _g.D_RACK - dF / 2 - dB / 2;

                // 오프셋: 전역 X(열 번호 증가 방향), Z(위). 좌·우 랙 모두 같은 의미
                // 원점 = 셀 좌하단 통로 쪽. 우측 랙(180°)은 bay 오른쪽 끝이 원점
                var off = _cfg.GetOffset(s, t, c);
                double x0 = s == Side.L ? ColX(c - 1) + wl / 2 : ColX(c) - wr / 2;
                double y0 = s == Side.L ? FrontY(s) - dF / 2 : FrontY(s) + dF / 2;
                var origin = new Vec3(x0 + (off?.DX ?? 0), y0, TierZ(t) + (off?.DZ ?? 0));
                string tag = $"{sd}_C{c:00}_T{t:00}";

                _r.Frames.Add(new Frame { Name = "CSYS_" + tag, Origin = origin, Orientation = rot });
                Add(grp, "CELL_" + tag, CellVariant(_cfg.GetCell(s, t, c), wCell, dCell), origin, rot);
            }
        }

        private Variant CellVariant(CellCode code, double wCell, double dCell)
        {
            var p = new Dictionary<string, object> { ["W_CELL"] = wCell, ["D_CELL"] = dCell };
            switch (code)
            {
                case CellCode.P: return new Variant(Templates.CellPurge, p);
                case CellCode.IO:
                    p["PORT_TYPE"] = _g.PORT_TYPE;
                    return new Variant(Templates.CellPort, p);
                case CellCode.E:
                    return new Variant(Templates.CellEmpty, new Dictionary<string, object> { ["W_CELL"] = wCell });
                default: return new Variant(Templates.CellStore, p);
            }
        }

        // ------------------------------------------------------------------
        // 크레인
        // ------------------------------------------------------------------

        private void BuildCrane()
        {
            var rail = new Variant(Templates.Rail, new Dictionary<string, object> { ["L_RAIL"] = _g.TotalLength });
            Add(Group.CRANE, "CRANE_RAIL_LOWER", rail, new Vec3(_g.XMin, 0, 0), Rot.Identity);
            Add(Group.CRANE, "CRANE_RAIL_UPPER", rail, new Vec3(_g.XMin, 0, _g.RackHeight), Rot.RotX180);

            // 홈 위치 = 좌측 끝 구간 중앙
            double homeX = _g.XMin + _g.L_END_L / 2;
            var mast = new Variant(Templates.Mast, new Dictionary<string, object> { ["H_MAST"] = _g.RackHeight });
            Add(Group.CRANE, "CRANE_MAST", mast, new Vec3(homeX, 0, 0), Rot.Identity);
            Add(Group.CRANE, "CRANE_FIX", new Variant(Templates.CraneFix), new Vec3(homeX, 0, 0), Rot.Identity);
        }

        // ------------------------------------------------------------------
        // 외장
        // ------------------------------------------------------------------

        /// <summary>면별 외장 컷팅 영역 (셀 종류별 자동 + OPEN 규칙)</summary>
        private readonly Dictionary<Side, List<Rect2>> _cuts = new Dictionary<Side, List<Rect2>>();

        private void BuildCasing()
        {
            foreach (var f in new[] { Side.L, Side.R })
            {
                _cuts[f] = CasingCuts.Compute(_cfg, f);
                foreach (var c in _cuts[f]) _r.Cuts.Add((f, c));
            }

            BuildCabinets();          // 1) 여유 공간 붙박이장이 먼저 자리를 잡고
            BuildSideFace(CasingFace.L); // 2) 패널·커버는 그 사이에
            BuildSideFace(CasingFace.R);
            BuildEndFace(CasingFace.END_L);
            BuildEndFace(CasingFace.END_R);
            BuildTop();
            BuildFrameCovers();
        }

        // ------------------------------------------------------------------
        // 여유 공간 붙박이장 (측면 L/R)
        //   템플릿 원점은 패널과 같은 기준(바깥 면 좌하단, 로컬 Y = 안쪽).
        //   몸체는 안쪽(로컬 +Y)으로 D_CAB(= 랙 깊이)만큼 들어온다.
        //   좌·우는 전체 높이, 하부·상부는 좌·우 사이 길이.
        // ------------------------------------------------------------------

        private void BuildCabinets()
        {
            foreach (var face in new[] { CasingFace.L, CasingFace.R })
            {
                var f = FaceSide(face);
                string fd = face.ToString();
                double x0 = _g.MidX0(f), x1 = _g.MidX1(f);
                if (_g.HasCab(f, CabPos.Left))
                    AddFaceBox(face, Group.CABINET, $"{fd}_CAB_LEFT", _g.XMin, 0, 0,
                        new Variant(Templates.CabSide, new Dictionary<string, object>
                        {
                            ["W_CAB"] = _g.L_END_L, ["H_CAB"] = _g.RackHeight, ["D_CAB"] = _g.D_RACK, ["POS"] = "XMIN"
                        }));
                if (_g.HasCab(f, CabPos.Right))
                    AddFaceBox(face, Group.CABINET, $"{fd}_CAB_RIGHT", _g.RackLength, _g.XMax, 0,
                        new Variant(Templates.CabSide, new Dictionary<string, object>
                        {
                            ["W_CAB"] = _g.L_END_R, ["H_CAB"] = _g.RackHeight, ["D_CAB"] = _g.D_RACK, ["POS"] = "XMAX"
                        }));
                if (_g.HasCab(f, CabPos.Bottom))
                    AddFaceBox(face, Group.CABINET, $"{fd}_CAB_BOTTOM", x0, x1, 0,
                        new Variant(Templates.CabBottom, new Dictionary<string, object>
                        {
                            ["W_CAB"] = x1 - x0, ["H_CAB"] = _g.H_BASE, ["D_CAB"] = _g.D_RACK
                        }));
                if (_g.HasCab(f, CabPos.Top))
                    AddFaceBox(face, Group.CABINET, $"{fd}_CAB_TOP", x0, x1, _g.RackTopZ,
                        new Variant(Templates.CabTop, new Dictionary<string, object>
                        {
                            ["W_CAB"] = x1 - x0, ["H_CAB"] = _g.H_TOP, ["D_CAB"] = _g.D_RACK
                        }));
            }
        }

        private static Side FaceSide(CasingFace face) => face == CasingFace.R ? Side.R : Side.L;

        /// <summary>
        /// 측면(L/R)에서 전역 X 범위 [x0, x1], 높이 z에 패널 규칙으로 배치한다.
        /// L면은 회전 없음(원점 x0), R면은 Z 180°(원점 x1).
        /// </summary>
        private void AddFaceBox(CasingFace face, Group grp, string name, double x0, double x1, double z, Variant v)
        {
            if (x1 - x0 <= 0) return;
            bool left = face == CasingFace.L;
            if (grp == Group.CABINET && v.Params.TryGetValue("H_CAB", out var hs))
            {
                var box = new Rect2(x0, x1, z, z + double.Parse(hs, System.Globalization.CultureInfo.InvariantCulture));
                foreach (var cut in _cuts[FaceSide(face)].Where(c => c.Overlaps(box)))
                    Warnings.Add($"{name}: 외장 컷팅 영역({cut})과 겹칩니다. 붙박이장은 자르지 않으므로 템플릿이나 셀 위치를 확인하세요.");
            }
            Add(grp, name, v, new Vec3(left ? x0 : x1, left ? _g.YMin : _g.YMax, z), left ? Rot.Identity : Rot.RotZ180);
        }

        // ------------------------------------------------------------------
        // 외장 프레임 커버
        //   템플릿 원점은 패널과 같은 기준(패널 안쪽 면, 로컬 Y = 안쪽)이며
        //   커버 몸체는 패널 두께 바깥(로컬 -Y)에 오도록 템플릿에서 모델링한다.
        // ------------------------------------------------------------------

        private void BuildFrameCovers()
        {
            double h = _g.RackHeight;

            // 1) 측면 기둥 선 커버 (면별 설정, 붙박이장 사이 높이만)
            foreach (var face in new[] { CasingFace.L, CasingFace.R })
            {
                var f = FaceSide(face);
                if (!_g.CoverCol(f)) continue;
                bool left = face == CasingFace.L;
                double y = left ? _g.YMin : _g.YMax;
                var rot = left ? Rot.Identity : Rot.RotZ180;
                var v = new Variant(Templates.CoverCol, new Dictionary<string, object>
                {
                    ["H_CVR"] = _g.MidH(f),
                    ["W_CVR"] = _g.WCoverCol(f)
                });
                double cw = _g.WCoverCol(f);
                for (int i = 0; i <= _g.N_COL; i++)
                {
                    // 끝 구간이 0이면 이 선은 모서리이므로 코너 커버에 맡긴다
                    if (i == 0 && _g.L_END_L <= 0 && _g.COVER_CORNER) continue;
                    if (i == _g.N_COL && _g.L_END_R <= 0 && _g.COVER_CORNER) continue;
                    // 양옆 모두 패널이 없으면 덮을 이음부가 없다
                    bool leftHas = i == 0 ? _g.L_END_L > 0 : SideBayHasPanel(face, i);
                    bool rightHas = i == _g.N_COL ? _g.L_END_R > 0 : SideBayHasPanel(face, i + 1);
                    if (!leftHas && !rightHas) continue;

                    // 컷팅 영역이 커버 폭에 걸리면 그 높이 구간을 비우고 조각으로 나눈다
                    double cx = ColX(i);
                    var strip = new Rect2(cx - cw / 2, cx + cw / 2, _g.MidZ0(f), _g.MidZ1(f));
                    var holes = _cuts[f].Where(c => c.Overlaps(strip)).Select(c => (c.Z0, c.Z1));
                    var segs = CasingCuts.Subtract(strip.Z0, strip.Z1, holes).Where(sg => sg.b - sg.a >= _g.MIN_COVER_PIECE).ToList();
                    for (int k = 0; k < segs.Count; k++)
                    {
                        var (a, b) = segs[k];
                        var sv = segs.Count == 1 && Math.Abs(b - a - _g.MidH(f)) < 1e-6 ? v
                            : new Variant(Templates.CoverCol, new Dictionary<string, object> { ["H_CVR"] = b - a, ["W_CVR"] = cw });
                        string nm = segs.Count == 1 ? $"{face}_CVR_COL_{i:00}" : $"{face}_CVR_COL_{i:00}_{k + 1}";
                        Add(Group.CASING, nm, sv, new Vec3(cx, y, a), rot);
                    }
                }
            }

            // 2) 모서리 커버 (공통): 로컬 +X, +Y 사분면이 스토커 안쪽이 되도록 회전
            if (_g.COVER_CORNER)
            {
                var v = new Variant(Templates.CoverCorner, new Dictionary<string, object> { ["H_CVR"] = h });
                Add(Group.CASING, "CVR_CORNER_LF", v, new Vec3(_g.XMin, _g.YMin, 0), Rot.Identity);
                Add(Group.CASING, "CVR_CORNER_RF", v, new Vec3(_g.XMax, _g.YMin, 0), Rot.RotZ90);
                Add(Group.CASING, "CVR_CORNER_RB", v, new Vec3(_g.XMax, _g.YMax, 0), Rot.RotZ180);
                Add(Group.CASING, "CVR_CORNER_LB", v, new Vec3(_g.XMin, _g.YMax, 0), Rot.RotZm90);
            }

            // 3) 하부 스커트, 4) 상부 트림: 면마다 하나
            //    측면은 하부/상부 붙박이장이 있으면 그 자리를 대신하므로 생략
            foreach (var (face, origin, rot, length) in FaceRuns())
            {
                bool side = face == CasingFace.L || face == CasingFace.R;
                var f = FaceSide(face);
                bool skirt = side ? _g.Skirt(f) && !_g.HasCab(f, CabPos.Bottom) : _g.COVER_SKIRT_END;
                bool trim = side ? _g.Trim(f) && !_g.HasCab(f, CabPos.Top) : _g.COVER_TRIM_END;
                double hs = side ? _g.HSkirt(f) : _g.H_SKIRT_END;
                double ht = side ? _g.HTrim(f) : _g.H_TRIM_END;

                if (skirt) AddStrip(face, $"{face}_CVR_SKIRT", Templates.CoverSkirt, origin, rot, length, 0, hs);
                if (trim) AddStrip(face, $"{face}_CVR_TRIM", Templates.CoverTrim, origin, rot, length, h - ht, ht);
            }
        }

        /// <summary>
        /// 가로 띠(스커트/트림). 측면은 컷팅 영역이 띠 높이에 걸리면 그 가로 구간을 비우고 조각으로 나눈다.
        /// origin/length는 FaceRuns 규칙(L면 = 왼쪽 끝 원점, R면 = 오른쪽 끝 원점).
        /// </summary>
        private void AddStrip(CasingFace face, string name, string template, Vec3 origin, Rot rot, double length, double z, double height)
        {
            bool side = face == CasingFace.L || face == CasingFace.R;
            if (!side)
            {
                Add(Group.CASING, name, new Variant(template, new Dictionary<string, object> { ["L_CVR"] = length, ["H_CVR"] = height }),
                    new Vec3(origin.X, origin.Y, z), rot);
                return;
            }

            bool left = face == CasingFace.L;
            double x0 = left ? origin.X : origin.X - length, x1 = x0 + length;
            var strip = new Rect2(x0, x1, z, z + height);
            var holes = _cuts[FaceSide(face)].Where(c => c.Overlaps(strip)).Select(c => (c.X0, c.X1));
            var segs = CasingCuts.Subtract(x0, x1, holes).Where(sg => sg.b - sg.a >= _g.MIN_COVER_PIECE).ToList();
            for (int k = 0; k < segs.Count; k++)
            {
                var (a, b) = segs[k];
                string nm = segs.Count == 1 && Math.Abs(b - a - length) < 1e-6 ? name : $"{name}_{k + 1}";
                Add(Group.CASING, nm, new Variant(template, new Dictionary<string, object> { ["L_CVR"] = b - a, ["H_CVR"] = height }),
                    new Vec3(left ? a : b, origin.Y, z), rot);
            }
        }

        /// <summary>각 면의 좌하단 원점(패널과 같은 규칙), 회전, 길이. 측면은 좌·우 붙박이장 사이.</summary>
        private IEnumerable<(CasingFace face, Vec3 origin, Rot rot, double length)> FaceRuns()
        {
            yield return (CasingFace.L, new Vec3(_g.MidX0(Side.L), _g.YMin, 0), Rot.Identity, _g.MidX1(Side.L) - _g.MidX0(Side.L));
            yield return (CasingFace.R, new Vec3(_g.MidX1(Side.R), _g.YMax, 0), Rot.RotZ180, _g.MidX1(Side.R) - _g.MidX0(Side.R));

            foreach (var end in new[] { CasingFace.END_L, CasingFace.END_R })
            {
                var rule = _cfg.Casing.LastOrDefault(r => r.Face == end);
                if (rule?.Type == CasingType.NONE || rule?.Type == CasingType.DOOR) continue; // 도어 템플릿이 자체 테두리를 가짐
                yield return end == CasingFace.END_L
                    ? (end, new Vec3(_g.XMin, _g.YMax, 0), Rot.RotZm90, _g.TotalWidth)
                    : (end, new Vec3(_g.XMax, _g.YMin, 0), Rot.RotZ90, _g.TotalWidth);
            }
        }

        private bool SideBayHasPanel(CasingFace face, int col)
        {
            bool hasRack = face == CasingFace.L ? _g.HasLeft : _g.HasRight;
            if (!hasRack) return true; // 랙이 없는 면은 규칙을 무시하고 전부 막힌 패널
            return !_cfg.Casing.Any(r => r.Face == face && r.Type == CasingType.NONE && r.ColFrom <= col && col <= r.ColTo);
        }

        private void BuildSideFace(CasingFace face)
        {
            bool left = face == CasingFace.L;
            string fd = face.ToString();
            bool hasRack = left ? _g.HasLeft : _g.HasRight; // 랙이 없는 면은 CASING 규칙을 무시하고 막힌 벽으로 둔다
            var f = FaceSide(face);
            double z0 = _g.MidZ0(f), z1 = _g.MidZ1(f);

            // 끝 구간 패널 (랙이 없는 크레인 정지 구간). 붙박이장이 있으면 그 자리는 붙박이장
            if (!_g.HasCab(f, CabPos.Left)) AddCutPanel(face, fd + "_PANEL_END_L", _g.XMin, 0, z0, z1);
            if (!_g.HasCab(f, CabPos.Right)) AddCutPanel(face, fd + "_PANEL_END_R", _g.RackLength, _g.XMax, z0, z1);

            for (int c = 1; c <= _g.N_COL; c++)
            {
                if (hasRack && _cfg.Casing.Any(r => r.Face == face && r.Type == CasingType.NONE && r.ColFrom <= c && c <= r.ColTo))
                    continue; // 패널 없음
                AddCutPanel(face, $"{fd}_PANEL_C{c:00}", ColX(c - 1), ColX(c), z0, z1);
            }
        }

        /// <summary>
        /// 측면 패널 하나 [x0,x1] x [z0,z1]. 컷팅 영역이 걸리면 개구부 패널(T_PANEL_OPEN)로 만든다.
        /// 한 패널에 개구부가 여러 개면 개구부 사이 중간 높이에서 패널을 나눠 조각마다 개구부 하나씩 갖게 한다.
        /// 개구부 위치(OPEN_X/OPEN_Z)는 패널 로컬 기준이며, R면(180°)은 로컬 X가 전역 -X다.
        /// </summary>
        private void AddCutPanel(CasingFace face, string name, double x0, double x1, double z0, double z1)
        {
            if (x1 - x0 <= 0 || z1 - z0 <= 0) return;
            bool left = face == CasingFace.L;
            double y = left ? _g.YMin : _g.YMax;
            var rot = left ? Rot.Identity : Rot.RotZ180;
            var panel = new Rect2(x0, x1, z0, z1);

            // 패널에 걸리는 컷팅 → 패널 안으로 자름. 높이가 겹치는(옆으로 나란한) 개구부는 하나로 묶는다
            var holes = _cuts[FaceSide(face)].Where(c => c.Overlaps(panel)).Select(c => c.Clip(panel)).ToList();
            holes = CasingCuts.Merge(holes.Select(h => new Rect2(h.X0, h.X1, h.Z0, h.Z1)).ToList(), 0);
            for (int i = 0; i + 1 < holes.Count; i++)
                if (holes[i + 1].Z0 < holes[i].Z1)
                {
                    Warnings.Add($"{name}: 높이가 겹치는 개구부 두 개를 하나로 합쳤습니다.");
                    holes[i] = holes[i].Union(holes[i + 1]);
                    holes.RemoveAt(i + 1);
                    i--;
                }

            if (holes.Count == 0)
            {
                Add(Group.CASING, name, new Variant(Templates.PanelSide, new Dictionary<string, object>
                {
                    ["W_PANEL"] = x1 - x0,
                    ["H_PANEL"] = z1 - z0
                }), new Vec3(left ? x0 : x1, y, z0), rot);
                return;
            }

            for (int k = 0; k < holes.Count; k++)
            {
                double pz0 = k == 0 ? z0 : (holes[k - 1].Z1 + holes[k].Z0) / 2;
                double pz1 = k == holes.Count - 1 ? z1 : (holes[k].Z1 + holes[k + 1].Z0) / 2;
                var hole = holes[k];
                var v = new Variant(Templates.PanelOpen, new Dictionary<string, object>
                {
                    ["W_PANEL"] = x1 - x0,
                    ["H_PANEL"] = pz1 - pz0,
                    ["OPEN_X"] = left ? hole.X0 - x0 : x1 - hole.X1,
                    ["OPEN_Z"] = hole.Z0 - pz0,
                    ["OPEN_W"] = hole.W,
                    ["OPEN_H"] = hole.H
                });
                string nm = holes.Count == 1 ? name : $"{name}_{(char)('A' + k)}";
                Add(Group.CASING, nm, v, new Vec3(left ? x0 : x1, y, pz0), rot);
            }
        }

        private void BuildEndFace(CasingFace face)
        {
            var rule = _cfg.Casing.LastOrDefault(r => r.Face == face);
            if (rule?.Type == CasingType.NONE) return;

            bool leftEnd = face == CasingFace.END_L;
            // END_L: 안쪽 = +X → Z -90°, 로컬 X는 -Y 방향이므로 원점은 YMax
            // END_R: 안쪽 = -X → Z +90°, 로컬 X는 +Y 방향이므로 원점은 YMin
            var origin = leftEnd ? new Vec3(_g.XMin, _g.YMax, 0) : new Vec3(_g.XMax, _g.YMin, 0);
            var rot = leftEnd ? Rot.RotZm90 : Rot.RotZ90;

            Variant v = rule?.Type == CasingType.DOOR
                ? new Variant(Templates.Door, new Dictionary<string, object>
                {
                    ["W_DOOR"] = _g.TotalWidth,
                    ["H_DOOR"] = _g.RackHeight
                })
                : new Variant(Templates.PanelSide, new Dictionary<string, object>
                {
                    ["W_PANEL"] = _g.TotalWidth,
                    ["H_PANEL"] = _g.RackHeight
                });

            Add(Group.CASING, face + (rule?.Type == CasingType.DOOR ? "_DOOR" : "_PANEL"), v, origin, rot);
        }

        private void BuildTop()
        {
            var rule = _cfg.Casing.LastOrDefault(r => r.Face == CasingFace.TOP);
            if (rule?.Type == CasingType.NONE) return;

            var v = new Variant(Templates.TopCover, new Dictionary<string, object>
            {
                ["L_COVER"] = _g.TotalLength,
                ["W_COVER"] = _g.TotalWidth
            });
            Add(Group.CASING, "TOP_COVER", v, new Vec3(_g.XMin, _g.YMin, _g.RackHeight), Rot.Identity);
        }

        // ------------------------------------------------------------------

        private void Add(Group grp, string name, Variant v, Vec3 origin, Rot rot) =>
            _r.Placements.Add(new Placement
            {
                Group = grp,
                Name = name,
                Variant = v,
                Origin = origin,
                Orientation = rot
            });
    }
}
