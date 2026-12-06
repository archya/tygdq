using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// 纯代码构建的登录窗口，不写 Designer，避免与设计器生成文件冲突。
    /// 「访客继续」和「取消」都不改动现有启动体验。
    /// </summary>
    public sealed class LocalLoginForm : Form
    {
        private readonly ComboBox cboAccounts = new ComboBox();
        private readonly TextBox txtPassword = new TextBox();
        private readonly TextBox txtNewName = new TextBox();
        private readonly TextBox txtNewPassword = new TextBox();
        private readonly TextBox txtNewPassword2 = new TextBox();
        private readonly Button btnLogin = new Button();
        private readonly Label lblHint = new Label();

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

            Label l1 = new Label { Text = "已有账号", Location = new Point(16, 14), AutoSize = true };
            cboAccounts.Location = new Point(16, 34);
            cboAccounts.Size = new Size(308, 24);
            cboAccounts.DropDownStyle = ComboBoxStyle.DropDownList;

            Label l2 = new Label { Text = "密码", Location = new Point(16, 66), AutoSize = true };
            txtPassword.Location = new Point(16, 86);
            txtPassword.Size = new Size(308, 24);
            txtPassword.UseSystemPasswordChar = true;

            btnLogin.Text = "登录";
            btnLogin.Location = new Point(16, 118);
            btnLogin.Size = new Size(90, 28);
            btnLogin.Click += 登录点击;

            Button btnGuest = new Button { Text = "访客继续", Location = new Point(114, 118), Size = new Size(100, 28) };
            btnGuest.Click += delegate(object s, EventArgs e)
            {
                Guest = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = new Button { Text = "取消", Location = new Point(222, 118), Size = new Size(102, 28) };
            btnCancel.Click += delegate(object s, EventArgs e)
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            Label l3 = new Label { Text = "新建本地账号", Location = new Point(16, 160), AutoSize = true };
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

            lblHint.Text = "账号与加盐密码哈希只存在本机 Ttyping.ty，用于区分练习成绩；不是安全边界，不要复用重要密码。";
            lblHint.Location = new Point(16, 302);
            lblHint.Size = new Size(310, 22);
            lblHint.Font = new Font("微软雅黑", 7.5F);
            lblHint.ForeColor = SystemColors.GrayText;

            this.Controls.AddRange(new Control[] {
                l1, cboAccounts, l2, txtPassword, btnLogin, btnGuest, btnCancel,
                l3, l4, txtNewName, l5, txtNewPassword, l6, txtNewPassword2, btnCreate, lblHint
            });
            this.AcceptButton = btnLogin;
            this.CancelButton = btnCancel;

            载入账号();
        }

        private void 载入账号()
        {
            LocalAccountStore store = LocalAccountSession.Store;
            cboAccounts.Items.Clear();
            if (store != null)
                foreach (LocalAccount a in store.Accounts) cboAccounts.Items.Add(a);
            cboAccounts.DisplayMember = "Name";
            if (cboAccounts.Items.Count > 0)
            {
                cboAccounts.SelectedIndex = 0;
                for (int i = 0; i < cboAccounts.Items.Count; i++)
                {
                    if (((LocalAccount)cboAccounts.Items[i]).Id == LocalAccountSession.CurrentAccountId)
                    {
                        cboAccounts.SelectedIndex = i;
                        break;
                    }
                }
            }
            btnLogin.Enabled = cboAccounts.Items.Count > 0;
        }

        private void 登录点击(object sender, EventArgs e)
        {
            LocalAccount a = cboAccounts.SelectedItem as LocalAccount;
            if (a == null)
            {
                MessageBox.Show(this, "请先选择账号，或在下方新建。", "本地账号");
                return;
            }
            LocalAccountStore store = LocalAccountSession.Store;
            if (store == null || !store.校验(a, txtPassword.Text))
            {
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
    }
}
