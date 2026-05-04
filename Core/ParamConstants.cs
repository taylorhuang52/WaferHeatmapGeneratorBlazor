using System.Collections.Generic;

namespace WaferHeatmap.Core
{
    /// <summary>規格限制 & 測項定義（全域共用）</summary>
    public static class ParamConstants
    {
        /// <summary>每片 wafer 固定分母（169 dies）</summary>
        public const int WAFER_DIE_TOTAL = 169;

        /// <summary>各測項規格上下限（同時用於 heatmap 著色 & 良率計算）</summary>
        public static readonly Dictionary<string, (double Lo, double Hi)> PARAM_LIMITS
            = new Dictionary<string, (double, double)>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "VTH",     (1.5,   6.0)  },
            { "VFSD",    (0.4,   0.9)  },
            { "BVDSS_2", (19.65, 23.0) },
            { "BVDSS_1", (19.65, 22.5) },
            { "Delta3",  (0.02,  2.0)  },
            { "IPD_10V", (20.0,  40.0) },
            { "IDSS1",   (0.0,   10.0) },
            { "IDSS2",   (0.0,   10.0) },
            { "IDSS3",   (0.0,   10.0) },
        };

        /// <summary>良率計算需要的測項集合</summary>
        public static readonly HashSet<string> YIELD_PARAMS
            = new HashSet<string>(PARAM_LIMITS.Keys, System.StringComparer.OrdinalIgnoreCase);

        /// <summary>Bin 顏色（CSS hex）</summary>
        public static readonly Dictionary<int, string> BIN_COLORS = new()
        {
            { 1, "#00c800" },
            { 2, "#32b432" },
            { 3, "#c8c800" },
            { 4, "#ff8000" },
            { 5, "#ff0000" },
            { 6, "#b400b4" },
        };

        public static readonly Dictionary<int, string> BIN_LABELS = new()
        {
            { 1, "Pass"  },
            { 2, "Pass2" },
            { 3, "Warn"  },
            { 4, "Warn2" },
            { 5, "Fail"  },
            { 6, "Fail2" },
        };

        public const string COLOR_OUT_OF_SPEC = "#d2d2d2";
        public const string COLOR_MISSING     = "#ffffff";
    }
}
