using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WaferHeatmap.Core
{
    public static class CsvParser
    {
        private static readonly HashSet<string> SkipHeaders = new(StringComparer.OrdinalIgnoreCase)
            { "Serial", "Bin", "X", "Y", "X_old", "Y_old", "Wafer_ID" };

        public static ParseResult Parse(byte[] csvBytes)
        {
            var result = new ParseResult();

            using var sr = new StreamReader(new MemoryStream(csvBytes), Encoding.UTF8);

            string? headerLine = sr.ReadLine();
            if (headerLine == null) throw new Exception("CSV 為空");
            headerLine = headerLine.TrimStart('\uFEFF');

            var parts = headerLine.Split(',');
            foreach (var p in parts) result.Headers.Add(p.Trim());

            int idxBin   = IdxOf(result.Headers, "Bin");
            int idxX     = IdxOf(result.Headers, "X");
            int idxY     = IdxOf(result.Headers, "Y");
            int idxWafer = IdxOf(result.Headers, "Wafer_ID");

            if (idxBin < 0 || idxX < 0 || idxY < 0 || idxWafer < 0)
                throw new Exception("CSV 缺少必要欄位：Bin / X / Y / Wafer_ID");

            // 建立 YIELD_PARAMS 欄位索引
            var yieldIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var yp in ParamConstants.YIELD_PARAMS)
            {
                int idx = IdxOf(result.Headers, yp);
                if (idx >= 0) yieldIdx[yp] = idx;
            }

            // 填入可選參數列表
            foreach (var h in result.Headers)
                if (!SkipHeaders.Contains(h))
                    result.ParamNames.Add(h);

            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var cols = line.Split(',');

                if (!int.TryParse(Col(cols, idxBin),   out int bin))  continue;
                if (!int.TryParse(Col(cols, idxX),     out int x))    continue;
                if (!int.TryParse(Col(cols, idxY),     out int y))    continue;
                if (!int.TryParse(Col(cols, idxWafer), out int wid))  continue;

                // Heatmap 用
                if (!result.Wafers.ContainsKey(wid))
                    result.Wafers[wid] = new List<DieRecord>();
                result.Wafers[wid].Add(new DieRecord { Bin = bin, X = x, Y = y });

                // 良率計算用
                var fd = new FullDieRecord { WaferId = wid, X = x, Y = y };
                foreach (var kv in yieldIdx)
                {
                    bool ok = double.TryParse(Col(cols, kv.Value),
                        NumberStyles.Any, CultureInfo.InvariantCulture, out double v);
                    fd.Params[kv.Key] = (ok, ok ? v : 0);
                }
                result.FullDies.Add(fd);
            }

            return result;
        }

        /// <summary>重新載入某個參數的數值到已有的 Wafers 結構中</summary>
        public static void ReloadParam(
            byte[] csvBytes,
            List<string> headers,
            Dictionary<int, List<DieRecord>> wafers,
            string paramName)
        {
            int idxParam = IdxOf(headers, paramName);
            int idxX     = IdxOf(headers, "X");
            int idxY     = IdxOf(headers, "Y");
            int idxWafer = IdxOf(headers, "Wafer_ID");
            if (idxParam < 0) return;

            // Reset all values
            foreach (var list in wafers.Values)
                foreach (var d in list) { d.Value = 0; d.HasValue = false; }

            // Build lookup
            var lookups = new Dictionary<int, Dictionary<(int, int), DieRecord>>();
            foreach (var kv in wafers)
            {
                var lu = new Dictionary<(int, int), DieRecord>();
                foreach (var d in kv.Value) lu[(d.X, d.Y)] = d;
                lookups[kv.Key] = lu;
            }

            using var sr = new StreamReader(new MemoryStream(csvBytes), Encoding.UTF8);
            sr.ReadLine(); // skip header
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var cols = line.Split(',');
                if (!int.TryParse(Col(cols, idxX),     out int x))   continue;
                if (!int.TryParse(Col(cols, idxY),     out int y))   continue;
                if (!int.TryParse(Col(cols, idxWafer), out int wid)) continue;
                if (!lookups.TryGetValue(wid, out var lu)) continue;
                if (!lu.TryGetValue((x, y), out var die)) continue;
                if (double.TryParse(Col(cols, idxParam),
                        NumberStyles.Any, CultureInfo.InvariantCulture, out double v))
                { die.Value = v; die.HasValue = true; }
            }
        }

        static int IdxOf(List<string> h, string name) =>
            h.FindIndex(x => x.Equals(name, StringComparison.OrdinalIgnoreCase));

        static string Col(string[] c, int i) =>
            i >= 0 && i < c.Length ? c[i].Trim() : "";
    }

    public class ParseResult
    {
        public List<string>                       Headers    { get; } = new();
        public List<string>                       ParamNames { get; } = new();
        public Dictionary<int, List<DieRecord>>   Wafers     { get; } = new();
        public List<FullDieRecord>                FullDies   { get; } = new();
    }
}
