using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using StockerGen.Core.Layout;

namespace StockerGen.Core.Output
{
    /// <summary>BOM과 배치 목록을 CSV로 쓴다. 엑셀에서 바로 열 수 있도록 UTF-8 BOM을 붙인다.</summary>
    public static class ReportWriter
    {
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        /// <param name="partFileOf">Variant → 생성된 파트 파일 이름. null이면 빈칸.</param>
        public static void WriteBom(string path, LayoutResult layout, IDictionary<Variant, string> partFileOf = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("TEMPLATE,PART_FILE,QTY,PARAMS");
            foreach (var g in layout.Placements
                         .GroupBy(p => p.Variant)
                         .OrderBy(g => g.Key.Template).ThenBy(g => g.Key.Key))
            {
                string file = partFileOf != null && partFileOf.TryGetValue(g.Key, out var f) ? f : "";
                string prm = string.Join(" ", g.Key.Params.Select(kv => kv.Key + "=" + kv.Value));
                sb.AppendLine($"{g.Key.Template},{file},{g.Count()},{prm}");
            }
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        public static void WritePlacements(string path, LayoutResult layout)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("GROUP,NAME,TEMPLATE,X,Y,Z,ROT");
            foreach (var p in layout.Placements)
                sb.AppendLine(string.Format(ci, "{0},{1},{2},{3:0.###},{4:0.###},{5:0.###},{6}",
                    p.Group, p.Name, p.Variant.Template, p.Origin.X, p.Origin.Y, p.Origin.Z, p.Orientation.Name));
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }
    }
}
