using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// bootstrap 创建初始管理员后的强制设密框。纯代码构建，不写 Designer。
    /// 不可取消、不可关闭；只有成功改密且新密码不等于初始密码才允许进入主窗口。
    /// 强杀进程也绕不过去：must_change_password 仍在 db 里，下次启动继续弹。
    /// </summary>
    public sealed class SetPasswordForm : Form
    {
        private readonly LocalAccountStore store;
        private readonly LocalAccount account;
        private readonly TextBox txtNew = new TextBox();
        private readonly TextBox txtConfirm = new TextBox();
        private bool 已完成;

        public SetPasswordForm(LocalAccountStore store, LocalAccount account)
        {
            this.store = store;
            this.account = account;
            this.Text = "设置管理员密码";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ControlBox = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(390, 216);
            this.Font = new Font("微软雅黑", 9F);

            Label lblInfo = new Label
            {
                Text = "已创建初始管理员账号 admin，初始密码与用户名相同。\n" +
                       "为保护本机数据，请立即设置一个不同的新密码（至少 4 位）。\n" +
                       "此窗口不能取消，设置完成后才会进入主程序。",
                Location = new Point(16, 14),
                Size = new Size(358, 62)
            };

            Label l1 = new Label { Text = "新密码", Location = new Point(16, 88), AutoSize = true };
            txtNew.Location = new Point(90, 85);
            txtNew.Size = new Size(284, 24);
            txtNew.UseSystemPasswordChar = true;

            Label l2 = new Label { Text = "确认", Location = new Point(16, 120), AutoSize = true };
            txtConfirm.Location = new Point(90, 117);
            txtConfirm.Size = new Size(284, 24);
            txtConfirm.UseSystemPasswordChar = true;

            Button btnOk = new Button { Text = "确定", Location = new Point(206, 166), Size = new Size(168, 32) };
            btnOk.Click += 确定点击;

            this.Controls.AddRange(new Control[] { lblInfo, l1, txtNew, l2, txtConfirm, btnOk });
            this.AcceptButton = btnOk;
        }

        private void 确定点击(object sender, EventArgs e)
        {
            string 新密码 = txtNew.Text;
            if (string.IsNullOrEmpty(新密码) || 新密码.Length < 4)
            {
                MessageBox.Show(this, "密码至少 4 位。", "设置管理员密码");
                清空并聚焦();
                return;
            }
            if (新密码 != txtConfirm.Text)
            {
                MessageBox.Show(this, "两次输入的密码不一致。", "设置管理员密码");
                清空并聚焦();
                return;
            }

            try
            {
                // 撞初始密码的判定在 store 里用原 salt 重算明文；返回 false 就继续弹框。
                if (!store.设置初始密码(account, 新密码))
                {
                    MessageBox.Show(this, "新密码不能与初始密码相同，请重新设置。",
                        "设置管理员密码", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    清空并聚焦();
                    return;
                }
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message, "设置管理员密码");
                清空并聚焦();
                return;
            }

            已完成 = true;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void 清空并聚焦()
        {
            txtNew.Clear();
            txtConfirm.Clear();
            txtNew.Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 挡住 Alt+F4 / 系统关闭消息；只有上面的成功分支放行。
            if (!已完成) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
