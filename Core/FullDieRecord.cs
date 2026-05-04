using System.Collections.Generic;

namespace WaferHeatmap.Core
{
    /// <summary>良率計算用：含所有測項值的 die 資料</summary>
    public class FullDieRecord
    {
        public int WaferId { get; set; }
        public int X       { get; set; }
        public int Y       { get; set; }

        /// <summary>key = 欄位名稱（不分大小寫），value = (hasValue, value)</summary>
        public Dictionary<string, (bool HasValue, double Value)> Params { get; set; }
            = new Dictionary<string, (bool, double)>(System.StringComparer.OrdinalIgnoreCase);
    }
}
