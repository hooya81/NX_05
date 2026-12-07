using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace StockerGen.Core.Input
{
    /// <summary>
    /// 따옴표 없는 단순 CSV 리더. 엑셀에서 "CSV UTF-8"로 저장한 파일을 기준으로 한다.
    /// 빈 줄과 '#'으로 시작하는 줄은 건너뛴다.
    /// </summary>
    public static class CsvReader
    {
        public class Row
        {
            public int Line;
            public Dictionary<string, string> Cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public string get_value(string key) =>
                Cells.TryGetValue(key, out var v) ? v : null;
        }

        public static List<Row> load_csv(string path, out List<string> header)
        {
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            var rows = new List<Row>();
            header = null;

            for (int i = 0; i < lines.Length; i++)
            {
                var raw = lines[i].Trim().TrimStart('﻿');
                if (raw.Length == 0 || raw.StartsWith("#")) continue;

                var cells = raw.Split(',').Select(c => c.Trim()).ToArray();
                if (header == null)
                {
                    header = cells.ToList();
                    continue;
                }

                var row = new Row { Line = i + 1 };
                for (int c = 0; c < header.Count; c++)
                    row.Cells[header[c]] = c < cells.Length ? cells[c] : "";
                rows.Add(row);
            }

            header ??= new List<string>();
            return rows;
        }
    }
}
