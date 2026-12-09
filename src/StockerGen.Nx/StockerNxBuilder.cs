using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NXOpen;
using NXOpen.UF;
using StockerGen.Core;
using StockerGen.Core.Layout;
using StockerGen.Core.Output;
// NXOpen에도 같은 이름(Group 등)이 있어 StockerGen 쪽 타입을 명시
using Group = StockerGen.Core.Layout.Group;
using Placement = StockerGen.Core.Layout.Placement;
using Variant = StockerGen.Core.Layout.Variant;
using Templates = StockerGen.Core.Layout.Templates;
using LayoutResult = StockerGen.Core.Layout.LayoutResult;
using Vec3 = StockerGen.Core.Layout.Vec3;
using Rot = StockerGen.Core.Layout.Rot;

namespace StockerGen.Nx
{
    /// <summary>
    /// LayoutResult를 NX 어셈블리로 만든다.
    ///
    /// 결과 폴더 구조
    ///   {OutputDir}\{JobName}\
    ///     STK_TOP.prt          최상위 ASY
    ///     STK_LAYOUT.prt       상위 변수 + 셀 CSYS
    ///     RACK_L_ASY.prt ...   그룹별 서브 ASY
    ///     parts\T_BEAM_001.prt 변형별 파트 (같은 변형은 파일 하나를 공유)
    ///     bom.csv, placements.csv, StockerGen.log
    /// </summary>
    public class StockerNxBuilder
    {
        private readonly Session _s;
        private readonly RunOptions _cfg;
        private readonly string _jobDir;
        private readonly Log _log;
        private readonly NxHelper _nx;

        private readonly Dictionary<Variant, Part> _variantPart = new Dictionary<Variant, Part>();
        private readonly Dictionary<Variant, string> _variantFile = new Dictionary<Variant, string>();

        public StockerNxBuilder(Session s, RunOptions cfg, string jobDir, Log log)
        {
            _s = s;
            _cfg = cfg;
            _jobDir = jobDir;
            _log = log;
            _nx = new NxHelper(s, log);
        }

        public Part make_assembly(LayoutResult layout)
        {
            chk_templates(layout);

            var uf = UFSession.GetUFSession();
            uf.Disp.SetDisplay(UFConstants.UF_DISP_SUPPRESS_DISPLAY);  // 생성 중 화면 갱신 끄기 (속도)
            Part top = null;
            try
            {
                // 1) 변형 파트
                make_variant_parts(layout);

                // 2) 레이아웃 파트
                Part layoutPart = make_layout_part(layout);

                // 3) 그룹별 서브 ASY
                var groupParts = new List<(Group, Part)>();
                foreach (Group g in Enum.GetValues(typeof(Group)))
                {
                    var items = layout.Placements.Where(p => p.Group == g).ToList();
                    if (items.Count == 0) continue;
                    groupParts.Add((g, make_group_assembly(g, items)));
                }

                // 4) 최상위 ASY
                top = _nx.make_from_template(get_template_path(Templates.Assy), Path.Combine(_jobDir, "STK_TOP.prt"));
                _nx.add_component(top, layoutPart, _cfg.ReferenceSet, "LAYOUT", default, Rot.Identity);
                foreach (var (g, part) in groupParts)
                    _nx.add_component(top, part, _cfg.ReferenceSet, g + "_ASY", default, Rot.Identity);
                _nx.save_part(top, withComponents: true);

                // 5) 보고서
                ReportWriter.save_bom(Path.Combine(_jobDir, "bom.csv"), layout, _variantFile);
                ReportWriter.save_placements(Path.Combine(_jobDir, "placements.csv"), layout);

                return top;
            }
            finally
            {
                uf.Disp.SetDisplay(UFConstants.UF_DISP_UNSUPPRESS_DISPLAY);
                if (top != null) _nx.show_result(top);  // 최상위 ASY를 표시하고 등각 보기로 맞춤
                uf.Disp.RegenerateDisplay();             // 생성 중 남은 화면(잔상) 다시 그리기
            }
        }

        // ------------------------------------------------------------------

        private string get_template_path(string template) => Path.Combine(_cfg.TemplateDir, template + ".prt");

        private void chk_templates(LayoutResult layout)
        {
            var needed = new HashSet<string>(layout.DistinctVariants.Select(v => v.Template))
            {
                Templates.Assy,
                Templates.Layout
            };
            var missing = needed.Where(t => !File.Exists(get_template_path(t))).ToList();
            if (missing.Count > 0)
                throw new FileNotFoundException(
                    "템플릿 파트가 없습니다: " + string.Join(", ", missing.Select(m => m + ".prt")) +
                    $"\n템플릿 폴더: {_cfg.TemplateDir}");
        }

        private void make_variant_parts(LayoutResult layout)
        {
            var counter = new Dictionary<string, int>();
            foreach (var v in layout.DistinctVariants.OrderBy(v => v.Template).ThenBy(v => v.Key))
            {
                counter[v.Template] = counter.TryGetValue(v.Template, out var n) ? n + 1 : 1;
                string file = $"{v.Template}_{counter[v.Template]:000}.prt";
                string path = Path.Combine(Path.Combine(_jobDir, "parts"), file);

                Part p = _nx.make_from_template(get_template_path(v.Template), path);
                _nx.set_expressions(p, v.Params);
                _nx.save_part(p, withComponents: false);

                _variantPart[v] = p;
                _variantFile[v] = "parts\\" + file;
                _log.write_info($"파트 생성: {file}  {string.Join(" ", v.Params.Select(kv => kv.Key + "=" + kv.Value))}");
            }
        }

        private Part make_layout_part(LayoutResult layout)
        {
            Part p = _nx.make_from_template(get_template_path(Templates.Layout), Path.Combine(_jobDir, "STK_LAYOUT.prt"));

            Session.UndoMarkId mark = _s.SetUndoMark(Session.MarkVisibility.Invisible, "StockerGen layout");
            foreach (var e in layout.LayoutExpressions)
                _nx.set_expression(p, e.Name, e.Value, e.IsLength, e.IsString);
            _s.UpdateManager.DoUpdate(mark);

            if (_cfg.CreateCellCsys)
                foreach (var f in layout.Frames)
                    _nx.make_csys(p, f.Name, f.Origin, f.Orientation);

            _nx.save_part(p, withComponents: false);
            _log.write_info($"레이아웃 파트 생성: Expression {layout.LayoutExpressions.Count}개, CSYS {(_cfg.CreateCellCsys ? layout.Frames.Count : 0)}개");
            return p;
        }

        private Part make_group_assembly(Group g, List<Placement> items)
        {
            Part asm = _nx.make_from_template(get_template_path(Templates.Assy), Path.Combine(_jobDir, g + "_ASY.prt"));
            foreach (var pl in items)
                _nx.add_component(asm, _variantPart[pl.Variant], _cfg.ReferenceSet, pl.Name, pl.Origin, pl.Orientation);
            _nx.save_part(asm, withComponents: false);
            _log.write_info($"{g}_ASY 생성: 컴포넌트 {items.Count}개");
            return asm;
        }
    }
}
