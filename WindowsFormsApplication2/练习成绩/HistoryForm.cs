using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using TypingPractice.Core;
using WindowsFormsApplication2.本地账号;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-1b：只读「历史成绩」窗口。纯代码构造，不动 Designer；本步不放任何删除按钮（P1-2 才做）。
    ///
    /// 三条硬约束：
    /// 1) 查询条件一律由 PracticeQueryPolicy.生成() 产出，UI 不自己拼 account_id，
    ///    也不提供「全部账号」绕过开关；逐行再用 AccessPolicy.Check(Read) 兜一次。
    /// 2) 身份消歧看 account_id 而不是显示名：内置访客段是保留串 "guest"，
    ///    名为 guest 的具名账号写的是自己的 GUID，所以两者在表里物理隔离。
    /// 3) 详情区不拿 raw_goal 当本段证据（实测常为空），改展示 detail_json 里
    ///    必定新鲜的 13 列屏幕成绩；account_display_name 是快照，绝不回查账号表。
    /// </summary>
    public sealed class HistoryForm : Form
    {
        private const int 每页 = 500;

        /// <summary>与 FormType.Designer.cs 中 dataGridView1 的列顺序一一对应。</summary>
        private static readonly string[] 行列标签 = new string[] {
            "序", "时间", "段号", "速度", "击键", "码长", "回改", "错字",
            "键数", "字数", "打词", "用时", "群"
        };

        private readonly IPracticeStore store = new SqlitePracticeStore();
        private readonly DataGridView grid = new DataGridView();
        private readonly TextBox 详情 = new TextBox();
        private readonly Label 说明 = new Label();
        private readonly Label 状态 = new Label();
        private readonly Button 上一页 = new Button();
        private readonly Button 下一页 = new Button();
        private readonly Button 刷新 = new Button();

        private IList<PracticeRecord> 当前页 = new List<PracticeRecord>();
        private int offset = 0;
        private bool 载入中 = false;

        public HistoryForm()
        {
            this.Text = "历史成绩（只读）";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Size = new Size(1180, 720);
            this.MinimumSize = new Size(900, 520);
            this.ShowIcon = false;

            Panel 顶部 = new Panel();
            顶部.Dock = DockStyle.Top;
            顶部.Height = 78;

            说明.Text = "只读窗口：可见范围由当前登录身份决定，不提供跨账号查看开关；本页不含删除入口。";
            说明.Location = new Point(12, 10);
            说明.AutoSize = true;

            状态.Location = new Point(12, 32);
            状态.AutoSize = true;
            状态.Text = "载入中…";

            上一页.Text = "上一页";
            上一页.Location = new Point(12, 54);
            上一页.Size = new Size(80, 24);
            上一页.Click += delegate(object s, EventArgs e)
            {
                if (offset >= 每页) { offset -= 每页; 载入(); }
            };

            下一页.Text = "下一页";
            下一页.Location = new Point(98, 54);
            下一页.Size = new Size(80, 24);
            下一页.Click += delegate(object s, EventArgs e)
            {
                if (当前页.Count >= 每页) { offset += 每页; 载入(); }
            };

            刷新.Text = "刷新";
            刷新.Location = new Point(184, 54);
            刷新.Size = new Size(80, 24);
            刷新.Click += delegate(object s, EventArgs e) { 载入(); };

            顶部.Controls.AddRange(new Control[] { 说明, 状态, 上一页, 下一页, 刷新 });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AllowUserToOrderColumns = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ScrollBars = ScrollBars.Both;
            grid.SelectionChanged += delegate(object s, EventArgs e) { if (!载入中) 显示详情(); };
            建列();

            Panel 上 = new Panel();
            上.Dock = DockStyle.Fill;
            上.Controls.Add(grid);

            Panel 下 = new Panel();
            下.Dock = DockStyle.Bottom;
            下.Height = 230;
            详情.Dock = DockStyle.Fill;
            详情.Multiline = true;
            详情.ReadOnly = true;
            详情.ScrollBars = ScrollBars.Both;
            详情.WordWrap = false;
            详情.BackColor = Color.White;
            详情.Text = "选中一行查看详情。";
            Label 详情标题 = new Label();
            详情标题.Text = "本段详情（身份 / 时间口径 / 屏幕成绩 13 列）";
            详情标题.Dock = DockStyle.Top;
            详情标题.Height = 20;
            下.Controls.Add(详情);      // Fill 先加
            下.Controls.Add(详情标题);  // Top 后加

            // Dock 顺序：先 Fill，再 Bottom，最后 Top。
            this.Controls.Add(上);
            this.Controls.Add(下);
            this.Controls.Add(顶部);

            载入();
        }

        private void 建列()
        {
            加列("完成时间（本地）", 150);
            加列("文章", 140);
            加列("段号", 60);
            加列("群", 90);
            加列("速度", 70);
            加列("击键", 70);
            加列("码长", 70);
            加列("字数", 70);
            加列("错字", 60);
            加列("用时(秒)", 80);
            加列("重打", 50);
            加列("账号名（快照）", 110);
            加列("身份标识", 110);
            加列("account_id", 250);
            加列("状态", 110);
            加列("client_id", 250);
        }

        private void 加列(string 名, int 宽)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = 名;
            c.Name = 名;
            c.Width = 宽;
            c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(c);
        }

        private void 载入()
        {
            try
            {
                PracticeQuery 过滤 = new PracticeQuery();
                过滤.Limit = 每页;
                过滤.Offset = offset;
                // 默认 false：只看 delete_state < 2。state=1「待确认删除」仍会查出，由状态列标注。
                过滤.IncludeDeleted = false;

                PracticeQuery q = PracticeQueryPolicy.生成(过滤);
                Principal 主体 = LocalAccountSession.当前主体();
                List<PracticeRecord> 可见 = new List<PracticeRecord>();
                foreach (PracticeRecord r in store.Query(q))
                {
                    // 二次防御：策略已按 ScopeOf 覆盖 account_id，这里逐行再过一次 Read，
                    // 保证即使存储层被绕过，UI 也不会把越权的行画出来。
                    Decision d = AccessPolicy.Check(主体, ResourceKind.PracticeRecord,
                        Operation.Read, r.AccountId, false, false);
                    if (d.Allowed) 可见.Add(r);
                }
                当前页 = 可见;
                填表(可见);

                VisibleScope scope = AccessPolicy.ScopeOf(主体);
                string 范围 = scope == VisibleScope.All ? "全部账号"
                    : scope == VisibleScope.Guest ? "仅内置访客段 (guest)" : "仅自己的段";
                状态.Text = "可见范围：" + 范围
                    + " | 当前身份：" + LocalAccountSession.CurrentDisplayName
                    + " | 第 " + (offset / 每页 + 1).ToString(CultureInfo.InvariantCulture) + " 页"
                    + " | 本页 " + 可见.Count.ToString(CultureInfo.InvariantCulture) + " 段";
                if (可见.Count == 0 && scope != VisibleScope.All)
                    状态.Text += "（当前身份看不到具名账号的段；如需查看请到「菜单 → 本地账号」登录相应账号或管理员）";

                上一页.Enabled = offset > 0;
                下一页.Enabled = 可见.Count >= 每页;
            }
            catch (Exception ex)
            {
                当前页 = new List<PracticeRecord>();
                载入中 = true;
                grid.Rows.Clear();
                载入中 = false;
                状态.Text = "读取历史成绩失败：" + ex.Message;
                详情.Text = "读取历史成绩失败：\r\n" + ex.ToString()
                    + "\r\n\r\n窗口保持只读，不会影响正在进行的跟打。";
                上一页.Enabled = false;
                下一页.Enabled = false;
            }
        }

        private void 填表(IList<PracticeRecord> 列表)
        {
            载入中 = true;
            grid.Rows.Clear();
            foreach (PracticeRecord r in 列表)
            {
                grid.Rows.Add(
                    本地时间(r.FinishedAtUtc, r.TzOffsetMinutes),
                    空(r.ArticleTitle),
                    空(r.SegmentNo),
                    空(r.GroupName),
                    数(r.Speed),
                    数(r.KeystrokeRate),
                    数(r.CodeLength),
                    整(r.CharCount),
                    整(r.Errors),
                    数(r.DurationSec),
                    r.IsRetype ? "是" : "",
                    空(r.AccountDisplayName),
                    是内置访客段(r) ? "内置访客段" : "具名账号段",
                    空(r.AccountId),
                    状态文本(r.DeleteState),
                    空(r.ClientId));
            }
            if (grid.Rows.Count > 0) grid.CurrentCell = grid.Rows[0].Cells[0];
            载入中 = false;
            显示详情();
        }

        private void 显示详情()
        {
            if (载入中) return;
            int idx = grid.CurrentCell == null ? -1 : grid.CurrentCell.RowIndex;
            if (idx < 0 || idx >= 当前页.Count)
            {
                详情.Text = "选中一行查看详情。";
                return;
            }
            PracticeRecord r = 当前页[idx];
            StringBuilder b = new StringBuilder();
            b.AppendLine("client_id：" + 空(r.ClientId) + "   （每段唯一，P1-2 软删 / 恢复按它定位）");
            b.AppendLine("account_id：" + 空(r.AccountId) + "   （写入瞬间的 GUID 快照；删账号后仍保留，不回查账号表）");
            b.AppendLine("身份标识：" + (是内置访客段(r) ? "内置访客段" : "具名账号段")
                + "；显示名：" + 空(r.AccountDisplayName)
                + "（判定依据是 account_id 而不是名字；名为 guest 的具名账号属于具名账号段）");
            b.AppendLine("完成(UTC)：" + 空(r.FinishedAtUtc)
                + "；本地时间：" + 本地时间(r.FinishedAtUtc, r.TzOffsetMinutes)
                + "；时区偏移(分)：" + r.TzOffsetMinutes.ToString(CultureInfo.InvariantCulture)
                + "；本地日 stat_date：" + 空(r.StatDate));
            b.AppendLine("文章：" + 空(r.ArticleTitle) + "；段号：" + 空(r.SegmentNo)
                + "；群：" + 空(r.GroupName) + "；重打：" + (r.IsRetype ? "是" : "否"));
            b.AppendLine("device_id：" + 空(r.DeviceId)
                + "；app_version：" + 空(r.AppVersion)
                + "；ini 累计总字数：" + 整(r.IniTotalAtFinish));
            b.AppendLine("删除状态：" + 状态文本(r.DeleteState)
                + "；发起：" + 空(r.DeleteRequestedAtUtc)
                + "；确认：" + 空(r.DeleteConfirmedAtUtc)
                + "；操作者：" + 空(r.DeleteOperator)
                + "；原因：" + 空(r.DeleteReason));
            b.AppendLine();
            b.AppendLine("【对照原文 raw_goal】");
            if (string.IsNullOrEmpty(r.RawGoal))
                b.AppendLine("  原文未刷新：原程序只在生成发文文本时才更新 Glob.theLastGoal，本段没有可回溯全文；下方 13 列才是必定新鲜的屏幕成绩证据。");
            else b.AppendLine(r.RawGoal);
            b.AppendLine();
            b.AppendLine("【本段屏幕成绩 13 列（detail_json 原始值）】");
            b.Append(解析13列(r.DetailJson));
            详情.Text = b.ToString();
            详情.SelectionStart = 0;
            详情.SelectionLength = 0;
        }

        /// <summary>
        /// detail_json 是 PracticeSnapshot.行文本Json() 手搓的 {"row":["..."]}，
        /// 不引第三方 JSON 库；按 JSON 字符串转义规则逐个解出 13 列。
        /// </summary>
        private static string 解析13列(string json)
        {
            if (string.IsNullOrEmpty(json)) return "  （无）\r\n";
            int p = json.IndexOf("\"row\"", StringComparison.Ordinal);
            if (p < 0) return "  " + json + "\r\n";
            int lb = json.IndexOf('[', p);
            if (lb < 0) return "  " + json + "\r\n";

            List<string> 值 = new List<string>();
            int i = lb + 1;
            while (i < json.Length)
            {
                while (i < json.Length && (char.IsWhiteSpace(json[i]) || json[i] == ',')) i++;
                if (i >= json.Length || json[i] == ']') break;
                if (json[i] != '"') { i++; continue; }
                i++;
                StringBuilder s = new StringBuilder();
                while (i < json.Length && json[i] != '"')
                {
                    if (json[i] == '\\' && i + 1 < json.Length)
                    {
                        char n = json[++i];
                        switch (n)
                        {
                            case 'n': s.Append('\n'); break;
                            case 'r': s.Append('\r'); break;
                            case 't': s.Append('\t'); break;
                            case 'u':
                                if (i + 4 < json.Length)
                                {
                                    int code;
                                    if (int.TryParse(json.Substring(i + 1, 4),
                                            NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    {
                                        s.Append((char)code);
                                        i += 4;
                                    }
                                }
                                break;
                            default: s.Append(n); break;
                        }
                        i++;
                    }
                    else { s.Append(json[i]); i++; }
                }
                i++;
                值.Add(s.ToString());
            }

            if (值.Count == 0) return "  （无有效列）\r\n";
            StringBuilder b = new StringBuilder();
            for (int k = 0; k < 值.Count; k++)
            {
                string 名 = k < 行列标签.Length ? 行列标签[k] : "列" + (k + 1).ToString(CultureInfo.InvariantCulture);
                b.Append("  ").Append((k + 1).ToString("00", CultureInfo.InvariantCulture))
                    .Append(" ").Append(名).Append("：").AppendLine(值[k]);
            }
            return b.ToString();
        }

        private static bool 是内置访客段(PracticeRecord r)
        {
            return r != null && string.Equals(r.AccountId, LocalAccountStore.访客Id,
                StringComparison.OrdinalIgnoreCase);
        }

        private static string 状态文本(int s)
        {
            return s == 1 ? "待确认删除" : s == 2 ? "已逻辑删除" : "正常";
        }

        private static string 本地时间(string utc, int tz)
        {
            DateTime t;
            if (string.IsNullOrEmpty(utc) || !DateTime.TryParse(utc, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out t)) return 空(utc);
            return t.ToUniversalTime().AddMinutes(tz)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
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
