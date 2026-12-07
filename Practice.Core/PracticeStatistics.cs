using System;
using System.Collections.Generic;

namespace TypingPractice.Core
{
    /// <summary>
    /// P1-4：按本地日（stat_date）分组的一行统计。纯 POCO，零平台类型，
    /// 将来 MAUI / Avalonia 客户端可直接链接 Practice.Core 复用同一套口径。
    /// </summary>
    public sealed class DailyPracticeStat
    {
        public string StatDate { get; set; }
        public int Segments { get; set; }
        public long CharCount { get; set; }
        public long Keystrokes { get; set; }
        public double DurationSec { get; set; }
        public double AverageSpeed { get; set; }
        public double MaxSpeed { get; set; }
        public double MinSpeed { get; set; }
    }

    /// <summary>一次「可见范围全量」统计的结果。UI 只负责格式化展示。</summary>
    public sealed class PracticeStatisticsResult
    {
        public int Segments { get; set; }
        public long CharCount { get; set; }
        public long Keystrokes { get; set; }
        public long Backspaces { get; set; }
        public long Corrections { get; set; }
        public long Errors { get; set; }
        public long TypedWords { get; set; }
        public double DurationSec { get; set; }

        /// <summary>速度/击键/码长按「段」简单平均，与屏幕成绩列的口径一致，不做加权。</summary>
        public double AverageSpeed { get; set; }
        public double AverageKeystrokeRate { get; set; }
        public double AverageCodeLength { get; set; }
        public double MaxSpeed { get; set; }
        public double MinSpeed { get; set; }

        public int RetypeSegments { get; set; }
        public int PendingDeleteSegments { get; set; }
        public string FirstStatDate { get; set; }
        public string LastStatDate { get; set; }
        public IList<DailyPracticeStat> ByDay { get; set; }
    }

    /// <summary>
    /// 纯计算：输入已经过权限过滤的记录集合，不查存储、不认识登录、不碰 UI。
    /// 这里不做任何四舍五入，格式化一律留给平台层。
    /// </summary>
    public static class PracticeStatistics
    {
        public static PracticeStatisticsResult 计算(IReadOnlyList<PracticeRecord> 记录)
        {
            PracticeStatisticsResult 总 = new PracticeStatisticsResult();
            总.ByDay = new List<DailyPracticeStat>();
            总.FirstStatDate = "";
            总.LastStatDate = "";
            if (记录 == null) return 总;

            SortedDictionary<string, DailyPracticeStat> 日表 =
                new SortedDictionary<string, DailyPracticeStat>(StringComparer.Ordinal);
            SortedDictionary<string, double> 日速度和 = new SortedDictionary<string, double>(StringComparer.Ordinal);
            SortedDictionary<string, int> 日速度段 = new SortedDictionary<string, int>(StringComparer.Ordinal);

            int 速度段 = 0, 击键段 = 0, 码长段 = 0;
            double 速度和 = 0, 击键和 = 0, 码长和 = 0;
            bool 有速度 = false;

            foreach (PracticeRecord r in 记录)
            {
                if (r == null) continue;
                总.Segments++;
                总.CharCount += 整(r.CharCount);
                总.Keystrokes += 整(r.Keystrokes);
                总.Backspaces += 整(r.Backspaces);
                总.Corrections += 整(r.Corrections);
                总.Errors += 整(r.Errors);
                总.TypedWords += 整(r.TypedWords);
                总.DurationSec += 双(r.DurationSec);
                if (r.IsRetype) 总.RetypeSegments++;
                if (r.DeleteState == 1) 总.PendingDeleteSegments++;

                if (r.Speed.HasValue)
                {
                    double v = r.Speed.Value;
                    速度和 += v; 速度段++;
                    if (!有速度) { 总.MaxSpeed = v; 总.MinSpeed = v; 有速度 = true; }
                    else { if (v > 总.MaxSpeed) 总.MaxSpeed = v; if (v < 总.MinSpeed) 总.MinSpeed = v; }
                }
                if (r.KeystrokeRate.HasValue) { 击键和 += r.KeystrokeRate.Value; 击键段++; }
                if (r.CodeLength.HasValue) { 码长和 += r.CodeLength.Value; 码长段++; }

                string key = string.IsNullOrEmpty(r.StatDate) ? "(无日期)" : r.StatDate;
                DailyPracticeStat d;
                if (!日表.TryGetValue(key, out d))
                {
                    d = new DailyPracticeStat();
                    d.StatDate = key;
                    日表.Add(key, d);
                    日速度和.Add(key, 0);
                    日速度段.Add(key, 0);
                }
                d.Segments++;
                d.CharCount += 整(r.CharCount);
                d.Keystrokes += 整(r.Keystrokes);
                d.DurationSec += 双(r.DurationSec);
                if (r.Speed.HasValue)
                {
                    double v = r.Speed.Value;
                    日速度和[key] = 日速度和[key] + v;
                    int n = 日速度段[key] + 1;
                    日速度段[key] = n;
                    if (n == 1) { d.MaxSpeed = v; d.MinSpeed = v; }
                    else { if (v > d.MaxSpeed) d.MaxSpeed = v; if (v < d.MinSpeed) d.MinSpeed = v; }
                    d.AverageSpeed = 日速度和[key] / n;
                }
            }

            总.AverageSpeed = 平均(速度和, 速度段);
            总.AverageKeystrokeRate = 平均(击键和, 击键段);
            总.AverageCodeLength = 平均(码长和, 码长段);

            foreach (KeyValuePair<string, DailyPracticeStat> kv in 日表)
            {
                if (string.IsNullOrEmpty(总.FirstStatDate)) 总.FirstStatDate = kv.Key;
                总.LastStatDate = kv.Key;
                总.ByDay.Add(kv.Value);
            }
            return 总;
        }

        private static long 整(int? v) { return v.HasValue ? (long)v.Value : 0L; }
        private static double 双(double? v) { return v.HasValue ? v.Value : 0.0; }
        private static double 平均(double sum, int n) { return n > 0 ? sum / n : 0.0; }
    }
}
