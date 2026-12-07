using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-3：恢复已逻辑删除成绩的确认框（纯代码构造，不动 Designer）。
    /// 与 P1-2 的 DeleteActionForm 分开新建，避免改动已验收的删除链路；
    /// 恢复是管理员的最终决定，标题 / 提示 / 按钮文案与「确认删除」语义完全不同。
    /// 显示段概要 + 原删除原因 + 当前管理员密码；默认按钮是「取消」，
    /// 且故意不设 AcceptButton —— 回车不会误提交，必须点「恢复该段」。
    /// </summary>
    public sealed class RestoreActionForm : Form
    {
        private readonly TextBox 密码框 = new TextBox();

        public string 密码 { get { return 密码框.Text; } }

        public RestoreActionForm(string 段概要, string 原删除原因)
        {
            this.Text = "恢复该段成绩";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(540, 316);

            TextBox 概要框 = new TextBox();
            概要框.Location = new Point(12, 12);
            概要框.Size = new Size(516, 96);
            概要框.Multiline = true;
            概要框.ReadOnly = true;
            概要框.WordWrap = false;
            概要框.ScrollBars = ScrollBars.Both;
            概要框.BackColor = Color.White;
            概要框.Text = 段概要;

            Label 提示 = new Label();
            提示.Location = new Point(12, 116);
            提示.Size = new Size(516, 42);
            提示.AutoSize = false;
            提示.Text = "恢复后该段状态回到「正常」，删除原因、申请人、发起与确认时间一并清空；成绩正文始终保留在 Ttyping.db 中，恢复不改动任何成绩数值。请核对上方 client_id。";

            Label 原因 = new Label();
            原因.Text = "原删除原因：" + (string.IsNullOrEmpty(原删除原因) ? "(未填写)" : 原删除原因);
            原因.Location = new Point(12, 164);
            原因.Size = new Size(516, 20);
            原因.AutoSize = false;

            Label 密码提示 = new Label();
            密码提示.Text = "请输入当前登录管理员的密码（验证通过才会执行）：";
            密码提示.Location = new Point(12, 190);
            密码提示.Size = new Size(516, 20);
            密码提示.AutoSize = false;

            密码框.Location = new Point(12, 212);
            密码框.Size = new Size(516, 24);
            密码框.PasswordChar = '*';

            Button 确定 = new Button();
            确定.Text = "恢复该段";
            确定.Location = new Point(330, 276);
            确定.Size = new Size(96, 28);
            确定.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.OK; };

            Button 取消 = new Button();
            取消.Text = "取消";
            取消.Location = new Point(432, 276);
            取消.Size = new Size(96, 28);
            取消.DialogResult = DialogResult.Cancel;

            this.Controls.Add(概要框);
            this.Controls.Add(提示);
            this.Controls.Add(原因);
            this.Controls.Add(密码提示);
            this.Controls.Add(密码框);
            this.Controls.Add(确定);
            this.Controls.Add(取消);
            this.CancelButton = 取消;
            // 故意不设 AcceptButton：回车不提交，必须点「恢复该段」。
        }
    }
}
