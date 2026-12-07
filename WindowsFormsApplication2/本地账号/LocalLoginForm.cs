using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// 纯代码构建的登录窗口，不写 Designer，避免与设计器生成文件冲突。
    /// 「访客继续」和「取消」都不改动现有启动体验。
    /// P0.5 第 5 步：账号栏改为「可选择 + 可手动输入」；下拉列表只列当前主体
    /// 按 AccessPolicy 有权 Read 的账号名，看不到的账号可直接输入名称 + 密码登录。
    /// </summary>
    public sealed class LocalLoginForm : Form
    {
        private readonly ComboBox cboAccounts = new ComboBox();
        private readonly TextBox txtPassword = new TextBox();
        private readonly TextBox txtNewName = new TextBox();
        private readonly TextBox txtNewPassword = new TextBox();
        private readonly TextBox txtNewPassword2 = new TextBox();
        private readonly Button btnLogin = new Button();
        private readonly Button btnDelete = new Button();
        private readonly Label lblHint = new Label();
        private readonly Label lblId = new Label();

        public LocalAccount SelectedAccount { get; private set; }
        public bool Guest { get; private set; }

        public LocalLoginForm()
        {
            this.Text = "本地账号";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(340, 330);
            this.Font = new Font("微软雅黑", 9F);

            Label l1 = new Label { Text = "账号（可选择或直接输入名称）", Location = new Point(16, 14), AutoSize = true };
            // P1-1a：同名账号（例如名字也叫 guest）靠 account_id 区分，名称本身不够。
            lblId.Location = new Point(168, 14);
            lblId.Size = new Size(156, 18);
            lblId.TextAlign = ContentAlignment.MiddleRight;
            lblId.AutoEllipsis = true;
            lblId.Font = new Font("微软雅黑", 7.5F);
            lblId.ForeColor = SystemColors.GrayText;
            cboAccounts.Location = new Point(16, 34);
            cboAccounts.Size = new Size(308, 24);
            cboAccounts.DropDownStyle = ComboBoxStyle.DropDown;

            Label l2 = new Label { Text = "密码", Location = new Point(16, 66), AutoSize = true };
            txtPassword.Location = new Point(16, 86);
            txtPassword.Size = new Size(308, 24);
            txtPassword.UseSystemPasswordChar = true;

            btnLogin.Text = "登录";
            btnLogin.Location = new Point(16, 118);
            btnLogin.Size = new Size(68, 28);
            btnLogin.Click += 登录点击;

            Button btnGuest = new Button { Text = "访客继续", Location = new Point(90, 118), Size = new Size(84, 28) };
            btnGuest.Click += delegate(object s, EventArgs e)
            {
                Guest = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            btnDelete.Text = "删除";
            btnDelete.Location = new Point(180, 118);
            btnDelete.Size = new Size(68, 28);
            btnDelete.Click += 删除点击;

            Button btnCancel = new Button { Text = "取消", Location = new Point(254, 118), Size = new Size(70, 28) };
            btnCancel.Click += delegate(object s, EventArgs e)
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            Label l3 = new Label { Text = "新建本地账号（禁用保留名 guest / admin / 访客 / system）", Location = new Point(16, 160), AutoSize = true };
            Label l4 = new Label { Text = "名称", Location = new Point(16, 186), AutoSize = true };
            txtNewName.Location = new Point(70, 183);
            txtNewName.Size = new Size(254, 24);
            Label l5 = new Label { Text = "密码", Location = new Point(16, 214), AutoSize = true };
            txtNewPassword.Location = new Point(70, 211);
            txtNewPassword.Size = new Size(254, 24);
            txtNewPassword.UseSystemPasswordChar = true;
            Label l6 = new Label { Text = "确认", Location = new Point(16, 242), AutoSize = true };
            txtNewPassword2.Location = new Point(70, 239);
            txtNewPassword2.Size = new Size(254, 24);
            txtNewPassword2.UseSystemPasswordChar = true;

            Button btnCreate = new Button { Text = "创建并登录", Location = new Point(166, 268), Size = new Size(158, 28) };
            btnCreate.Click += 新建点击;

            lblHint.Text = "账号与加盐密码哈希只存在本机 Ttyping.db，用于区分练习成绩；不是安全边界，不要复用重要密码。";
            lblHint.Location = new Point(16, 302);
            lblHint.Size = new Size(310, 22);
            lblHint.Font = new Font("微软雅黑", 7.5F);
            lblHint.ForeColor = SystemColors.GrayText;

            this.Controls.AddRange(new Control[] {
                l1, lblId, cboAccounts, l2, txtPassword, btnLogin, btnGuest, btnDelete, btnCancel,
                l3, l4, txtNewName, l5, txtNewPassword, l6, txtNewPassword2, btnCreate, lblHint
            });
            this.AcceptButton = btnLogin;
            this.CancelButton = btnCancel;
            cboAccounts.SelectedIndexChanged += delegate(object s, EventArgs e) { 更新删除按钮(); };
            // 可编辑下拉：手动输入名称时也要实时刷新「删除」按钮的可用状态。
            cboAccounts.TextChanged += delegate(object s, EventArgs e) { 更新删除按钮(); };

            载入账号();
        }

        /// <summary>
        /// P0.5 第 5 步：下拉项只是账号名字符串，UI 拿不到 salt / hash / role。
        /// 列表由 LocalAccountStore.可见账号名称() 按 AccessPolicy 过滤，
        /// 不再为「认证前账号选择器」显式豁免列出全部账号；
        /// 列表里没有的账号可直接手动输入名称登录，因此不会死锁。
        /// </summary>
        private void 载入账号()
        {
            LocalAccountStore store = LocalAccountSession.Store;
            cboAccounts.Text = "";
            cboAccounts.Items.Clear();
            string 当前名称 = "";
            if (store != null)
            {
                foreach (string n in store.可见账号名称()) cboAccounts.Items.Add(n);
                LocalAccount 当前 = store.按Id查找(LocalAccountSession.CurrentAccountId);
                if (当前 != null) 当前名称 = 当前.Name;
            }
            for (int i = 0; i < cboAccounts.Items.Count; i++)
            {
                if ((string)cboAccounts.Items[i] == 当前名称)
                {
                    cboAccounts.SelectedIndex = i;
                    break;
                }
            }
            // 允许手动输入登录：即使列表为空（访客）也保持「登录」可用。
            btnLogin.Enabled = store != null;
            更新删除按钮();
        }

        /// <summary>
        /// 把下拉选中项或手动输入的名称解析成账号对象。
        /// 这是「验证明文密码」而不是「浏览他人账号」，因此不走账号 Read 策略；
        /// 名称必须精确匹配，输错只会提示不存在，不会枚举账号。
        /// </summary>
        private LocalAccount 解析账号()
        {
            string 名称 = cboAccounts.Text == null ? "" : cboAccounts.Text.Trim();
            if (名称.Length == 0) return null;
            LocalAccountStore store = LocalAccountSession.Store;
            return store == null ? null : store.按名称查找(名称);
        }

        /// <summary>
        /// 09:09 定稿：UI 层禁止删除最后一个管理员（store 里还有 AccessPolicy 兜底）。
        /// 提升分支刚把现有 admin 提为管理员时，它就是唯一的管理员，删除按钮会自动禁用。
        /// </summary>
        private void 更新删除按钮()
        {
            LocalAccount a = 解析账号();
            LocalAccountStore store = LocalAccountSession.Store;
            btnDelete.Enabled = a != null && store != null && !store.是最后一个管理员(a);
            // P1-1a：显示解析到的账号 ID 前缀。内置访客不是 db 条目，
            // 手动输入 "guest" 时若存在同名账号，这里会显示它的 GUID 前缀，一眼可区分。
            lblId.Text = a == null
                ? "账号 ID：—（未匹配）"
                : "账号 ID：" + a.Id.Substring(0, Math.Min(8, a.Id.Length)) + "…";
        }

        private void 登录点击(object sender, EventArgs e)
        {
            string 名称 = cboAccounts.Text == null ? "" : cboAccounts.Text.Trim();
            LocalAccount a = 解析账号();
            if (a == null)
            {
                // P0.5 第 6 步：认证失败也留痕（denied），detail 只记输入的名称，绝不记密码。
                LocalAccountSession.写拒绝审计("login_failed", "",
                    "登录失败：账号名不存在（输入：" + 名称 + "）");
                MessageBox.Show(this, "请输入或选择账号名称，或在下方新建。", "本地账号");
                cboAccounts.Focus();
                return;
            }
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null || !store.校验(a, txtPassword.Text))
            {
                LocalAccountSession.写拒绝审计("login_failed", a.Id,
                    "登录失败：密码不正确（账号 " + a.Name + "）");
                MessageBox.Show(this, "密码不正确。", "本地账号");
                txtPassword.Focus();
                return;
            }
            SelectedAccount = a;
            Guest = false;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void 新建点击(object sender, EventArgs e)
        {
            if (txtNewPassword.Text != txtNewPassword2.Text)
            {
                MessageBox.Show(this, "两次输入的密码不一致。", "本地账号");
                return;
            }
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null) return;
            try
            {
                SelectedAccount = store.新建(txtNewName.Text, txtNewPassword.Text);
                Guest = false;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message, "本地账号");
            }
        }

        /// <summary>
        /// 删除选中的本地账号：复用上方密码框做验证，再二次确认。
        /// 删除后如果去掉的正是当前登录账号，会话立即退回访客，
        /// 避免本次会话后续成绩仍挂在已不存在的 GUID 上。
        /// 成绩数据不在这里碰，也永远不级联删除。
        /// </summary>
        private void 删除点击(object sender, EventArgs e)
        {
            LocalAccount a = 解析账号();
            if (a == null)
            {
                MessageBox.Show(this, "请输入或选择要删除的账号名称。", "本地账号");
                cboAccounts.Focus();
                return;
            }
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null) return;
            if (!store.校验(a, txtPassword.Text))
            {
                LocalAccountSession.写拒绝审计("account_delete_password_failed", a.Id,
                    "删除账号时密码验证失败（" + a.Name + "）");
                MessageBox.Show(this, "请输入该账号的正确密码，才能删除。", "删除本地账号");
                txtPassword.Focus();
                return;
            }

            DialogResult r = MessageBox.Show(this,
                "确定删除本地账号「" + a.Name + "」吗？\n\n" +
                "只删除本机的账号名与密码哈希；已产生的练习成绩不会被删除。\n" +
                "若删除的是当前登录账号，将自动切换为访客。",
                "删除本地账号", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (r != DialogResult.OK) return;

            try
            {
                store.删除(a, txtPassword.Text);
                if (LocalAccountSession.CurrentAccountId == a.Id)
                    LocalAccountSession.切到访客();
                载入账号();
                txtPassword.Clear();
                MessageBox.Show(this, "已删除账号「" + a.Name + "」。", "本地账号");
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message, "本地账号");
                txtPassword.Focus();
            }
        }
    }
}
