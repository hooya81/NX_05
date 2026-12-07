using System;
using System.IO;
using System.Linq;
using StockerGen.Core.Input;
using StockerGen.Core.Layout;
using StockerGen.Core.Output;
using StockerGen.Core.Validation;

// 사용법: StockerGen.DryRun <입력 폴더> [출력 폴더]
//   입력 폴더: GLOBAL.csv, CELL_MAP.csv, CASING.csv
//   출력 폴더: bom.csv, placements.csv (기본값: 입력 폴더/out)

Console.OutputEncoding = System.Text.Encoding.UTF8; // Windows 콘솔 한글 출력

if (args.Length < 1)
{
    Console.WriteLine("사용법: StockerGen.DryRun <입력 폴더> [출력 폴더]");
    return 2;
}

string inputDir = Path.GetFullPath(args[0]);
string outDir = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine(inputDir, "out"));

try
{
    var cfg = ConfigLoader.load_config(inputDir);
    var check = ConfigValidator.chk_config(cfg);
    foreach (var w in check.Warnings) Console.WriteLine("[경고] " + w);
    if (!check.Ok)
    {
        foreach (var e in check.Errors) Console.WriteLine("[오류] " + e);
        return 1;
    }

    var builder = new LayoutBuilder(cfg);
    var layout = builder.make_layout();
    foreach (var w in builder.Warnings) Console.WriteLine("[경고] " + w);

    var g = cfg.Global;
    Console.WriteLine();
    Console.WriteLine($"랙: {g.RACK_SIDES}, {g.N_COL}열 x {g.N_TIER}단");
    Console.WriteLine($"외곽: L {g.TotalLength:0} x W {g.TotalWidth:0} x H {g.RackHeight:0} mm");
    Console.WriteLine($"컴포넌트 {layout.Placements.Count}개, 고유 파트 {layout.DistinctVariants.Count()}개, 셀 CSYS {layout.Frames.Count}개");
    Console.WriteLine();

    foreach (var grp in layout.Placements.GroupBy(p => p.Variant.Template).OrderBy(x => x.Key))
        Console.WriteLine($"  {grp.Key,-14} {grp.Count(),5}개  (변형 {grp.Select(p => p.Variant).Distinct().Count()})");

    // 템플릿 정의와 배치 결과의 Expression 정합성
    var templateProblems = TemplateCatalog.chk_all(layout);
    Console.WriteLine();
    if (templateProblems.Count == 0)
        Console.WriteLine($"템플릿 정의 확인: {TemplateCatalog.All.Count}종, 배치가 넘기는 Expression이 모두 템플릿에 있습니다.");
    else
        foreach (var p in templateProblems) Console.WriteLine("[템플릿] " + p);

    Directory.CreateDirectory(outDir);
    ReportWriter.save_bom(Path.Combine(outDir, "bom.csv"), layout);
    ReportWriter.save_placements(Path.Combine(outDir, "placements.csv"), layout);
    Console.WriteLine();
    Console.WriteLine("출력: " + outDir);
    return 0;
}
catch (ConfigException ex)
{
    Console.WriteLine(ex.Message);
    return 1;
}
