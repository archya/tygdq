using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TypingPractice.Core;
using WindowsFormsApplication2.本地账号;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-4：统计与导出共用的「可见范围全量读取」+ CSV 序列化 / 落盘。
    /// 纯平台层（文件 IO 不进 Core），Core 只放 PracticeStatistics 纯计算。
    ///
    /// 两条硬约束：
    /// 1) SqlitePracticeStore.Query 固定 ORDER BY id DESC LIMIT 500 OFFSET n，
    ///    必须循环分页才能拿到全量；最多 200 页（10 万段）防止数据异常时死循环。
    /// 2) 查询条件一律由 PracticeQueryPolicy.生成() 产出（ScopeOf 覆盖 AccountId），
    ///    再逐行用 Check(PracticeRecord, Export) 兜一次；固定 IncludeDeleted=false，
    ///    导出与统计都不受窗口「显示已逻辑删除」开关影响，绝不把 state=2 带出去。
    /// </summary>
    public static class PracticeExport
    {
        public const int 每页 = 500;
        public const int 最多页数 = 200;

        private static readonly string[] 列头 = new string[] {
            "完成时间（本地）", "完成时间（UTC）", "本地日 stat_date", "时区偏移（分）",
            "文章", "段号", "群", "重打",
            "速度", "击键", "码长", "字数", "键数", "回改数", "退格数", "错字数", "用时（秒）", "打词",
            "账号名（快照）", "account_id", "身份标识", "client_id", "device_id",
            "删除状态", "删除原因", "app_version"
        };

        /// <summary>取当前主体可见范围内的全部未逻辑删除成绩（含 state=1 待确认删除）。</summary>
        public static IReadOnlyList<PracticeRecord> 取全量(IPracticeStore store, Principal 主体)
        {
            List<PracticeRecord> 全部 = new List<PracticeRecord>();
            if (store == null) return 全部;
            if (主体 == null) 主体 = Principal.Guest();
            for (int 页 = 0; 页 < 最多页数; 页++)
            {
                PracticeQuery 过滤 = new PracticeQuery();
                过滤.Limit = 每页;
                过滤.Offset = 页 * 每页;
                过滤.IncludeDeleted = false;
                PracticeQuery q = PracticeQueryPolicy.生成(过滤);
                IReadOnlyList<PracticeRecord> 一页 = store.Query(q);
                foreach (PracticeRecord r in 一页)
                {
                    // 二次防御：即使总门槛对非 admin 恒 Allow，逐行也会把别人的段挡掉。
                    Decision d = AccessPolicy.Check(主体, ResourceKind.PracticeRecord,
                        Operation.Export, r.AccountId, false, false);
                    if (d.Allowed) 全部.Add(r);
                }
                if (一页.Count < 每页) break;
            }
            return 全部;
        }

        /// <summary>先在内存拼完整 CSV 文本，再一次写盘：写失败不会留下半成品文件。</summary>
        public static string 生成Csv(IReadOnlyList<PracticeRecord> 列表)
        {
            StringBuilder b = new StringBuilder();
            加行(b, 列头);
            if (列表 != null)
                foreach (PracticeRecord r in 列表) 加行(b, 行值(r));
            return b.ToString();
        }

        /// <summary>UTF-8 with BOM：Excel 直接打开中文表头与文章名不乱码。</summary>
        public static void 写文件(string 路径, string csv)
        {
            File.WriteAllText(路径, csv, new UTF8Encoding(true));
        }

        /// <summary>可见范围的简短中文名，供统计窗口与审计 detail 共用。</summary>
        public static string 范围文本(Principal 主体)
        {
            VisibleScope s = AccessPolicy.ScopeOf(主体);
            return s == VisibleScope.All ? "全部账号"
                : s == VisibleScope.Guest ? "仅内置访客段 (guest)" : "仅自己的段";
        }

        /// <summary>审计 detail：只记范围 / 行数 / 日期跨度 / 待确认段数，不记成绩数值或路径。</summary>
        public static string 审计细节(Principal 主体, IReadOnlyList<PracticeRecord> 列表)
        {
            string 首 = "", 末 = "";
            int 待确认 = 0;
            if (列表 != null)
                foreach (PracticeRecord r in 列表)
                {
                    if (r == null) continue;
                    if (r.DeleteState == 1) 待确认++;
                    string d = 空(r.StatDate);
                    if (d.Length == 0) continue;
                    if (首.Length == 0 || string.CompareOrdinal(d, 首) < 0) 首 = d;
                    if (末.Length == 0 || string.CompareOrdinal(d, 末) > 0) 末 = d;
                }
            return "范围=" + 范围文本(主体)
                + "；行数=" + (列表 == null ? 0 : 列表.Count).ToString(CultureInfo.InvariantCulture)
                + "；日期=" + (首.Length == 0 ? "(无)" : 首 + "~" + 末)
                + "；含待确认删除=" + 待确认.ToString(CultureInfo.InvariantCulture)
                + "；含已逻辑删除=否";
        }

        private static string[] 行值(PracticeRecord r)
        {
            return new string[] {
                本地时间(r.FinishedAtUtc, r.TzOffsetMinutes),
                空(r.FinishedAtUtc),
                空(r.StatDate),
                r.TzOffsetMinutes.ToString(CultureInfo.InvariantCulture),
                空(r.ArticleTitle), 空(r.SegmentNo), 空(r.GroupName),
                r.IsRetype ? "是" : "",
                数(r.Speed), 数(r.KeystrokeRate), 数(r.CodeLength),
                整(r.CharCount), 整(r.Keystrokes), 整(r.Corrections), 整(r.Backspaces), 整(r.Errors),
                数(r.DurationSec), 整(r.TypedWords),
                空(r.AccountDisplayName), 空(r.AccountId),
                string.Equals(r.AccountId, LocalAccountStore.访客Id, StringComparison.OrdinalIgnoreCase)
                    ? "内置访客段" : "具名账号段",
                空(r.ClientId), 空(r.DeviceId),
                状态文本(r.DeleteState), 空(r.DeleteReason), 空(r.AppVersion)
            };
        }

        private static void 加行(StringBuilder b, string[] 值)
        {
            for (int i = 0; i < 值.Length; i++)
            {
                if (i > 0) b.Append(',');
                b.Append(转义(值[i]));
            }
            b.Append("\r\n");
        }

        /// <summary>字段含逗号 / 引号 / 回车 / 换行时双引号包裹，内部引号写成两个。</summary>
        private static string 转义(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        // 与 HistoryForm.本地时间 / 数 / 整 / 空 / 状态文本 同口径；
        // 复制而非改动已验收的窗口类，避免把 private 工具方法暴露出去。
        private static string 本地时间(string utc, int tz)
        {
            DateTime t;
            if (string.IsNullOrEmpty(utc) || !DateTime.TryParse(utc, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out t)) return 空(utc);
            return t.ToUniversalTime().AddMinutes(tz)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string 状态文本(int s)
        {
            return s == 1 ? "待确认删除" : s == 2 ? "已逻辑删除" : "正常";
        }

        private static string 空(string s) { return string.IsNullOrEmpty(s) ? "" : s; }

        private static string 数(double? v)
        {
            return v.HasValue ? v.Value.ToString("0.00", CultureInfo.InvariantCulture) : "";
        }

        private static string 整(int? v)
        {
            return v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "";
        }
    }
}
