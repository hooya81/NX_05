using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StockerGen.Core
{
    /// <summary>
    /// 실행 설정 (StockerGen.settings, KEY=VALUE). 입력 화면이 읽고 쓰며, 다음 실행 때 마지막 값을 다시 보여준다.
    /// </summary>
    public class RunOptions
    {
        public const string FileName = "StockerGen.settings";

        /// <summary>마지막으로 불러오거나 저장한 조건표 폴더. 시작할 때 이 폴더를 먼저 읽는다.</summary>
        public string LastInputDir = "";

        /// <summary>템플릿 파트 폴더 (STK_ASSY.prt, STK_LAYOUT.prt, T_*.prt)</summary>
        public string TemplateDir = "";

        /// <summary>결과 상위 폴더. 실행마다 JobName 하위 폴더가 새로 생긴다.</summary>
        public string OutputDir = "";

        /// <summary>비우면 STK_yyyyMMdd_HHmmss</summary>
        public string JobName = "";

        public string ReferenceSet = "Entire Part";
        public bool CreateCellCsys = true;

        public string get_job_name() =>
            string.IsNullOrWhiteSpace(JobName) ? "STK_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") : JobName.Trim();

        public RunOptions make_clone() => (RunOptions)MemberwiseClone();

        public static RunOptions load_options(string path)
        {
            var o = new RunOptions();
            if (!File.Exists(path)) return o;

            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq > 0) kv[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            string get_value(string k, string def) => kv.TryGetValue(k, out var v) ? v : def;

            o.LastInputDir = get_value("LastInputDir", get_value("InputDir", "")); // 이전 버전 키 호환
            o.TemplateDir = get_value("TemplateDir", "");
            o.OutputDir = get_value("OutputDir", "");
            o.JobName = get_value("JobName", "");
            o.ReferenceSet = get_value("ReferenceSet", "Entire Part");
            o.CreateCellCsys = !string.Equals(get_value("CreateCellCsys", "true"), "false", StringComparison.OrdinalIgnoreCase);
            return o;
        }

        public void save_options(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# StockerGen 실행 설정. 입력 화면에서 자동 저장됨.");
            sb.AppendLine("LastInputDir=" + LastInputDir);
            sb.AppendLine("TemplateDir=" + TemplateDir);
            sb.AppendLine("OutputDir=" + OutputDir);
            sb.AppendLine("JobName=" + JobName);
            sb.AppendLine("ReferenceSet=" + ReferenceSet);
            sb.AppendLine("CreateCellCsys=" + (CreateCellCsys ? "true" : "false"));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>템플릿 폴더에 없는 템플릿 이름 목록.</summary>
        public List<string> get_missing_templates(IEnumerable<string> templates)
        {
            var missing = new List<string>();
            foreach (var t in templates)
                if (string.IsNullOrWhiteSpace(TemplateDir) || !File.Exists(Path.Combine(TemplateDir, t + ".prt")))
                    missing.Add(t);
            return missing;
        }
    }
}
