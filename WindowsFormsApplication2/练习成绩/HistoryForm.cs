using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using TypingPractice.Core;
using WindowsFormsApplication2.本地账号;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-1b 只读「历史成绩」窗口 + P1-2 两阶段软删除 + P1-3 恢复 / 已删除显示。
    /// 纯代码构造，不动 Designer。
    ///
    /// 硬约束：
    /// 1) 查询条件一律由 PracticeQueryPolicy.生成() 产出，UI 不自己拼 account_id，
    ///    也不提供「全部账号」绕过开关；逐行再用 AccessPolicy.Check(Read) 兜一次。
    ///    P1-3 的「显示已逻辑删除」开关只影响是否连 state=2 一起查，
    ///    AccountId 仍由 ScopeOf 覆盖，且仅管理员可勾选。
    /// 2) 身份消歧看 account_id 而不是显示名：内置访客段是保留串 "guest"，
    ///    名为 guest 的具名账号写的是自己的 GUID，所以两者在表里物理隔离。
    /// 3) 详情区不拿 raw_goal 当本段证据（实测常为空），改展示 detail_json 里
    ///    必定新鲜的 13 列屏幕成绩；account_display_name 是快照，绝不回查账号表。
    /// 4) P1-2 删除是跨会话状态机 0 → 1 → 2（另可 1 → 0 撤销）：三个动作都先过
    ///    AccessPolicy.Check(Delete)，只有「确认删除」消费 RequiresReauth 验当前账号密码。
    ///    审计按 ok / denied 写在窗口层，detail 绝不记成绩数值、raw_goal 或密码。
    /// 5) P1-3 恢复是 2 → 0 一步到位（管理员最终决定，不再经过待确认），
    ///    先过 AccessPolicy.Check(Restore)（仅 admin + RequiresReauth），
    ///    弹 RestoreActionForm 验当前管理员密码，再调 IPracticeStore.Restore。
    ///    审计 practice_restore / practice_restore_denied；开关本身纯显示、不记审计。
    /// 6) P1-4 统计 / 导出共用 PracticeExport.取全量()：循环分页 + ScopeOf 覆盖 +
    ///    逐行 Check(PracticeRecord, Export) 兜底；固定 IncludeDeleted=false，不受显示开关影响。
    ///    统计是纯内存展示（不验密、不记审计），导出先过 Check(ResourceKind.Export)
    ///    总门槛、admin 消费 RequiresReauth 验密，再写 CSV + practice_export(_denied) 审计。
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
        private readonly Button 申请删除 = new Button();
        private readonly Button 确认删除 = new Button();
        private readonly Button 撤销申请 = new Button();
        private readonly Button 恢复 = new Button();
        private readonly CheckBox 显示已删除 = new CheckBox();
        private readonly Button 统计 = new Button();
        private readonly Button 导出 = new Button();

        private IList<PracticeRecord> 当前页 = new List<PracticeRecord>();
        private int offset = 0;
        private bool 载入中 = false;

        public HistoryForm()
        {
            this.Text = "历史成绩";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Size = new Size(1180, 720);
            // P1-4：顶部新增「统计」「导出」两个按钮（最右到 x=1054），
            // 最小宽度提到 1080，避免缩小窗口后按钮被裁掉。
            this.MinimumSize = new Size(1080, 520);
            this.ShowIcon = false;

            Panel 顶部 = new Panel();
            顶部.Dock = DockStyle.Top;
            顶部.Height = 78;

            说明.Text = "两阶段软删除：申请 → 待确认删除（可撤销）→ 确认删除（需密码，从列表移除）；管理员可勾选「显示已逻辑删除」并恢复该段；统计 / 导出按当前可见范围全量计算，不含已逻辑删除段。";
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

            申请删除.Text = "申请删除";
            申请删除.Location = new Point(288, 54);
            申请删除.Size = new Size(88, 24);
            申请删除.Click += delegate(object s, EventArgs e) { 申请点击(); };

            确认删除.Text = "确认删除";
            确认删除.Location = new Point(382, 54);
            确认删除.Size = new Size(88, 24);
            确认删除.Click += delegate(object s, EventArgs e) { 确认点击(); };

            撤销申请.Text = "撤销申请";
            撤销申请.Location = new Point(476, 54);
            撤销申请.Size = new Size(88, 24);
            撤销申请.Click += delegate(object s, EventArgs e) { 撤销点击(); };

            恢复.Text = "恢复该段";
            恢复.Location = new Point(570, 54);
            恢复.Size = new Size(88, 24);
            恢复.Click += delegate(object s, EventArgs e) { 恢复点击(); };

            显示已删除.Text = "显示已逻辑删除（仅管理员）";
            显示已删除.Location = new Point(668, 56);
            显示已删除.Size = new Size(196, 22);
            显示已删除.CheckedChanged += delegate(object s, EventArgs e)
            {
                // 开关只改变是否连 state=2 一起查；换集合后 offset 必须归零，否则会落到空页。
                // 纯显示动作，不写库、不记审计。
                offset = 0;
                载入();
            };

            统计.Text = "统计";
            统计.Location = new Point(880, 54);
            统计.Size = new Size(80, 24);
            统计.Click += delegate(object s, EventArgs e) { 统计点击(); };

            导出.Text = "导出 CSV";
            导出.Location = new Point(966, 54);
            导出.Size = new Size(88, 24);
            导出.Click += delegate(object s, EventArgs e) { 导出点击(); };

            顶部.Controls.AddRange(new Control[] {
                说明, 状态, 上一页, 下一页, 刷新, 申请删除, 确认删除, 撤销申请,
                恢复, 显示已删除, 统计, 导出 });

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
            grid.SelectionChanged += delegate(object s, EventArgs e)
            {
                if (!载入中) { 显示详情(); 更新操作按钮(); }
            };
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
            载入(null);
        }

        /// <summary>
        /// 定位ClientId 让操作后刷新能回到同一段；确认删除后该行已查不到，自然落到第一行。
        /// </summary>
        private void 载入(string 定位ClientId)
        {
            try
            {
                Principal 主体 = LocalAccountSession.当前主体();
                // P1-3：开关仅管理员可用。查询条件再与一次 IsAdmin 相与，
                // 即便会话中途变化或复选框状态残留，也不会把 state=2 放给非管理员。
                显示已删除.Enabled = 主体.IsAdmin;

                PracticeQuery 过滤 = new PracticeQuery();
                过滤.Limit = 每页;
                过滤.Offset = offset;
                // 默认 false：只看 delete_state < 2。state=1「待确认删除」仍会查出，由状态列标注。
                // 仅管理员勾选时连 state=2 一起查出，供恢复使用；AccountId 仍由策略覆盖。
                过滤.IncludeDeleted = 主体.IsAdmin && 显示已删除.Checked;

                PracticeQuery q = PracticeQueryPolicy.生成(过滤);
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
                填表(可见, 定位ClientId);

                VisibleScope scope = AccessPolicy.ScopeOf(主体);
                string 范围 = scope == VisibleScope.All ? "全部账号"
                    : scope == VisibleScope.Guest ? "仅内置访客段 (guest)" : "仅自己的段";
                状态.Text = "可见范围：" + 范围
                    + " | 当前身份：" + LocalAccountSession.CurrentDisplayName
                    + " | 第 " + (offset / 每页 + 1).ToString(CultureInfo.InvariantCulture) + " 页"
                    + " | 本页 " + 可见.Count.ToString(CultureInfo.InvariantCulture) + " 段";
                if (主体.IsAdmin && 显示已删除.Checked)
                    状态.Text += " | 含已逻辑删除记录（可恢复）";
                else if (!主体.IsAdmin)
                    状态.Text += " | 「显示已逻辑删除」仅管理员可用";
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
                    + "\r\n\r\n读取失败不影响正在进行的跟打。";
                上一页.Enabled = false;
                下一页.Enabled = false;
                更新操作按钮();
            }
        }

        private void 填表(IList<PracticeRecord> 列表, string 定位ClientId)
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
            if (grid.Rows.Count > 0)
            {
                int 目标 = 0;
                if (!string.IsNullOrEmpty(定位ClientId))
                {
                    for (int i = 0; i < 列表.Count; i++)
                        if (列表[i].ClientId == 定位ClientId) { 目标 = i; break; }
                }
                if (目标 < grid.Rows.Count) grid.CurrentCell = grid.Rows[目标].Cells[0];
            }
            载入中 = false;
            显示详情();
            更新操作按钮();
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
            b.AppendLine("client_id：" + 空(r.ClientId) + "   （每段唯一，两阶段软删按它定位）");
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

        // ===== P1-2：两阶段软删除（0 → 1 → 2，另可 1 → 0 撤销）=====

        private PracticeRecord 当前选中()
        {
            if (grid.CurrentCell == null) return null;
            int idx = grid.CurrentCell.RowIndex;
            return idx >= 0 && idx < 当前页.Count ? 当前页[idx] : null;
        }

        /// <summary>三个动作都过 Delete 策略：admin 全段 / user 自己段 / guest 禁。</summary>
        private static Decision 判定删除(PracticeRecord r)
        {
            return AccessPolicy.Check(LocalAccountSession.当前主体(),
                ResourceKind.PracticeRecord, Operation.Delete, r.AccountId, false, false);
        }

        /// <summary>
        /// 按选中行的 delete_state 决定哪些按钮可用；无权限（访客 / 未改密）一律灰。
        /// P1-3：state=2 的行只允许「恢复」（且仅 admin），其余三个删除按钮全灰。
        /// </summary>
        private void 更新操作按钮()
        {
            PracticeRecord r = 当前选中();
            bool 有权删 = r != null && 判定删除(r).Allowed;
            申请删除.Enabled = 有权删 && r.DeleteState == 0;
            确认删除.Enabled = 有权删 && r.DeleteState == 1;
            撤销申请.Enabled = 有权删 && r.DeleteState == 1;
            恢复.Enabled = r != null && r.DeleteState == 2 && 判定恢复(r).Allowed;
        }

        /// <summary>恢复仅管理员 + RequiresReauth（AccessPolicy 已定稿，这里不重复判定角色）。</summary>
        private static Decision 判定恢复(PracticeRecord r)
        {
            return AccessPolicy.Check(LocalAccountSession.当前主体(),
                ResourceKind.PracticeRecord, Operation.Restore, r.AccountId, false, false);
        }

        private static string 概要(PracticeRecord r)
        {
            return "完成时间（本地）：" + 本地时间(r.FinishedAtUtc, r.TzOffsetMinutes) + "\r\n"
                + "文章：" + 空(r.ArticleTitle) + "    段号：" + 空(r.SegmentNo)
                + "    速度：" + 数(r.Speed) + "\r\n"
                + "account_id：" + 空(r.AccountId) + "\r\n"
                + "client_id：" + 空(r.ClientId);
        }

        private static string 摘要(string s, int 上限)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length <= 上限 ? s : s.Substring(0, 上限) + "…";
        }

        /// <summary>审计 detail 只写定位信息与原因摘要，不写成绩数值 / raw_goal / 密码。</summary>
        private static string 动作细节(PracticeRecord r, string 原因)
        {
            return "段号=" + 摘要(空(r.SegmentNo), 20)
                + "；完成=" + 摘要(空(r.FinishedAtUtc), 32)
                + "；原因=" + (string.IsNullOrEmpty(原因) ? "(未填)" : 摘要(原因, 60));
        }

        /// <summary>
        /// 成绩类审计统一在窗口层写。actor 取当前会话（这几个动作都不切换会话），
        /// target_id 用 client_id；底层写审计自带 try/catch，失败绝不阻断操作。
        /// </summary>
        private static void 写成绩审计(string action, string clientId, string detail, string result)
        {
            LocalAccountStore 账号库 = LocalAccountSession.Store;
            if (账号库 == null) return;
            账号库.写审计事件(action, "practice_record", clientId, detail, result,
                string.IsNullOrEmpty(LocalAccountSession.CurrentAccountId)
                    ? LocalAccountStore.访客Id : LocalAccountSession.CurrentAccountId,
                string.IsNullOrEmpty(LocalAccountSession.CurrentDisplayName)
                    ? "访客" : LocalAccountSession.CurrentDisplayName);
        }

        /// <summary>结果只在本窗口内提示，不弹框、不影响跟打。</summary>
        private void 结果提示(string 文本)
        {
            状态.Text = 文本;
            详情.Text = 文本 + "\r\n\r\n窗口保持可用，跟打主流程不受影响。";
        }

        private void 申请点击()
        {
            PracticeRecord r = 当前选中();
            if (r == null) return;
            Decision d = 判定删除(r);
            if (!d.Allowed)
            {
                写成绩审计("practice_delete_denied", r.ClientId, "申请被拒：" + d.Reason, "denied");
                结果提示("不能申请删除：" + d.Reason);
                return;
            }
            using (DeleteActionForm f = new DeleteActionForm(false, 概要(r), "", false))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    // 申请阶段不消费 RequiresReauth：可逆、行仍可见，不必输密码。
                    store.RequestDelete(r.ClientId, LocalAccountSession.CurrentAccountId, f.原因);
                    写成绩审计("practice_delete_request", r.ClientId, 动作细节(r, f.原因), "ok");
                    载入(r.ClientId);
                    状态.Text = "已申请删除（待确认，可撤销） | " + 状态.Text;
                }
                catch (Exception ex) { 结果提示("申请未完成：" + ex.Message); }
            }
        }

        private void 确认点击()
        {
            PracticeRecord r = 当前选中();
            if (r == null) return;
            Decision d = 判定删除(r);
            if (!d.Allowed)
            {
                写成绩审计("practice_delete_denied", r.ClientId, "确认被拒：" + d.Reason, "denied");
                结果提示("不能确认删除：" + d.Reason);
                return;
            }
            LocalAccountStore 账号库 = LocalAccountSession.Store;
            LocalAccount 我 = null;
            // 只有确认阶段消费 RequiresReauth；申请是可逆的低风险动作。
            if (d.RequiresReauth)
            {
                我 = 账号库 == null ? null : 账号库.按Id查找(LocalAccountSession.CurrentAccountId);
                if (我 == null || 账号库 == null)
                {
                    写成绩审计("practice_delete_denied", r.ClientId,
                        "确认被拒：当前会话没有可验证的本地账号", "denied");
                    结果提示("请先登录本地账号，再确认删除。");
                    return;
                }
            }
            using (DeleteActionForm f = new DeleteActionForm(true, 概要(r), 空(r.DeleteReason), d.RequiresReauth))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                if (d.RequiresReauth && !账号库.校验(我, f.密码))
                {
                    写成绩审计("practice_delete_denied", r.ClientId,
                        "确认时密码验证失败（" + 我.Name + "）", "denied");
                    结果提示("密码不正确，未删除该段。");
                    return;
                }
                try
                {
                    store.ConfirmDelete(r.ClientId, SqlitePracticeStore.Utc(DateTime.UtcNow));
                    写成绩审计("practice_delete_confirm", r.ClientId,
                        动作细节(r, 空(r.DeleteReason)), "ok");
                    载入(null);
                    状态.Text = "已确认删除（正文仍在库中，可由管理员恢复） | " + 状态.Text;
                }
                catch (Exception ex) { 结果提示("确认未完成：" + ex.Message); }
            }
        }

        private void 撤销点击()
        {
            PracticeRecord r = 当前选中();
            if (r == null) return;
            Decision d = 判定删除(r);
            if (!d.Allowed)
            {
                写成绩审计("practice_delete_denied", r.ClientId, "撤销被拒：" + d.Reason, "denied");
                结果提示("不能撤销申请：" + d.Reason);
                return;
            }
            if (MessageBox.Show(this,
                    "撤销对这一段的删除申请？\r\n\r\n状态将回到「正常」，删除原因、申请人与发起时间会一并清空。",
                    "撤销删除申请", MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            try
            {
                store.CancelDelete(r.ClientId);
                写成绩审计("practice_delete_cancel", r.ClientId,
                    动作细节(r, 空(r.DeleteReason)), "ok");
                载入(r.ClientId);
                状态.Text = "已撤销删除申请 | " + 状态.Text;
            }
            catch (Exception ex) { 结果提示("撤销未完成：" + ex.Message); }
        }

        // ===== P1-3：恢复（2 → 0）与「显示已逻辑删除」开关 =====

        /// <summary>
        /// 恢复是管理员的最终决定，2 → 0 一步到位、不再经过待确认。
        /// 先过 AccessPolicy.Check(Restore)（仅 admin + RequiresReauth），
        /// 无权限 / 无会话 / 密码错都按 practice_restore_denied 留痕；
        /// 成功后写 practice_restore，按 client_id 重新定位（行仍在列表，状态变「正常」）。
        /// 审计 detail 复用 动作细节()：只记段号 / 完成时间 / 原删除原因摘要，
        /// 绝不记成绩数值、raw_goal 或密码。开关本身纯显示，不写库、不记审计。
        /// </summary>
        private void 恢复点击()
        {
            PracticeRecord r = 当前选中();
            if (r == null) return;
            Decision d = 判定恢复(r);
            if (!d.Allowed)
            {
                写成绩审计("practice_restore_denied", r.ClientId, "恢复被拒：" + d.Reason, "denied");
                结果提示("不能恢复该段：" + d.Reason);
                return;
            }
            LocalAccountStore 账号库 = LocalAccountSession.Store;
            LocalAccount 我 = null;
            if (d.RequiresReauth)
            {
                我 = 账号库 == null ? null : 账号库.按Id查找(LocalAccountSession.CurrentAccountId);
                if (我 == null || 账号库 == null)
                {
                    写成绩审计("practice_restore_denied", r.ClientId,
                        "恢复被拒：当前会话没有可验证的管理员账号", "denied");
                    结果提示("请先登录管理员账号，再恢复该段。");
                    return;
                }
            }
            using (RestoreActionForm f = new RestoreActionForm(概要(r), 空(r.DeleteReason)))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                if (d.RequiresReauth && !账号库.校验(我, f.密码))
                {
                    写成绩审计("practice_restore_denied", r.ClientId,
                        "恢复时密码验证失败（" + 我.Name + "）", "denied");
                    结果提示("密码不正确，未恢复该段。");
                    return;
                }
                try
                {
                    store.Restore(r.ClientId);
                    写成绩审计("practice_restore", r.ClientId,
                        动作细节(r, 空(r.DeleteReason)), "ok");
                    载入(r.ClientId);
                    状态.Text = "已恢复该段（状态回到正常，四个删除列已清空） | " + 状态.Text;
                }
                catch (Exception ex) { 结果提示("恢复未完成：" + ex.Message); }
            }
        }

        // ===== P1-4：统计 / 导出（共用一次可见范围全量读取）=====

        /// <summary>
        /// 导出的 target 是文件而不是某一段，单独写一个审计入口；
        /// detail 只记范围 / 行数 / 日期跨度 / 文件名，绝不记成绩数值或完整路径。
        /// </summary>
        private static void 写导出审计(string action, string 文件名, string detail, string result)
        {
            LocalAccountStore 账号库 = LocalAccountSession.Store;
            if (账号库 == null) return;
            账号库.写审计事件(action, "practice_export", 文件名, detail, result,
                string.IsNullOrEmpty(LocalAccountSession.CurrentAccountId)
                    ? LocalAccountStore.访客Id : LocalAccountSession.CurrentAccountId,
                string.IsNullOrEmpty(LocalAccountSession.CurrentDisplayName)
                    ? "访客" : LocalAccountSession.CurrentDisplayName);
        }

        /// <summary>纯内存展示：不验密、不记审计；范围仍由取全量() 的策略与逐行判定保证。</summary>
        private void 统计点击()
        {
            Principal 主体 = LocalAccountSession.当前主体();
            try
            {
                IReadOnlyList<PracticeRecord> 全部 = PracticeExport.取全量(store, 主体);
                PracticeStatisticsResult 结果 = PracticeStatistics.计算(全部);
                using (StatisticsForm f = new StatisticsForm(结果, PracticeExport.范围文本(主体)))
                    f.ShowDialog(this);
            }
            catch (Exception ex) { 结果提示("统计未完成：" + ex.Message); }
        }

        /// <summary>
        /// 总门槛 Check(ResourceKind.Export)：admin = AllowWithReauth（验当前管理员密码），
        /// 普通用户 / 访客 = Allow（免验密，但逐行 Check(PracticeRecord, Export) 仍限定范围）。
        /// 保存对话框取消不记审计；写文件失败按 denied 留痕且不留半成品文件。
        /// </summary>
        private void 导出点击()
        {
            Principal 主体 = LocalAccountSession.当前主体();
            Decision d = AccessPolicy.Check(主体, ResourceKind.Export,
                Operation.Export, null, false, false);
            if (!d.Allowed)
            {
                写导出审计("practice_export_denied", "", "导出被拒：" + d.Reason, "denied");
                结果提示("不能导出成绩：" + d.Reason);
                return;
            }

            IReadOnlyList<PracticeRecord> 全部;
            try { 全部 = PracticeExport.取全量(store, 主体); }
            catch (Exception ex) { 结果提示("读取成绩失败：" + ex.Message); return; }

            string 细节 = PracticeExport.审计细节(主体, 全部);
            LocalAccountStore 账号库 = LocalAccountSession.Store;
            if (d.RequiresReauth)
            {
                LocalAccount 我 = 账号库 == null ? null
                    : 账号库.按Id查找(LocalAccountSession.CurrentAccountId);
                if (我 == null || 账号库 == null)
                {
                    写导出审计("practice_export_denied", "",
                        "导出被拒：当前会话没有可验证的管理员账号", "denied");
                    结果提示("请先登录管理员账号，再导出成绩。");
                    return;
                }
                using (ExportActionForm f = new ExportActionForm(
                    "可见范围：" + PracticeExport.范围文本(主体) + "\r\n"
                    + 细节 + "\r\n"
                    + "当前管理员：" + 空(LocalAccountSession.CurrentDisplayName)))
                {
                    if (f.ShowDialog(this) != DialogResult.OK) return;
                    if (!账号库.校验(我, f.密码))
                    {
                        写导出审计("practice_export_denied", "",
                            "导出时密码验证失败（" + 我.Name + "）", "denied");
                        结果提示("密码不正确，未导出成绩。");
                        return;
                    }
                }
            }

            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = "导出成绩明细（CSV）";
                sd.Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*";
                sd.FileName = "添雨跟打器_成绩_"
                    + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv";
                sd.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                sd.OverwritePrompt = true;
                sd.CheckPathExists = true;
                if (sd.ShowDialog(this) != DialogResult.OK) return; // 取消不记审计

                string 文件 = Path.GetFileName(sd.FileName);
                try
                {
                    string csv = PracticeExport.生成Csv(全部);
                    PracticeExport.写文件(sd.FileName, csv);
                    写导出审计("practice_export", 文件, 细节 + "；文件=" + 文件, "ok");
                    结果提示("已导出 " + 全部.Count.ToString(CultureInfo.InvariantCulture)
                        + " 段到：" + sd.FileName
                        + "（UTF-8 BOM，Excel 可直接打开；不含已逻辑删除段）");
                }
                catch (Exception ex)
                {
                    写导出审计("practice_export_denied", 文件,
                        "写文件失败：" + 摘要(ex.Message, 80), "denied");
                    结果提示("导出未完成：" + ex.Message);
                }
            }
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
