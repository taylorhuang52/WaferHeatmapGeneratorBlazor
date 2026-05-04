using System.Collections.Generic;
using System.Linq;

namespace WaferHeatmap.Core
{
    public static class YieldCalculator
    {
        public static List<YieldResult> Calculate(List<FullDieRecord> fullDies)
        {
            var byWafer = new Dictionary<int, List<FullDieRecord>>();
            foreach (var fd in fullDies)
            {
                if (!byWafer.ContainsKey(fd.WaferId))
                    byWafer[fd.WaferId] = new List<FullDieRecord>();
                byWafer[fd.WaferId].Add(fd);
            }

            var results = new List<YieldResult>();
            foreach (int wid in byWafer.Keys.OrderBy(k => k))
            {
                var dies = byWafer[wid];
                int failCount = 0;

                foreach (var fd in dies)
                {
                    bool isFail = false;
                    foreach (string yp in ParamConstants.YIELD_PARAMS)
                    {
                        if (!fd.Params.TryGetValue(yp, out var pv))
                        { isFail = true; break; }
                        if (!pv.HasValue)
                        { isFail = true; break; }
                        if (ParamConstants.PARAM_LIMITS.TryGetValue(yp, out var lim))
                        {
                            if (pv.Value < lim.Lo || pv.Value > lim.Hi)
                            { isFail = true; break; }
                        }
                    }
                    if (isFail) failCount++;
                }

                int missingDies = ParamConstants.WAFER_DIE_TOTAL - dies.Count;
                if (missingDies < 0) missingDies = 0;
                int totalFail = failCount + missingDies;
                int passCount = ParamConstants.WAFER_DIE_TOTAL - totalFail;
                if (passCount < 0) passCount = 0;
                double yield = (double)passCount / ParamConstants.WAFER_DIE_TOTAL * 100.0;

                results.Add(new YieldResult
                {
                    WaferId      = wid,
                    PassCount    = passCount,
                    FailCount    = totalFail,
                    MeasuredDies = dies.Count,
                    Yield        = yield
                });
            }
            return results;
        }
    }
}
