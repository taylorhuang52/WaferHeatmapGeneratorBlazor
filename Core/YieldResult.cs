namespace WaferHeatmap.Core
{
    /// <summary>每片 wafer 的良率計算結果</summary>
    public class YieldResult
    {
        public int    WaferId      { get; set; }
        public int    PassCount    { get; set; }
        public int    FailCount    { get; set; }
        public int    MeasuredDies { get; set; }
        public double Yield        { get; set; }  // 百分比 0-100
    }
}
