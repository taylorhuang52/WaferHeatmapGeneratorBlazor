namespace WaferHeatmap.Core
{
    /// <summary>Heatmap 用：單一 die 的 Bin + 座標 + 單一測項值</summary>
    public class DieRecord
    {
        public int    Bin      { get; set; }
        public int    X        { get; set; }
        public int    Y        { get; set; }
        public double Value    { get; set; }
        public bool   HasValue { get; set; }
    }
}
