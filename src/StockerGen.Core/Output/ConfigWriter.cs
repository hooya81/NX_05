using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using StockerGen.Core.Input;
using StockerGen.Core.Model;

namespace StockerGen.Core.Output
{
    /// <summary>StockerConfig를 ConfigLoader가 다시 읽을 수 있는 CSV 3장으로 저장한다.</summary>
    public static class ConfigWriter
    {
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        public static void save_config(StockerConfig cfg, string dir)
        {
            Directory.CreateDirectory(dir);
            save_global(cfg.Global, Path.Combine(dir, ConfigLoader.GlobalFile));
            save_cell_map(cfg, Path.Combine(dir, ConfigLoader.CellMapFile));
            save_casing(cfg, Path.Combine(dir, ConfigLoader.CasingFile));
            save_offsets(cfg, Path.Combine(dir, ConfigLoader.OffsetFile));
            save_profiles(cfg, Path.Combine(dir, ConfigLoader.ProfileFile));
        }

        private static void save_profiles(StockerConfig cfg, string path)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# 프로파일 목록. KIND = COL(기둥) / BEAM(빔). TEMPLATE = 템플릿 폴더의 파트 이름(.prt 제외).");
            sb.AppendLine("# 기둥: W = 열 방향 폭, D = 깊이 방향 폭 (원점 = 단면 중심). 빔: D = 깊이 방향 폭, H = 단면 높이 (윗면 = 단 바닥).");
            sb.AppendLine("NAME,KIND,TEMPLATE,W,D,H");
            foreach (var p in cfg.Profiles)
                sb.AppendLine(string.Format(ci, "{0},{1},{2},{3:0.###},{4:0.###},{5:0.###}", p.Name, p.Kind, p.Template, p.W, p.D, p.H));
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        private static void save_offsets(StockerConfig cfg, string path)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# 셀 오프셋 (mm). DX = 열 번호가 커지는 방향, DZ = 위. 적지 않은 칸은 0.");
            sb.AppendLine("SIDE,TIER,COL,DX,DZ");
            foreach (var o in cfg.Offsets.OrderBy(o => o.Side).ThenByDescending(o => o.Tier).ThenBy(o => o.Col))
                sb.AppendLine(string.Format(ci, "{0},{1},{2},{3:0.###},{4:0.###}", o.Side, o.Tier, o.Col, o.DX, o.DZ));
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        private static void save_global(GlobalParams g, string path)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# 상위 변수. 길이 단위 mm.");
            sb.AppendLine("NAME,VALUE,UNIT");

            foreach (var f in typeof(GlobalParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.Name == nameof(GlobalParams.Extra)) continue;
                object v = f.GetValue(g);
                string value = v is double d ? d.ToString("0.###", ci)
                             : v is bool b ? (b ? "TRUE" : "FALSE")
                             : Convert.ToString(v, ci);
                string unit = f.FieldType == typeof(int) ? "ea" : f.FieldType == typeof(double) ? "mm" : "-";
                sb.AppendLine($"{f.Name},{value},{unit}");
            }
            foreach (var kv in g.Extra)
                sb.AppendLine($"{kv.Key},{kv.Value},-");

            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        private static void save_cell_map(StockerConfig cfg, string path)
        {
            var g = cfg.Global;
            var sb = new StringBuilder();
            sb.AppendLine("# 셀 코드: S=보관, P=퍼지, IO=입출고 포트, E=빈 칸.");
            sb.AppendLine("SIDE,TIER," + string.Join(",", Enumerable.Range(1, g.N_COL).Select(c => "C" + c)));

            foreach (var side in new[] { Side.L, Side.R })
            {
                if (side == Side.L && !g.HasLeft || side == Side.R && !g.HasRight) continue;
                for (int t = g.N_TIER; t >= 1; t--)
                {
                    var codes = Enumerable.Range(1, g.N_COL).Select(c => cfg.get_cell(side, t, c).ToString());
                    sb.AppendLine($"{side},{t}," + string.Join(",", codes));
                }
            }
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        private static void save_casing(StockerConfig cfg, string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# FACE: L/R(OPEN|NONE), END_L/END_R(DOOR|NONE), TOP(COVER|NONE)");
            sb.AppendLine("FACE,COL_FROM,COL_TO,TIER_FROM,TIER_TO,TYPE");
            foreach (var r in cfg.Casing)
                sb.AppendLine($"{r.Face},{r.ColFrom},{r.ColTo},{r.TierFrom},{r.TierTo},{r.Type}");
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }
    }
}
