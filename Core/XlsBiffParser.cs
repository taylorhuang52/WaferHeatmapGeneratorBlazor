using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WaferHeatmap.Core
{
    /// <summary>
    /// 從 OLE Compound Document (.xls BIFF8) 解析 LoggerData 分頁，
    /// 並輸出與 T125511028A_03CC.csv 相同格式的 CSV 字串。
    /// 全部邏輯移植自 WinForms 版 XlsConverterForm，不依賴任何外部 NuGet。
    /// </summary>
    public class XlsBiffParser
    {
        // Spec limits（從 XLS min/max row 讀取，fallback 預設值）
        double _limVthLo    = 1.5,  _limVthHi    = 6.0;
        double _limVfsdLo   = 0.4,  _limVfsdHi   = 0.9;
        double _limBv2Lo    = 19.65,_limBv2Hi    = 23.0;
        double _limBv1Lo    = 19.65,_limBv1Hi    = 22.5;
        double _limBvBin2Lo = 20.9, _limBvBin2Hi = 22.5;
        double _limDeltaLo  = 0.02, _limDeltaHi  = 2.0;
        double _limIpdLo    = 20.0, _limIpdHi    = 40.0;
        double _limIdss     = 10.0;

        public string SpecSummary { get; private set; } = "";

        /// <summary>
        /// 將 XLS bytes 轉換為 CSV 字串。
        /// </summary>
        public string Convert(byte[] fileBytes)
        {
            byte[] wbStream = ExtractWorkbookStream(fileBytes)
                ?? throw new Exception("無法解析 OLE Compound Document，請確認為標準 .xls 格式。");

            var sst = new List<string>();
            long ldOffset = FindLoggerDataOffset(wbStream, sst);
            if (ldOffset < 0)
                throw new Exception("找不到 LoggerData 分頁，請確認 XLS 格式。");

            var allRows = ParseSheetRows(wbStream, ldOffset, sst);

            // 讀規格
            var minRow = allRows.ContainsKey(3) ? allRows[3] : new Dictionary<int, object>();
            var maxRow = allRows.ContainsKey(4) ? allRows[4] : new Dictionary<int, object>();

            _limVthLo    = GetD(minRow,  4, 1.5);   _limVthHi    = GetD(maxRow,  4, 6.0);
            _limVfsdLo   = GetD(minRow,  7, 0.4);   _limVfsdHi   = GetD(maxRow,  7, 0.9);
            _limBv2Lo    = GetD(minRow,  8, 19.65); _limBv2Hi    = GetD(maxRow,  8, 23.0);
            _limBv1Lo    = GetD(minRow,  9, 19.65); _limBv1Hi    = GetD(maxRow,  9, 22.5);
            _limBvBin2Lo = GetD(minRow, 10, 20.9);  _limBvBin2Hi = GetD(maxRow, 10, 22.5);
            _limDeltaLo  = GetD(minRow, 11, 0.02);  _limDeltaHi  = GetD(maxRow, 11, 2.0);
            _limIpdLo    = GetD(minRow, 12, 20.0);  _limIpdHi    = GetD(maxRow, 12, 40.0);
            _limIdss     = GetD(maxRow, 13, 10.0);

            SpecSummary = $"VTH[{_limVthLo}~{_limVthHi}]  VFSD[{_limVfsdLo}~{_limVfsdHi}]  " +
                          $"BVDSS1[{_limBv1Lo}~{_limBv1Hi}]  IPD_10V[{_limIpdLo}~{_limIpdHi}]  IDSS≤{_limIdss}";

            // 生成 CSV
            var sb = new StringBuilder();
            sb.AppendLine("Serial,Bin,X,Y,X_old,Y_old,VTH,GET VTH <1.5V,GET VTH >6V," +
                          "VFSD,BVDSS_2,BVDSS_1,BVDSS bin2,Delta3,IPD_10V,IDSS1,IDSS2,IDSS3,Wafer_ID");

            int globalSerial = 0;
            var sorted = new SortedDictionary<int, Dictionary<int, object>>(allRows);
            foreach (var kv in sorted)
            {
                if (kv.Key < 10) continue;
                var row = kv.Value;

                string remark = GetS(row, 16);
                if (string.IsNullOrWhiteSpace(remark)) continue;
                string waferStr = remark.Trim();
                if (waferStr.Length >= 2) waferStr = waferStr[^2..];
                if (!int.TryParse(waferStr, out int waferId)) continue;

                globalSerial++;

                var xoldObj = row.ContainsKey(2) ? row[2] : null;
                int xOld = xoldObj is double xd ? (int)xd : 0;
                if (xOld <= 0) continue;

                int x = (xOld + 12) / 13;
                int y = 13 - ((xOld - 1) % 13);

                var serialObj = row.ContainsKey(0) ? row[0] : null;
                int serial = serialObj is double sd ? (int)sd : globalSerial;

                string vth    = FmtD(row, 4);
                string gtvLo  = FmtD(row, 5);
                string gtvHi  = FmtD(row, 6);
                string vfsd   = FmtD(row, 7);
                string bv2    = FmtD(row, 8);
                string bv1    = FmtD(row, 9);
                string bvBin2 = FmtD(row, 10);
                string delta  = FmtD(row, 11);
                string ipd    = FmtD(row, 12);
                string idss1  = FmtD(row, 13);
                string idss2  = FmtD(row, 14);
                string idss3  = FmtD(row, 15);

                int bin;
                var binObj = row.ContainsKey(1) ? row[1] : null;
                bin = binObj is double bd
                    ? (int)bd
                    : CalcBin(vth, vfsd, bv2, bv1, bvBin2, delta, ipd, idss1, idss2, idss3);

                sb.AppendLine(
                    $"{serial},{bin},{x},{y},{xOld},0," +
                    $"{vth},{gtvLo},{gtvHi},{vfsd},{bv2},{bv1},{bvBin2},{delta},{ipd},{idss1},{idss2},{idss3},{waferId}");
            }

            return sb.ToString();
        }

        // ══════════════════════════════════════════════
        //  OLE / BIFF8 低階讀取（直接移植自 WinForms）
        // ══════════════════════════════════════════════

        static byte[]? ExtractWorkbookStream(byte[] raw)
        {
            if (raw.Length < 512) return null;
            int secSize = 1 << BitConverter.ToInt16(raw, 30);

            var fatSectors = new List<int>();
            for (int i = 0; i < 109; i++)
            {
                int sec = BitConverter.ToInt32(raw, 76 + i * 4);
                if (sec < 0) break;
                fatSectors.Add(sec);
            }

            var fat = new int[fatSectors.Count * secSize / 4];
            for (int fi = 0; fi < fatSectors.Count; fi++)
            {
                int off = 512 + fatSectors[fi] * secSize;
                for (int j = 0; j < secSize / 4; j++)
                    fat[fi * secSize / 4 + j] = BitConverter.ToInt32(raw, off + j * 4);
            }

            int dirSec  = BitConverter.ToInt32(raw, 48);
            int dirOff  = 512 + dirSec * secSize;
            int wbStart = -1;

            for (int e = 0; e < 32; e++)
            {
                int entryOff = dirOff + e * 128;
                if (entryOff + 128 > raw.Length) break;
                int nameLen  = BitConverter.ToInt16(raw, entryOff + 64);
                int entType  = raw[entryOff + 66];
                if (entType == 0) continue;
                int startSec = BitConverter.ToInt32(raw, entryOff + 116);
                string name  = "";
                if (nameLen > 0 && nameLen <= 64)
                    name = Encoding.Unicode.GetString(raw, entryOff, nameLen).TrimEnd('\0');
                if (name.Equals("Workbook", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Book",     StringComparison.OrdinalIgnoreCase))
                { wbStart = startSec; break; }
            }
            if (wbStart < 0) return null;

            using var ms = new MemoryStream();
            int cur = wbStart;
            var visited = new HashSet<int>();
            while (cur >= 0 && cur < 0x7FFFFFF0)
            {
                if (visited.Contains(cur)) break;
                visited.Add(cur);
                int off = 512 + cur * secSize;
                if (off + secSize > raw.Length) break;
                ms.Write(raw, off, secSize);
                if (cur >= fat.Length) break;
                cur = fat[cur];
            }
            return ms.ToArray();
        }

        static long FindLoggerDataOffset(byte[] wb, List<string> sst)
        {
            var sheets = new List<(string name, int offset)>();
            int pos = 0;
            while (pos < wb.Length - 4)
            {
                int rt = BitConverter.ToInt16(wb, pos);
                int rl = BitConverter.ToUInt16(wb, pos + 2);

                if (rt == 0x00FC && rl >= 8)   // SST
                {
                    int unique = BitConverter.ToInt32(wb, pos + 4 + 4);
                    int sp = pos + 4 + 8;
                    int boundary = pos + 4 + rl;
                    while (sst.Count < unique && sp < boundary)
                    {
                        int  cc = BitConverter.ToUInt16(wb, sp);
                        byte fl = wb[sp + 2]; sp += 3;
                        bool wide = (fl & 1) != 0;
                        int  bytes = wide ? cc * 2 : cc;
                        if (sp + bytes > wb.Length) break;
                        sst.Add(wide
                            ? Encoding.Unicode.GetString(wb, sp, bytes)
                            : Encoding.Latin1.GetString(wb, sp, bytes));
                        sp += bytes;
                    }
                }

                if (rt == 0x0085 && rl >= 7)   // BOUNDSHEET
                {
                    int sheetOffset = BitConverter.ToInt32(wb, pos + 4);
                    int nameLen     = wb[pos + 4 + 6];
                    byte enc        = wb[pos + 4 + 7];
                    string sname    = enc == 0
                        ? Encoding.Latin1.GetString(wb, pos+4+8, Math.Min(nameLen, wb.Length-pos-12))
                        : Encoding.Unicode.GetString(wb, pos+4+8, Math.Min(nameLen*2, wb.Length-pos-12));
                    sheets.Add((sname.TrimEnd('\0'), sheetOffset));
                }

                pos += 4 + rl;
            }

            foreach (var sh in sheets)
                if (sh.name.Equals("LoggerData", StringComparison.OrdinalIgnoreCase))
                    return sh.offset;

            if (sheets.Count > 0) return sheets[^1].offset;
            return -1;
        }

        static Dictionary<int, Dictionary<int, object>> ParseSheetRows(
            byte[] wb, long startOffset, List<string> sst)
        {
            var rows = new Dictionary<int, Dictionary<int, object>>();

            void SetCell(int r, int c, object v)
            {
                if (!rows.ContainsKey(r)) rows[r] = new Dictionary<int, object>();
                rows[r][c] = v;
            }

            int pos = (int)startOffset;
            bool started = false;
            while (pos < wb.Length - 4)
            {
                int rt = BitConverter.ToUInt16(wb, pos);
                int rl = BitConverter.ToUInt16(wb, pos + 2);

                if (rt == 0x0809) { if (started) break; started = true; }

                if (started)
                {
                    if (rt == 0x0203 && rl >= 14)  // NUMBER
                    {
                        int r = BitConverter.ToUInt16(wb, pos+4);
                        int c = BitConverter.ToUInt16(wb, pos+6);
                        double v = BitConverter.ToDouble(wb, pos+10);
                        SetCell(r, c, v);
                    }
                    else if (rt == 0x00FD && rl >= 10)  // LABELSST
                    {
                        int r  = BitConverter.ToUInt16(wb, pos+4);
                        int c  = BitConverter.ToUInt16(wb, pos+6);
                        int si = BitConverter.ToInt32(wb, pos+10);
                        SetCell(r, c, si < sst.Count ? (object)sst[si] : "");
                    }
                    else if (rt == 0x027E && rl >= 10)  // RK
                    {
                        int r   = BitConverter.ToUInt16(wb, pos+4);
                        int c   = BitConverter.ToUInt16(wb, pos+6);
                        int rkv = BitConverter.ToInt32(wb, pos+10);
                        SetCell(r, c, DecodeRK(rkv));
                    }
                    else if (rt == 0x00BD && rl >= 6)  // MULRK
                    {
                        int r      = BitConverter.ToUInt16(wb, pos+4);
                        int cFirst = BitConverter.ToUInt16(wb, pos+6);
                        int nCells = (rl - 6) / 6;
                        for (int i = 0; i < nCells; i++)
                        {
                            int rkOff = pos + 4 + 4 + i * 6 + 2;
                            if (rkOff + 4 <= pos + 4 + rl)
                                SetCell(r, cFirst + i, DecodeRK(BitConverter.ToInt32(wb, rkOff)));
                        }
                    }
                    else if (rt == 0x000A) break;  // EOF
                }

                pos += 4 + rl;
            }
            return rows;
        }

        static double DecodeRK(int rkv)
        {
            double v;
            if ((rkv & 0x02) != 0)
                v = rkv >> 2;
            else
            {
                long packed = ((long)(rkv & 0xFFFFFFFC)) << 32;
                v = BitConverter.Int64BitsToDouble(packed);
            }
            if ((rkv & 0x01) != 0) v /= 100.0;
            return v;
        }

        // ── Helpers ───────────────────────────────────────
        static double GetD(Dictionary<int, object> row, int col, double def)
        {
            if (!row.TryGetValue(col, out var v)) return def;
            if (v is double d) return d;
            string s = Regex.Replace(v.ToString()!.Trim(), @"[^\d.\-+eE].*$", "");
            return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed)
                ? parsed : def;
        }

        static string GetS(Dictionary<int, object> row, int col) =>
            row.TryGetValue(col, out var v) ? v?.ToString() ?? "" : "";

        static string FmtD(Dictionary<int, object> row, int col)
        {
            if (!row.TryGetValue(col, out var v)) return "";
            return v is double d ? d.ToString("G6", CultureInfo.InvariantCulture) : "";
        }

        int CalcBin(string vth, string vfsd, string bv2, string bv1,
                    string bvBin2, string delta, string ipd,
                    string idss1, string idss2, string idss3)
        {
            if (!P(vth,    out double dVth))    return 6;
            if (!P(vfsd,   out double dVfsd))   return 6;
            if (!P(bv2,    out double dBv2))    return 6;
            if (!P(bv1,    out double dBv1))    return 6;
            if (!P(bvBin2, out double dBvBin2)) return 6;
            if (!P(delta,  out double dDelta))  return 6;
            if (!P(ipd,    out double dIpd))    return 6;
            if (!P(idss1,  out double dI1))     return 6;
            if (!P(idss2,  out double dI2))     return 6;
            if (!P(idss3,  out double dI3))     return 6;

            if (dIpd  < _limIpdLo  || dIpd  > _limIpdHi)  return 5;
            if (dVfsd < _limVfsdLo || dVfsd > _limVfsdHi) return 3;
            if (dVth  < _limVthLo  || dVth  > _limVthHi)  return 6;
            if (dBv2  < _limBv2Lo  || dBv2  > _limBv2Hi)  return 6;
            if (dBv1  < _limBv1Lo  || dBv1  > _limBv1Hi)  return 6;
            if (dDelta < _limDeltaLo || dDelta > _limDeltaHi) return 6;
            if (dI1 > _limIdss || dI2 > _limIdss || dI3 > _limIdss) return 6;
            if (dI1 < 0 || dI2 < 0 || dI3 < 0) return 6;

            return dBvBin2 < _limBvBin2Lo ? 1 : 2;
        }

        static bool P(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v);
        }
    }
}
