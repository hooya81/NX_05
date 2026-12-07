using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace StockerGen.Core.Layout
{
    /// <summary>Expression 종류.</summary>
    public enum ExprKind { Length, Number, String }

    /// <summary>템플릿 Expression 하나 (이름, 기본값, 종류).</summary>
    public class ExprSpec
    {
        public string Name;
        public string Default;
        public ExprKind Kind;

        public ExprSpec(string name, string def, ExprKind kind = ExprKind.Length)
        {
            Name = name;
            Default = def;
            Kind = kind;
        }
    }

    /// <summary>
    /// 블록 형상 하나. 원점(X,Y,Z)과 길이(LX,LY,LZ)는 Expression 식(예: "-PANEL_T", "OPEN_W").
    /// Subtract = true면 첫 번째 블록(본체)에서 뺀다 (개구부 등).
    /// </summary>
    public class BoxSpec
    {
        public string Name;
        public string X, Y, Z, LX, LY, LZ;
        public bool Subtract;

        public BoxSpec(string name, string x, string y, string z, string lx, string ly, string lz, bool subtract = false)
        {
            Name = name; X = x; Y = y; Z = z; LX = lx; LY = ly; LZ = lz; Subtract = subtract;
        }

        public IEnumerable<string> Formulas => new[] { X, Y, Z, LX, LY, LZ };
    }

    /// <summary>템플릿 파트 정의.</summary>
    public class TemplateSpec
    {
        public string Name;
        public string Description;

        /// <summary>배치 프로그램이 변형마다 값을 넣는 Expression. 이름이 LayoutBuilder와 정확히 같아야 한다.</summary>
        public List<ExprSpec> Inputs = new List<ExprSpec>();

        /// <summary>형상용 고정 치수 (판 두께 등). 템플릿에서 직접 고쳐 쓴다.</summary>
        public List<ExprSpec> Internal = new List<ExprSpec>();

        public List<BoxSpec> Boxes = new List<BoxSpec>();

        public IEnumerable<ExprSpec> AllExpressions => Inputs.Concat(Internal);
    }

    /// <summary>
    /// 모든 템플릿의 정의. NX의 템플릿 생성 도구(StockerGen.TemplateGen)가 이 정의대로 파트를 만든다.
    ///
    /// 공통 좌표 규칙 (README "템플릿 규칙"과 같음)
    ///   절대 원점 = 조립 기준점. 로컬 X = 폭/길이, 로컬 Y = 안쪽(통로 쪽), 로컬 Z = 위.
    ///   외장 기준면(y = 0) = 패널 안쪽 면. 패널은 바깥(-Y)으로 PANEL_T, 커버는 그 바깥에 CVR_T.
    ///   붙박이장은 패널 바깥면(y = -PANEL_T)에서 안쪽(+Y)으로 D_CAB.
    /// 형상은 자리 표시용 단순 블록이다. 실제 비표준 형상은 템플릿에서 직접 다듬는다.
    /// </summary>
    public static class TemplateCatalog
    {
        private static ExprSpec make_length(string n, double v) => new ExprSpec(n, v.ToString(System.Globalization.CultureInfo.InvariantCulture));
        private static ExprSpec make_string(string n, string v) => new ExprSpec(n, v, ExprKind.String);

        public static readonly List<TemplateSpec> All = make_all();

        public static TemplateSpec get_spec(string name) => All.FirstOrDefault(t => t.Name == name);

        private static List<TemplateSpec> make_all()
        {
            var list = new List<TemplateSpec>();
            TemplateSpec add_template(string name, string desc)
            {
                var t = new TemplateSpec { Name = name, Description = desc };
                list.Add(t);
                return t;
            }

            // ---- 어셈블리 / 레이아웃 (형상 없음) ----
            add_template(Templates.Assy, "빈 어셈블리 (최상위, 서브 ASY 공용)");
            add_template(Templates.Layout, "레이아웃 파트 (상위 변수와 셀 CSYS는 생성 프로그램이 만든다)");

            // ---- 랙 프레임 ----
            var col = add_template(Templates.Column, "기본 기둥(COL_STD). 원점 = 기둥 하단 중심. 다른 프로파일은 이 파일을 복사해 단면만 바꾼다");
            col.Inputs.Add(make_length("L_COL", 4500));
            col.Internal.Add(make_length("COL_W", 60));
            col.Boxes.Add(new BoxSpec("COLUMN", "-COL_W/2", "-COL_W/2", "0", "COL_W", "COL_W", "L_COL"));

            var beam = add_template(Templates.Beam, "기본 빔(BEAM_STD). 원점 = 빔 좌측 끝, 윗면이 단 바닥 높이. 다른 프로파일은 이 파일을 복사해 단면만 바꾼다");
            beam.Inputs.Add(make_length("L_BEAM", 500));
            beam.Internal.AddRange(new[] { make_length("BEAM_D", 40), make_length("BEAM_H", 40) });
            beam.Boxes.Add(new BoxSpec("BEAM", "0", "-BEAM_D/2", "-BEAM_H", "L_BEAM", "BEAM_D", "BEAM_H"));

            // ---- 셀 ----
            void add_shelf(TemplateSpec t)
            {
                t.Internal.AddRange(new[] { make_length("SHELF_T", 8), make_length("SHELF_GAP", 30), make_length("SHELF_FRONT", 20) });
                t.Boxes.Add(new BoxSpec("SHELF", "SHELF_GAP", "-D_CELL+SHELF_FRONT", "0",
                                        "W_CELL-2*SHELF_GAP", "D_CELL-2*SHELF_FRONT", "SHELF_T"));
            }

            var store = add_template(Templates.CellStore, "보관 선반. 원점 = 셀 좌하단, 통로 쪽 면");
            store.Inputs.AddRange(new[] { make_length("W_CELL", 500), make_length("D_CELL", 600) });
            add_shelf(store);

            var purge = add_template(Templates.CellPurge, "퍼지 선반. 보관 선반 + 뒤쪽 퍼지 유닛 자리");
            purge.Inputs.AddRange(new[] { make_length("W_CELL", 500), make_length("D_CELL", 600) });
            add_shelf(purge);
            purge.Internal.AddRange(new[] { make_length("PURGE_W", 100), make_length("PURGE_D", 60), make_length("PURGE_H", 40) });
            purge.Boxes.Add(new BoxSpec("PURGE_UNIT", "W_CELL/2-PURGE_W/2", "-D_CELL+SHELF_FRONT", "SHELF_T",
                                        "PURGE_W", "PURGE_D", "PURGE_H"));

            var port = add_template(Templates.CellPort, "입출고 포트. 선반 + 양쪽 가이드");
            port.Inputs.AddRange(new[] { make_length("W_CELL", 500), make_length("D_CELL", 600), make_string("PORT_TYPE", "OHT") });
            add_shelf(port);
            port.Internal.AddRange(new[] { make_length("GUIDE_W", 20), make_length("GUIDE_H", 60) });
            port.Boxes.Add(new BoxSpec("GUIDE_L", "SHELF_GAP", "-D_CELL+SHELF_FRONT", "SHELF_T",
                                       "GUIDE_W", "D_CELL-2*SHELF_FRONT", "GUIDE_H"));
            port.Boxes.Add(new BoxSpec("GUIDE_R", "W_CELL-SHELF_GAP-GUIDE_W", "-D_CELL+SHELF_FRONT", "SHELF_T",
                                       "GUIDE_W", "D_CELL-2*SHELF_FRONT", "GUIDE_H"));

            var empty = add_template(Templates.CellEmpty, "빈 칸 (보강 바)");
            empty.Inputs.Add(make_length("W_CELL", 500));
            empty.Internal.Add(make_length("BRACE", 20));
            empty.Boxes.Add(new BoxSpec("BRACE", "0", "-BRACE", "0", "W_CELL", "BRACE", "BRACE"));

            // ---- 크레인 ----
            var rail = add_template(Templates.Rail, "주행 레일. 원점 = 레일 시작점 중심");
            rail.Inputs.Add(make_length("L_RAIL", 7400));
            rail.Internal.AddRange(new[] { make_length("RAIL_W", 80), make_length("RAIL_H", 60) });
            rail.Boxes.Add(new BoxSpec("RAIL", "0", "-RAIL_W/2", "0", "L_RAIL", "RAIL_W", "RAIL_H"));

            var mast = add_template(Templates.Mast, "마스트. 원점 = 마스트 하단 중심");
            mast.Inputs.Add(make_length("H_MAST", 4500));
            mast.Internal.AddRange(new[] { make_length("MAST_W", 200), make_length("MAST_D", 300) });
            mast.Boxes.Add(new BoxSpec("MAST", "-MAST_W/2", "-MAST_D/2", "0", "MAST_W", "MAST_D", "H_MAST"));

            var fix = add_template(Templates.CraneFix, "주행부·캐리지 (고정 형상)");
            fix.Internal.AddRange(new[] { make_length("CAR_L", 900), make_length("CAR_W", 600), make_length("CAR_H", 250), make_length("CAR_Z", 60) });
            fix.Boxes.Add(new BoxSpec("CARRIAGE", "-CAR_L/2", "-CAR_W/2", "CAR_Z", "CAR_L", "CAR_W", "CAR_H"));

            // ---- 외장 패널 / 도어 / 상부 커버 ----
            var panel = add_template(Templates.PanelSide, "막힌 패널. 원점 = 패널 좌하단, 안쪽 면");
            panel.Inputs.AddRange(new[] { make_length("W_PANEL", 500), make_length("H_PANEL", 3600) });
            panel.Internal.Add(make_length("PANEL_T", 20));
            panel.Boxes.Add(new BoxSpec("PANEL", "0", "-PANEL_T", "0", "W_PANEL", "PANEL_T", "H_PANEL"));

            var open = add_template(Templates.PanelOpen, "개구부 패널. OPEN_X/OPEN_Z = 개구부 좌하단 (패널 로컬)");
            open.Inputs.AddRange(new[]
            {
                make_length("W_PANEL", 500), make_length("H_PANEL", 3600),
                make_length("OPEN_X", 20), make_length("OPEN_Z", 20), make_length("OPEN_W", 460), make_length("OPEN_H", 410)
            });
            open.Internal.Add(make_length("PANEL_T", 20));
            open.Boxes.Add(new BoxSpec("PANEL", "0", "-PANEL_T", "0", "W_PANEL", "PANEL_T", "H_PANEL"));
            open.Boxes.Add(new BoxSpec("OPENING", "OPEN_X", "-PANEL_T-1", "OPEN_Z", "OPEN_W", "PANEL_T+2", "OPEN_H", subtract: true));

            var door = add_template(Templates.Door, "끝면 도어. 원점 = 끝면 좌하단, 안쪽 면");
            door.Inputs.AddRange(new[] { make_length("W_DOOR", 2100), make_length("H_DOOR", 4500) });
            door.Internal.AddRange(new[] { make_length("PANEL_T", 20), make_length("HANDLE_OFF", 150) });
            door.Boxes.Add(new BoxSpec("DOOR", "0", "-PANEL_T", "0", "W_DOOR", "PANEL_T", "H_DOOR"));
            door.Boxes.Add(new BoxSpec("HANDLE", "W_DOOR/2+HANDLE_OFF", "-PANEL_T-40", "H_DOOR/2-100", "30", "40", "200"));

            var top = add_template(Templates.TopCover, "상부 커버. 원점 = 좌측 앞 하단 (X = 길이, Y = 폭)");
            top.Inputs.AddRange(new[] { make_length("L_COVER", 7400), make_length("W_COVER", 2100) });
            top.Internal.Add(make_length("COVER_T", 10));
            top.Boxes.Add(new BoxSpec("TOP_COVER", "0", "0", "0", "L_COVER", "W_COVER", "COVER_T"));

            // ---- 붙박이장 ----
            void add_cabinet(TemplateSpec t)
            {
                t.Internal.Add(make_length("PANEL_T", 20));
                t.Boxes.Add(new BoxSpec("CABINET", "0", "-PANEL_T", "0", "W_CAB", "D_CAB", "H_CAB"));
            }
            var cabSide = add_template(Templates.CabSide, "좌·우 끝 구간 붙박이장. POS = XMIN/XMAX");
            cabSide.Inputs.AddRange(new[] { make_length("W_CAB", 1200), make_length("H_CAB", 4500), make_length("D_CAB", 600), make_string("POS", "XMIN") });
            add_cabinet(cabSide);
            var cabBottom = add_template(Templates.CabBottom, "1단 아래 붙박이장");
            cabBottom.Inputs.AddRange(new[] { make_length("W_CAB", 5000), make_length("H_CAB", 400), make_length("D_CAB", 600) });
            add_cabinet(cabBottom);
            var cabTop = add_template(Templates.CabTop, "최상단 위 붙박이장");
            cabTop.Inputs.AddRange(new[] { make_length("W_CAB", 5000), make_length("H_CAB", 500), make_length("D_CAB", 600) });
            add_cabinet(cabTop);

            // ---- 외장 프로파일 ----
            var casV = add_template(Templates.CasV, "외장 세로 프로파일. 원점 = 폭 중심 하단, 패널 안쪽 면 (몸체는 안쪽 +Y)");
            casV.Inputs.AddRange(new[] { make_length("L_PRF", 3600), make_length("W_PRF", 40) });
            casV.Internal.Add(make_length("CAS_D", 40));
            casV.Boxes.Add(new BoxSpec("CAS_V", "-W_PRF/2", "0", "0", "W_PRF", "CAS_D", "L_PRF"));

            var casH = add_template(Templates.CasH, "외장 가로 프로파일. 원점 = 왼쪽 끝 높이 중심, 패널 안쪽 면 (몸체는 안쪽 +Y)");
            casH.Inputs.AddRange(new[] { make_length("L_PRF", 1000), make_length("W_PRF", 40) });
            casH.Internal.Add(make_length("CAS_D", 40));
            casH.Boxes.Add(new BoxSpec("CAS_H", "0", "0", "-W_PRF/2", "L_PRF", "CAS_D", "W_PRF"));

            // ---- 프레임 커버 ----
            var cvrCol = add_template(Templates.CoverCol, "기둥 선 커버. 원점 = 커버 중심선 하단, 패널 안쪽 면");
            cvrCol.Inputs.AddRange(new[] { make_length("H_CVR", 3600), make_length("W_CVR", 80) });
            cvrCol.Internal.AddRange(new[] { make_length("PANEL_T", 20), make_length("CVR_T", 15) });
            cvrCol.Boxes.Add(new BoxSpec("COVER", "-W_CVR/2", "-PANEL_T-CVR_T", "0", "W_CVR", "CVR_T", "H_CVR"));

            var corner = add_template(Templates.CoverCorner, "모서리 커버. 로컬 +X, +Y 사분면이 안쪽");
            corner.Inputs.Add(make_length("H_CVR", 4500));
            corner.Internal.AddRange(new[] { make_length("PANEL_T", 20), make_length("CNR_L", 100), make_length("CNR_T", 15) });
            corner.Boxes.Add(new BoxSpec("LEG_X", "-PANEL_T-CNR_T", "-PANEL_T-CNR_T", "0", "CNR_L+PANEL_T+CNR_T", "CNR_T", "H_CVR"));
            corner.Boxes.Add(new BoxSpec("LEG_Y", "-PANEL_T-CNR_T", "-PANEL_T-CNR_T", "0", "CNR_T", "CNR_L+PANEL_T+CNR_T", "H_CVR"));

            foreach (var (name, desc) in new[] { (Templates.CoverSkirt, "하부 스커트. 원점 = 좌하단, 패널 안쪽 면"),
                                                 (Templates.CoverTrim, "상부 트림. 원점 = 트림 좌하단, 패널 안쪽 면") })
            {
                var t = add_template(name, desc);
                t.Inputs.AddRange(new[] { make_length("L_CVR", 5000), make_length("H_CVR", 100) });
                t.Internal.AddRange(new[] { make_length("PANEL_T", 20), make_length("CVR_T", 15) });
                t.Boxes.Add(new BoxSpec("COVER", "0", "-PANEL_T-CVR_T", "0", "L_CVR", "CVR_T", "H_CVR"));
            }

            return list;
        }

        // ------------------------------------------------------------------
        // 정합성 검사 (NX 없이 실행 가능)
        // ------------------------------------------------------------------

        private static readonly Regex Ident = new Regex(@"[A-Za-z_][A-Za-z0-9_]*");

        /// <summary>
        /// 1) 모든 Templates.All에 정의가 있는지
        /// 2) 블록 식에 쓴 이름이 그 템플릿 Expression에 있는지
        /// 3) 배치 결과가 넘기는 Expression이 템플릿 Inputs에 모두 있는지
        /// </summary>
        public static List<string> chk_all(LayoutResult layout = null)
        {
            var problems = new List<string>();

            foreach (var name in Templates.All)
                if (get_spec(name) == null) problems.Add($"{name}: 템플릿 정의가 없습니다.");

            foreach (var t in All)
            {
                var names = new HashSet<string>(t.AllExpressions.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
                var dup = t.AllExpressions.GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1);
                foreach (var d in dup) problems.Add($"{t.Name}: Expression {d.Key}가 중복 정의되었습니다.");

                foreach (var b in t.Boxes)
                foreach (var f in b.Formulas)
                foreach (Match m in Ident.Matches(f))
                    if (!names.Contains(m.Value))
                        problems.Add($"{t.Name}/{b.Name}: 식 '{f}'의 {m.Value}가 Expression에 없습니다.");

                if (t.Boxes.Count > 0 && t.Boxes[0].Subtract)
                    problems.Add($"{t.Name}: 첫 블록은 본체여야 합니다 (빼기 불가).");
            }

            if (layout != null)
            {
                foreach (var v in layout.DistinctVariants)
                {
                    var t = get_spec(v.Template);
                    if (t == null) continue; // 사용자가 만든 프로파일 템플릿 (L_COL / L_BEAM만 받음)
                    var inputs = new HashSet<string>(t.Inputs.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
                    foreach (var key in v.Params.Keys)
                        if (!inputs.Contains(key))
                            problems.Add($"{v.Template}: 배치 프로그램이 넘기는 {key}가 템플릿 Inputs에 없습니다.");
                }
            }

            return problems.Distinct().ToList();
        }
    }
}
