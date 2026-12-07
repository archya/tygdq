using System;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using TypingPractice.Core;
using WindowsFormsApplication2;
using WindowsFormsApplication2.本地账号;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// 平台层快照工厂：把成绩表最后一行（用户在屏幕上看到的本段成绩）与 Glob 标量
    /// 装进 Core 的 PracticeRecord，再交给 IPracticeStore。Core 不认识任何控件。
    ///
    /// 必须在结算块内当场调用：后面自动发文模式下会调 F3() 重置全局状态，
    /// 延迟到 timer 或关窗口再取值就全变成下一段的数据了。
    /// </summary>
    public static class PracticeSnapshot
    {
        private static readonly IPracticeStore Store = new SqlitePracticeStore();

        /// <summary>
        /// grid 的末行必须是刚写入的本段成绩行（13 列）；调用点在 2055 追加累计平均行之前。
        /// 该方法可能抛异常，调用方一律用 try/catch 静默隔离，绝不让跟打主流程受影响。
        /// </summary>
        public static void 保存本段成绩(DataGridView grid, string articleTitle)
        {
            if (grid == null || grid.Rows.Count == 0) return;
            DataGridViewRow row = grid.Rows[grid.Rows.Count - 1];
            if (row.Cells.Count < 13) return;

            string[] c = new string[13];
            for (int i = 0; i < 13; i++)
            {
                object v = row.Cells[i].Value;
                c[i] = v == null ? "" : Convert.ToString(v);
            }

            DateTime finished = DateTime.UtcNow;
            int offset = (int)TimeZoneInfo.Local.GetUtcOffset(finished).TotalMinutes;
            double? 用时 = 取双(c[11]);
            DateTime started = 用时.HasValue ? finished.AddSeconds(-用时.Value) : finished;

            PracticeRecord r = new PracticeRecord
            {
                ClientId = Guid.NewGuid().ToString("N"),
                DeviceId = LocalAccountSession.DeviceId,
                AccountId = LocalAccountSession.CurrentAccountId,
                AccountDisplayName = LocalAccountSession.CurrentDisplayName,
                StartedAtUtc = SqlitePracticeStore.Utc(started),
                FinishedAtUtc = SqlitePracticeStore.Utc(finished),
                TzOffsetMinutes = offset,
                StatDate = finished.AddMinutes(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),

                ArticleTitle = articleTitle,
                SegmentNo = c[2],
                GroupName = c[12],
                IsRetype = Glob.ReTypePD,

                Speed = 取双(c[3]),
                KeystrokeRate = 取双(c[4]),
                CodeLength = 取双(c[5]),
                Backspaces = 取整(c[6]),
                Errors = 取整(c[7]),
                Keystrokes = 取整(c[8]),
                CharCount = 取整(c[9]),
                TypedWords = 取整(c[10]),
                DurationSec = 用时,

                RawGoal = Glob.theLastGoal,
                IniTotalAtFinish = Glob.TextLenAll,
                AppVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString(),

                // outbox 与两阶段软删除的初始状态，现在就落列，以后补列要做迁移。
                SyncState = 0,
                RetryCount = 0,
                DeleteState = 0,

                // theLastGoal 只在生成发文文本时才刷新，不一定属于本段；
                // 这里额外留下本段 13 列原始文本作为必定新鲜、可回溯的屏幕成绩证据。
                DetailJson = 行文本Json(c)
            };

            // P0.5 第 5 步：AccessPolicy 对成绩 Create 恒放行（跟打主流程不能被权限阻断）。
            // 这里刻意不插 Check：恒 Allow 只是形式主义，还会给调用方的 try/catch
            // 静默隔离路径多添一个异常面。「成绩 U 禁止」由 IPracticeStore 没有
            // Update 方法、SqlitePracticeStore 的 UPDATE 只改 delete_state 天然保证。
            Store.Append(r);
        }

        private static double? 取双(string s)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture, out v) ? (double?)v : null;
        }

        private static int? 取整(string s)
        {
            double v;
            if (!double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture, out v)) return null;
            return (int)Math.Round(v, MidpointRounding.AwayFromZero);
        }

        private static string 行文本Json(string[] c)
        {
            StringBuilder sb = new StringBuilder("{\"row\":[");
            for (int i = 0; i < c.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(转义(c[i])).Append('"');
            }
            return sb.Append("]}").ToString();
        }

        private static string 转义(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder b = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (ch < 0x20) b.Append("\\u").Append(((int)ch).ToString("x4"));
                        else b.Append(ch);
                        break;
                }
            }
            return b.ToString();
        }
    }
}
