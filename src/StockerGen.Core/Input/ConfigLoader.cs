using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using StockerGen.Core.Model;

namespace StockerGen.Core.Input
{
    /// <summary>
    /// 입력 폴더의 GLOBAL.csv, CELL_MAP.csv, CASING.csv를 읽어 StockerConfig를 만든다.
    /// 형식 오류는 ConfigException으로 모아서 한 번에 알려준다.
    /// </summary>
    public static class ConfigLoader
    {
        public const string GlobalFile = "GLOBAL.csv";
        public const string CellMapFile = "CELL_MAP.csv";
        public const string CasingFile = "CASING.csv";
        public const string OffsetFile = "CELL_OFFSET.csv";
        public const string ProfileFile = "PROFILE.csv";

        public static StockerConfig load_config(string inputDir)
        {
            var errors = new List<string>();
            var cfg = new StockerConfig();

            var globalPath = Path.Combine(inputDir, GlobalFile);
            if (!File.Exists(globalPath))
                throw new ConfigException(new[] { $"{GlobalFile} 파일이 없습니다: {globalPath}" });

            load_global(globalPath, cfg.Global, errors);

            var cellPath = Path.Combine(inputDir, CellMapFile);
            if (File.Exists(cellPath)) load_cell_map(cellPath, cfg, errors);

            var casingPath = Path.Combine(inputDir, CasingFile);
            if (File.Exists(casingPath)) load_casing(casingPath, cfg, errors);

            var offsetPath = Path.Combine(inputDir, OffsetFile);
            if (File.Exists(offsetPath)) load_offsets(offsetPath, cfg, errors);

            var profilePath = Path.Combine(inputDir, ProfileFile);
            if (File.Exists(profilePath)) load_profiles(profilePath, cfg, errors);

            if (errors.Count > 0) throw new ConfigException(errors);
            cfg.refresh_profiles();
            return cfg;
        }

        // ---------------- GLOBAL ----------------

        private static void load_global(string path, GlobalParams g, List<string> errors)
        {
            var rows = CsvReader.load_csv(path, out _);
            var fields = typeof(GlobalParams).GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(f => f.Name != nameof(GlobalParams.Extra))
                .ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var r in rows)
            {
                var name = r.get_value("NAME");
                var value = r.get_value("VALUE");
                if (string.IsNullOrEmpty(name)) continue;

                // 이전 버전 키(두 면 공통)는 면별 키로 나눠 넣는다
                if (LegacyKeys.TryGetValue(name, out var targets))
                {
                    foreach (var t in targets) set_field(fields[t], g, value, r.Line, t, errors);
                    continue;
                }
                if (ObsoleteKeys.Contains(name)) continue; // 더 이상 쓰지 않는 키
                if (!fields.TryGetValue(name, out var field))
                {
                    g.Extra[name] = value;
                    continue;
                }
                set_field(field, g, value, r.Line, name, errors);
            }
        }

        /// <summary>이전 버전에서 쓰던 키. 읽을 때 버린다 (PROFILE_COL → PROFILE.csv + PRF_* 로 대체).</summary>
        private static readonly HashSet<string> ObsoleteKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PROFILE_COL", "CAB_R_LEFT", "CAB_R_RIGHT", "CAB_R_BOTTOM", "CAB_R_TOP", "CAS_COL_R", "CAS_TIER_R" };

        private static readonly Dictionary<string, string[]> LegacyKeys = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["CAB_L"] = new[] { "CAB_LEFT" },
            ["CAB_R"] = new[] { "CAB_RIGHT" },
            ["CAB_B"] = new[] { "CAB_BOTTOM" },
            ["CAB_T"] = new[] { "CAB_TOP" },
            // 면별로 저장하던 버전: L면 값을 공통 값으로 쓰고 R면 값은 버린다 (ObsoleteKeys)
            ["CAB_L_LEFT"] = new[] { "CAB_LEFT" },
            ["CAB_L_RIGHT"] = new[] { "CAB_RIGHT" },
            ["CAB_L_BOTTOM"] = new[] { "CAB_BOTTOM" },
            ["CAB_L_TOP"] = new[] { "CAB_TOP" },
            // 외장 열·단을 면별로 저장하던 버전: L면 값을 공통 값으로 쓰고 R면 값은 버린다
            ["CAS_COL_L"] = new[] { "CAS_COL" },
            ["CAS_TIER_L"] = new[] { "CAS_TIER" },
            ["COVER_COL"] = new[] { "COVER_COL_L", "COVER_COL_R" },
            ["W_COVER_COL"] = new[] { "W_COVER_COL_L", "W_COVER_COL_R" },
            ["COVER_SKIRT"] = new[] { "COVER_SKIRT_L", "COVER_SKIRT_R", "COVER_SKIRT_END" },
            ["H_SKIRT"] = new[] { "H_SKIRT_L", "H_SKIRT_R", "H_SKIRT_END" },
            ["COVER_TRIM"] = new[] { "COVER_TRIM_L", "COVER_TRIM_R", "COVER_TRIM_END" },
            ["H_TRIM"] = new[] { "H_TRIM_L", "H_TRIM_R", "H_TRIM_END" },
        };

        private static void set_field(FieldInfo field, GlobalParams g, string value, int line, string name, List<string> errors)
        {
            {

                try
                {
                    object parsed;
                    if (field.FieldType == typeof(int))
                        parsed = int.Parse(value, CultureInfo.InvariantCulture);
                    else if (field.FieldType == typeof(double))
                        parsed = double.Parse(value, CultureInfo.InvariantCulture);
                    else if (field.FieldType == typeof(bool))
                        parsed = get_bool(value);
                    else if (field.FieldType == typeof(RackSides))
                        parsed = Enum.Parse(typeof(RackSides), value, true);
                    else
                        parsed = value;
                    field.SetValue(g, parsed);
                }
                catch (Exception)
                {
                    errors.Add($"{GlobalFile} {line}행: {name} 값 '{value}'을(를) {field.FieldType.Name}(으)로 읽을 수 없습니다.");
                }
            }
        }

        // ---------------- CELL_MAP ----------------

        private static void load_cell_map(string path, StockerConfig cfg, List<string> errors)
        {
            var g = cfg.Global;
            var rows = CsvReader.load_csv(path, out var header);
            var colKeys = header.Where(h => h.StartsWith("C", StringComparison.OrdinalIgnoreCase)
                                            && int.TryParse(h.Substring(1), out _))
                                .ToList();

            foreach (Side side in Enum.GetValues(typeof(Side)))
            {
                var map = new CellCode[Math.Max(g.N_TIER, 0), Math.Max(g.N_COL, 0)];
                cfg.CellMap[side] = map; // 기본값 S(0)
            }

            var seen = new HashSet<string>();
            foreach (var r in rows)
            {
                if (!Enum.TryParse(r.get_value("SIDE"), true, out Side side))
                {
                    errors.Add($"{CellMapFile} {r.Line}행: SIDE '{r.get_value("SIDE")}'는 L 또는 R이어야 합니다.");
                    continue;
                }
                if (!int.TryParse(r.get_value("TIER"), out int tier) || tier < 1 || tier > g.N_TIER)
                {
                    errors.Add($"{CellMapFile} {r.Line}행: TIER '{r.get_value("TIER")}'가 1~{g.N_TIER} 범위를 벗어납니다.");
                    continue;
                }
                if (!seen.Add($"{side}-{tier}"))
                    errors.Add($"{CellMapFile} {r.Line}행: {side}랙 {tier}단이 중복 정의되었습니다.");

                var map = cfg.CellMap[side];
                foreach (var key in colKeys)
                {
                    int col = int.Parse(key.Substring(1));
                    var raw = r.get_value(key);
                    if (string.IsNullOrEmpty(raw)) continue;

                    if (col < 1 || col > g.N_COL)
                    {
                        errors.Add($"{CellMapFile} {r.Line}행: 열 {key}가 N_COL({g.N_COL})을 넘습니다.");
                        continue;
                    }
                    if (!Enum.TryParse(raw, true, out CellCode code) || !Enum.IsDefined(typeof(CellCode), code))
                    {
                        errors.Add($"{CellMapFile} {r.Line}행 {key}: 셀 코드 '{raw}'를 알 수 없습니다 (S/P/IO/E).");
                        continue;
                    }
                    map[tier - 1, col - 1] = code;
                }
            }
        }

        // ---------------- CASING ----------------

        private static void load_casing(string path, StockerConfig cfg, List<string> errors)
        {
            var rows = CsvReader.load_csv(path, out _);
            foreach (var r in rows)
            {
                var rule = new CasingRule { SourceLine = r.Line };

                if (!Enum.TryParse(r.get_value("FACE"), true, out rule.Face))
                {
                    errors.Add($"{CasingFile} {r.Line}행: FACE '{r.get_value("FACE")}'를 알 수 없습니다 (L/R/END_L/END_R/TOP).");
                    continue;
                }
                if (!Enum.TryParse(r.get_value("TYPE"), true, out rule.Type))
                {
                    errors.Add($"{CasingFile} {r.Line}행: TYPE '{r.get_value("TYPE")}'를 알 수 없습니다 (OPEN/DOOR/COVER/NONE).");
                    continue;
                }

                rule.ColFrom = get_opt_int(r.get_value("COL_FROM"));
                rule.ColTo = get_opt_int(r.get_value("COL_TO"));
                rule.TierFrom = get_opt_int(r.get_value("TIER_FROM"));
                rule.TierTo = get_opt_int(r.get_value("TIER_TO"));
                cfg.Casing.Add(rule);
            }
        }

        // ---------------- CELL_OFFSET ----------------

        private static void load_offsets(string path, StockerConfig cfg, List<string> errors)
        {
            var rows = CsvReader.load_csv(path, out _);
            foreach (var r in rows)
            {
                if (!Enum.TryParse(r.get_value("SIDE"), true, out Side side))
                {
                    errors.Add($"{OffsetFile} {r.Line}행: SIDE '{r.get_value("SIDE")}'는 L 또는 R이어야 합니다.");
                    continue;
                }
                if (!int.TryParse(r.get_value("TIER"), out int tier) || !int.TryParse(r.get_value("COL"), out int col))
                {
                    errors.Add($"{OffsetFile} {r.Line}행: TIER, COL은 정수여야 합니다.");
                    continue;
                }
                if (!chk_double(r.get_value("DX"), out double dx) || !chk_double(r.get_value("DZ"), out double dz))
                {
                    errors.Add($"{OffsetFile} {r.Line}행: DX, DZ는 숫자(mm)여야 합니다.");
                    continue;
                }
                cfg.set_offset(side, tier, col, dx, dz);
                var o = cfg.get_offset(side, tier, col);
                if (o != null) o.SourceLine = r.Line;
            }
        }

        // ---------------- PROFILE ----------------

        private static void load_profiles(string path, StockerConfig cfg, List<string> errors)
        {
            var list = new List<ProfileSpec>();
            foreach (var r in CsvReader.load_csv(path, out _))
            {
                var p = new ProfileSpec { Name = (r.get_value("NAME") ?? "").Trim(), Template = (r.get_value("TEMPLATE") ?? "").Trim(), SourceLine = r.Line };
                if (p.Name.Length == 0) continue;
                if (!Enum.TryParse(r.get_value("KIND"), true, out p.Kind))
                {
                    errors.Add($"{ProfileFile} {r.Line}행: KIND '{r.get_value("KIND")}'는 COL 또는 BEAM이어야 합니다.");
                    continue;
                }
                if (!chk_double(r.get_value("W"), out p.W) || !chk_double(r.get_value("D"), out p.D) || !chk_double(r.get_value("H"), out p.H))
                {
                    errors.Add($"{ProfileFile} {r.Line}행: W, D, H는 숫자(mm)여야 합니다.");
                    continue;
                }
                list.Add(p);
            }
            if (list.Count > 0) cfg.Profiles = list;
        }

        private static bool chk_double(string s, out double v)
        {
            if (string.IsNullOrWhiteSpace(s)) { v = 0; return true; } // 빈칸 = 0
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        private static bool get_bool(string s)
        {
            switch ((s ?? "").Trim().ToUpperInvariant())
            {
                case "TRUE": case "1": case "Y": case "YES": case "O": return true;
                case "FALSE": case "0": case "N": case "NO": case "X": case "": return false;
                default: throw new FormatException();
            }
        }

        private static int? get_opt_int(string s) =>
            int.TryParse(s, out var v) ? v : (int?)null;
    }

    public class ConfigException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public ConfigException(IEnumerable<string> errors)
            : base("조건표 오류:\n - " + string.Join("\n - ", errors))
        {
            Errors = errors.ToList();
        }
    }
}
