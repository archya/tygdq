using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using TypingPractice.Core;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// P1-6 审计日志只读查看窗口。纯代码构造，不动 Designer。
    ///
    /// 硬约束：
    /// 1) 打开窗口先过 AccessPolicy.Check(AuditLog, Read)（仅 admin、且必须先改掉初始密码），
    ///    菜单层另有一道启用判断；无权限时不查库、只显示拒绝原因，窗口内再兜一次。
    /// 2) 全程只有 SELECT：SqliteAccountStore.查询审计() 在自己的连接上开 PRAGMA query_only，
    ///    不提供任何 UPDATE / DELETE / INSERT 入口，打开 / 翻页 / 筛选都不写审计。
    /// 3) 审计是 append-only 快照：操作者下拉取 audit_log 自身的 distinct actor，
    ///    绝不回查账号表（账号删除后历史记录仍可筛）；时间按 rowid 倒序（event_id 是 GUID，
    ///    按它排序不是写入顺序）。
    /// 4) 只展示审计表里的字段，绝不读取 salt / hash / 成绩原文；详情区给出完整
    ///    account_id 与 event_id，表格列只放摘要。
    /// </summary>
    public sealed class AuditLogForm : Form
    {
        private const int 每页 = 200;

        private sealed class 选项
        {
            public string Text;
            public string Value;
            public override string ToString() { return Text; }
        }

        private readonly SqliteAccountStore db = new SqliteAccountStore(new _Ini("Ttyping.ty"));
        private readonly bool 有权;
        private readonly string 拒绝原因;

        private readonly DataGridView grid = new DataGridView();
        private readonly TextBox 详情 = new TextBox();
        private readonly Label 说明 = new Label();
        private readonly Label 状态 = new Label();
        private readonly ComboBox 动作 = new ComboBox();
        private readonly ComboBox 结果 = new ComboBox();
        private readonly ComboBox 时间 = new ComboBox();
        private readonly ComboBox 操作者 = new ComboBox();
        private readonly TextBox 关键词 = new TextBox();
        private readonly Button 查询 = new Button();
        private readonly Button 重置 = new Button();
        private readonly Button 上一页 = new Button();
        private readonly Button 下一页 = new Button();
        private readonly Button 刷新 = new Button();

        private IList<AuditLogRow> 当前页 = new List<AuditLogRow>();
        private int offset = 0;
        private bool 已填下拉 = false;

        public AuditLogForm()
        {
            Principal actor = LocalAccountSession.当前主体();
            Decision d = AccessPolicy.Check(actor, ResourceKind.AuditLog, Operation.Read,
                null, false, false);
            有权 = d.Allowed;
            拒绝原因 = d.Reason;

            this.Text = "审计日志（只读，仅管理员）";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Size = new Size(1180, 700);
            this.MinimumSize = new Size(1000, 520);
            this.ShowIcon = false;

            Panel 顶部 = new Panel();
            顶部.Dock = DockStyle.Top;
            顶部.Height = 116;

            说明.Text = "审计日志为 append-only：只能查看，不能修改或删除。按写入顺序倒序（rowid），可按动作 / 结果 / 时间 / 操作者 / 详情关键词筛选；打开、翻页、筛选都不写审计。";
            说明.Location = new Point(12, 8);
            说明.AutoSize = true;
            顶部.Controls.Add(说明);

            状态.Location = new Point(12, 30);
            状态.AutoSize = true;
            状态.Text = "载入中…";
            顶部.Controls.Add(状态);

            顶部.Controls.Add(标签("动作", 12, 58));
            初始化下拉(动作, 48, 54, 180);
            顶部.Controls.Add(标签("结果", 240, 58));
            初始化下拉(结果, 276, 54, 90);
            顶部.Controls.Add(标签("时间", 378, 58));
            初始化下拉(时间, 414, 54, 110);
            顶部.Controls.Add(标签("操作者", 536, 58));
            初始化下拉(操作者, 588, 54, 210);
            顶部.Controls.Add(标签("详情包含", 810, 58));
            关键词.Location = new Point(876, 54);
            关键词.Size = new Size(150, 24);
            顶部.Controls.Add(关键词);

            查询.Text = "查询";
            查询.Location = new Point(1038, 54);
            查询.Size = new Size(60, 24);
            查询.Click += delegate(object s, EventArgs e) { offset = 0; 载入(); };
            顶部.Controls.Add(查询);

            上一页.Text = "上一页";
            上一页.Location = new Point(12, 84);
            上一页.Size = new Size(80, 24);
            上一页.Click += delegate(object s, EventArgs e)
            {
                if (offset >= 每页) { offset -= 每页; 载入(); }
            };
            顶部.Controls.Add(上一页);

            下一页.Text = "下一页";
            下一页.Location = new Point(98, 84);
            下一页.Size = new Size(80, 24);
            下一页.Click += delegate(object s, EventArgs e)
            {
                if (当前页.Count >= 每页) { offset += 每页; 载入(); }
            };
            顶部.Controls.Add(下一页);

            刷新.Text = "刷新";
            刷新.Location = new Point(184, 84);
            刷新.Size = new Size(80, 24);
            刷新.Click += delegate(object s, EventArgs e) { 载入(); };
            顶部.Controls.Add(刷新);

            重置.Text = "重置筛选";
            重置.Location = new Point(270, 84);
            重置.Size = new Size(88, 24);
            重置.Click += delegate(object s, EventArgs e)
            {
                if (已填下拉)
                {
                    动作.SelectedIndex = 0;
                    结果.SelectedIndex = 0;
                    时间.SelectedIndex = 0;
                    操作者.SelectedIndex = 0;
                }
                关键词.Text = "";
                offset = 0;
                载入();
            };
            顶部.Controls.Add(重置);

            this.Controls.Add(顶部);

            grid.Location = new Point(12, 124);
            grid.Size = new Size(1140, 420);
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.Columns.Add("时间", "时间（本地）");
            grid.Columns.Add("动作", "动作");
            grid.Columns.Add("结果", "结果");
            grid.Columns.Add("操作者", "操作者");
            grid.Columns.Add("目标类型", "目标类型");
            grid.Columns.Add("目标ID", "目标 ID");
            grid.Columns.Add("详情", "详情");
            grid.Columns.Add("版本", "版本");
            // DataGridViewColumnCollection.Add(string,string) 返回列索引 int，
            // 不能链式访问 .Width，按索引逐个设置。
            int[] 列宽 = new int[] { 150, 200, 70, 110, 120, 200, 360, 80 };
            for (int i = 0; i < 列宽.Length; i++) grid.Columns[i].Width = 列宽[i];
            grid.Columns[6].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.SelectionChanged += delegate(object s, EventArgs e) { 显示详情(); };
            this.Controls.Add(grid);

            详情.Location = new Point(12, 552);
            详情.Size = new Size(1140, 100);
            详情.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            详情.Multiline = true;
            详情.ReadOnly = true;
            详情.WordWrap = true;
            详情.ScrollBars = ScrollBars.Vertical;
            详情.BackColor = SystemColors.Window;
            this.Controls.Add(详情);

            if (!有权)
            {
                动作.Enabled = 结果.Enabled = 时间.Enabled = 操作者.Enabled = false;
                关键词.Enabled = 查询.Enabled = 重置.Enabled = false;
                上一页.Enabled = 下一页.Enabled = 刷新.Enabled = false;
                grid.Enabled = false;
                状态.Text = "无权查看：" + 拒绝原因;
            }

            载入();
        }

        private static Label 标签(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.AutoSize = true;
            return l;
        }

        private static void 初始化下拉(ComboBox c, int x, int y, int width)
        {
            c.Location = new Point(x, y);
            c.Size = new Size(width, 24);
            c.DropDownStyle = ComboBoxStyle.DropDownList;
        }

        private static string 取值(ComboBox c)
        {
            选项 o = c.SelectedItem as 选项;
            return o == null ? null : o.Value;
        }

        private static string 短(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return id.Length <= 8 ? id : id.Substring(0, 8);
        }

        private static string 时间条件(string v)
        {
            if (v == "today") return SqliteAccountStore.Utc(DateTime.Today.ToUniversalTime());
            if (v == "7") return SqliteAccountStore.Utc(DateTime.UtcNow.AddDays(-7));
            if (v == "30") return SqliteAccountStore.Utc(DateTime.UtcNow.AddDays(-30));
            return null;
        }

        private AuditLogQuery 构造查询()
        {
            AuditLogQuery q = new AuditLogQuery();
            q.Limit = 每页;
            q.Offset = offset;
            q.Action = 取值(动作);
            q.Result = 取值(结果);
            q.ActorAccountId = 取值(操作者);
            q.FromUtc = 时间条件(取值(时间));
            q.Keyword = 关键词.Text.Trim();
            if (string.IsNullOrEmpty(q.Keyword)) q.Keyword = null;
            return q;
        }

        private void 载入()
        {
            if (!有权)
            {
                状态.Text = "无权查看：" + 拒绝原因;
                return;
            }

            try
            {
                AuditLogPage p = db.查询审计(构造查询());
                if (!已填下拉) 填下拉(p);

                当前页 = p.Rows;
                grid.SuspendLayout();
                grid.Rows.Clear();
                foreach (AuditLogRow r in p.Rows)
                {
                    int i = grid.Rows.Add(本地时间(r.OccurredAtUtc), r.Action, r.Result,
                        r.ActorDisplayName, r.TargetType, r.TargetId, r.Detail, r.AppVersion);
                    grid.Rows[i].Tag = r;
                }
                grid.ResumeLayout();
                详情.Text = "";

                上一页.Enabled = offset > 0;
                下一页.Enabled = 当前页.Count >= 每页;
                状态.Text = p.Total == 0
                    ? "共 0 条：没有符合筛选条件的审计记录。"
                    : "共 " + p.Total + " 条；本页 " + 当前页.Count + " 条；从第 "
                        + (offset + 1) + " 条起（按写入顺序倒序）";
            }
            catch (Exception ex)
            {
                // 与历史成绩窗口一致：异常只在状态栏提示，不弹框、不影响跟打。
                状态.Text = "读取审计失败：" + ex.Message;
            }
        }

        private void 填下拉(AuditLogPage p)
        {
            动作.Items.Add(new 选项 { Text = "全部", Value = null });
            foreach (string a in p.Actions)
                动作.Items.Add(new 选项 { Text = a, Value = a });
            动作.SelectedIndex = 0;

            结果.Items.Add(new 选项 { Text = "全部", Value = null });
            结果.Items.Add(new 选项 { Text = "ok", Value = "ok" });
            结果.Items.Add(new 选项 { Text = "denied", Value = "denied" });
            结果.SelectedIndex = 0;

            时间.Items.Add(new 选项 { Text = "全部时间", Value = null });
            时间.Items.Add(new 选项 { Text = "今天", Value = "today" });
            时间.Items.Add(new 选项 { Text = "近 7 天", Value = "7" });
            时间.Items.Add(new 选项 { Text = "近 30 天", Value = "30" });
            时间.SelectedIndex = 0;

            操作者.Items.Add(new 选项 { Text = "全部", Value = null });
            foreach (AuditLogActor a in p.Actors)
                操作者.Items.Add(new 选项 {
                    Text = (string.IsNullOrEmpty(a.Name) ? "(无名称)" : a.Name) + " [" + 短(a.Id) + "]",
                    Value = a.Id
                });
            操作者.SelectedIndex = 0;

            已填下拉 = true;
        }

        private static string 本地时间(string utc)
        {
            if (string.IsNullOrEmpty(utc)) return "";
            DateTime t;
            // RoundtripKind 会保留 "…Z" 的 Utc Kind，再 ToLocalTime 即可还原本地时间；
            // 它不能与 AdjustToUniversal / AssumeLocal / AssumeUniversal 组合，否则 TryParse 抛异常。
            if (DateTime.TryParse(utc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out t))
                return t.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            return utc;
        }

        private void 显示详情()
        {
            if (grid.CurrentRow == null || grid.CurrentRow.Tag == null)
            {
                详情.Text = "";
                return;
            }
            AuditLogRow r = grid.CurrentRow.Tag as AuditLogRow;
            if (r == null) return;
            详情.Text = "event_id：" + r.EventId + "\r\n"
                + "UTC：" + r.OccurredAtUtc + "    本地：" + 本地时间(r.OccurredAtUtc) + "\r\n"
                + "动作：" + r.Action + "    结果：" + r.Result + "\r\n"
                + "操作者：" + r.ActorDisplayName + "    account_id：" + r.ActorAccountId + "\r\n"
                + "目标：" + r.TargetType + " / " + r.TargetId + "\r\n"
                + "版本：" + r.AppVersion + "\r\n"
                + "详情：" + r.Detail;
        }
    }
}
