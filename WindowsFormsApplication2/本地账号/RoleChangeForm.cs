using System;
using System.Drawing;
using System.Windows.Forms;
using TypingPractice.Core;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// P1-5 角色变更窗口（纯代码构造，不动 Designer）。只由管理员从
    /// 「菜单 → 本地账号 → 角色变更...」打开，窗口内再判一次 IsAdmin。
    /// 与 P1-2 / P1-3 / P1-4 的确认框同范式：默认落在「取消」，
    /// 故意不设 AcceptButton —— 回车不会误提交提权 / 降权。
    /// 下拉项绑定账号对象并显示完整 account_id，避免同名账号混淆；
    /// 窗口只显示名称 / ID / 角色，不显示 salt / hash。
    /// </summary>
    public sealed class RoleChangeForm : Form
    {
        private sealed class 账号项
        {
            public LocalAccount Account;
            public override string ToString()
            {
                return Account.Name + "  [" + Account.Id + "]";
            }
        }

        private readonly ComboBox cboAccounts = new ComboBox();
        private readonly Label lblId = new Label();
        private readonly Label lblRole = new Label();
        private readonly ComboBox cboRole = new ComboBox();
        private readonly TextBox txtPassword = new TextBox();
        private readonly Button btnOk = new Button();
        private readonly Label lblStatus = new Label();

        public RoleChangeForm()
        {
            this.Text = "角色变更（仅管理员）";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(560, 300);
            this.Font = new Font("微软雅黑", 9F);

            Label l1 = new Label();
            l1.Text = "选择账号（仅列出当前主体有权查看的账号，显示完整 account_id）";
            l1.Location = new Point(12, 12);
            l1.Size = new Size(536, 20);
            l1.AutoSize = false;

            cboAccounts.Location = new Point(12, 36);
            cboAccounts.Size = new Size(536, 24);
            cboAccounts.DropDownStyle = ComboBoxStyle.DropDownList;

            lblId.Location = new Point(12, 66);
            lblId.Size = new Size(536, 20);
            lblId.AutoSize = false;
            lblId.ForeColor = SystemColors.GrayText;

            lblRole.Location = new Point(12, 90);
            lblRole.Size = new Size(536, 20);
            lblRole.AutoSize = false;

            Label l2 = new Label();
            l2.Text = "变更为";
            l2.Location = new Point(12, 118);
            l2.Size = new Size(80, 20);
            l2.AutoSize = false;

            cboRole.Location = new Point(96, 114);
            cboRole.Size = new Size(200, 24);
            cboRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cboRole.Items.Add("普通用户 (user)");
            cboRole.Items.Add("管理员 (admin)");

            Label l3 = new Label();
            l3.Text = "请输入当前登录管理员自己的密码（不是目标账号的密码）：";
            l3.Location = new Point(12, 150);
            l3.Size = new Size(536, 20);
            l3.AutoSize = false;

            txtPassword.Location = new Point(12, 174);
            txtPassword.Size = new Size(536, 24);
            txtPassword.PasswordChar = '*';

            lblStatus.Location = new Point(12, 204);
            lblStatus.Size = new Size(536, 40);
            lblStatus.AutoSize = false;
            lblStatus.ForeColor = SystemColors.GrayText;

            btnOk.Text = "确认变更";
            btnOk.Location = new Point(344, 254);
            btnOk.Size = new Size(100, 28);
            btnOk.Click += 确认点击;

            Button btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.Location = new Point(448, 254);
            btnCancel.Size = new Size(100, 28);
            btnCancel.DialogResult = DialogResult.Cancel;

            this.Controls.AddRange(new Control[] {
                l1, cboAccounts, lblId, lblRole, l2, cboRole, l3, txtPassword,
                lblStatus, btnOk, btnCancel
            });
            this.CancelButton = btnCancel;
            // 故意不设 AcceptButton：回车不提交。

            cboAccounts.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                账号项 it = cboAccounts.SelectedItem as 账号项;
                if (it != null)
                    cboRole.SelectedIndex = it.Account.Role == Roles.Admin ? 1 : 0;
                更新状态();
            };
            cboRole.SelectedIndexChanged += delegate(object s, EventArgs e) { 更新状态(); };

            载入账号();
            更新状态();
        }

        private static string 角色名(string role)
        {
            return role == Roles.Admin ? "管理员 (admin)" : "普通用户 (user)";
        }

        private string 目标角色()
        {
            return cboRole.SelectedIndex == 1 ? Roles.Admin : Roles.User;
        }

        /// <summary>
        /// 账号列表按 AccessPolicy.Check(Read) 过滤，与 可见账号名称() 同口径。
        /// 窗口只在 admin 会话下可用，因此正常会把全部账号列出。
        /// </summary>
        private void 载入账号()
        {
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null)
            {
                lblStatus.Text = "本地账号存储不可用，无法变更角色。";
                return;
            }
            Principal actor = LocalAccountSession.当前主体();
            if (!actor.IsAdmin || actor.MustChangePassword)
            {
                lblStatus.Text = actor.MustChangePassword
                    ? "请先修改初始密码，再变更角色。"
                    : "只有管理员可以变更角色。";
                return;
            }

            int 默认项 = -1;
            foreach (LocalAccount a in store.Accounts)
            {
                Decision d = AccessPolicy.Check(actor, ResourceKind.Account, Operation.Read,
                    a.Id, a.Role == Roles.Admin, store.是最后一个管理员(a));
                if (!d.Allowed) continue;
                int idx = cboAccounts.Items.Add(new 账号项 { Account = a });
                if (a.Id == LocalAccountSession.CurrentAccountId) 默认项 = idx;
            }
            if (cboAccounts.Items.Count > 0)
                cboAccounts.SelectedIndex = 默认项 >= 0 ? 默认项 : 0;
        }

        /// <summary>
        /// UI 层先挡「无变化」与「降权最后一个 admin」，Core 的 Grant 判定再兜一次。
        /// 自我降权允许（Core 只禁最后一个 admin），但状态栏明确提示会失去权限。
        /// </summary>
        private void 更新状态()
        {
            账号项 it = cboAccounts.SelectedItem as 账号项;
            if (it == null)
            {
                lblId.Text = "账号 ID：—";
                lblRole.Text = "当前角色：—";
                btnOk.Enabled = false;
                return;
            }

            LocalAccount a = it.Account;
            LocalAccountStore store = LocalAccountSession.Store;
            lblId.Text = "账号 ID：" + a.Id;
            lblRole.Text = "当前角色：" + 角色名(a.Role)
                + (a.Id == LocalAccountSession.CurrentAccountId ? "  ← 当前登录账号" : "");

            string 新角色 = 目标角色();
            bool 无变化 = 新角色 == a.Role;
            bool 最后管理员降权 = a.Role == Roles.Admin && 新角色 == Roles.User
                && store != null && store.是最后一个管理员(a);
            bool 自我降权 = a.Id == LocalAccountSession.CurrentAccountId && 新角色 == Roles.User;

            btnOk.Enabled = !无变化 && !最后管理员降权;
            lblStatus.Text = 最后管理员降权
                ? "不能降权最后一个管理员：请先把另一个账号提升为管理员。"
                : (无变化
                    ? "角色没有变化，无需提交。"
                    : (自我降权
                        ? "注意：你将把自己降为普通用户，提交后会立即失去管理员权限。"
                        : "提交需要当前管理员密码；变更后立即生效，审计会留痕。"));
        }

        private void 确认点击(object sender, EventArgs e)
        {
            账号项 it = cboAccounts.SelectedItem as 账号项;
            if (it == null) return;
            LocalAccount a = it.Account;
            string 新角色 = 目标角色();
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null) return;

            if (a.Id == LocalAccountSession.CurrentAccountId && 新角色 != Roles.Admin)
            {
                DialogResult r = MessageBox.Show(this,
                    "你把当前登录账号「" + a.Name + "」降为普通用户，提交后将立即失去管理员权限。\n\n确定继续吗？",
                    "自我降权确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (r != DialogResult.OK) return;
            }

            try
            {
                store.变更角色(a, 新角色, txtPassword.Text);
                MessageBox.Show(this, "已将「" + a.Name + "」变更为" + 角色名(新角色) + "。", "角色变更");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message, "角色变更");
                txtPassword.Clear();
                txtPassword.Focus();
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, ex.Message, "角色变更");
                txtPassword.Clear();
            }
        }
    }
}
