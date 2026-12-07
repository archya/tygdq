using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-2：两阶段软删除的确认框（纯代码构造，不动 Designer）。
    /// 申请模式收「删除原因」（可选）；确认模式显示已填原因并收当前账号密码。
    /// 两种模式都以「取消」为默认按钮，且故意不设 AcceptButton —— 回车不会直接提交，
    /// 必须点确定按钮，这一步才是真正的二次确认。
    /// </summary>
    public sealed class DeleteActionForm : Form
    {
        private readonly TextBox 原因框 = new TextBox();
        private readonly TextBox 密码框 = new TextBox();
        private readonly bool 要密码;

        public string 原因 { get { return 原因框.Text.Trim(); } }
        public string 密码 { get { return 密码框.Text; } }

        public DeleteActionForm(bool 是确认, string 段概要, string 已有原因, bool 需要密码)
        {
            要密码 = 是确认 && 需要密码;
            this.Text = 是确认 ? "确认删除该段成绩（最后一步）" : "申请删除该段成绩";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(540, 348);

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
            提示.Text = 是确认
                ? "确认后该段将从历史成绩列表移除；成绩正文仍保留在 Ttyping.db 中，不抹除、可由管理员恢复。这是最后一步，请核对上方 client_id。"
                : "申请后状态变为「待确认删除」，该段仍会出现在列表里、随时可撤销；只有再点「确认删除」并验证密码才会移除。";

            int y = 166;
            if (!是确认)
            {
                Label l = new Label();
                l.Text = "删除原因（可选，最多 100 字；会写入审计，不要填敏感内容）";
                l.Location = new Point(12, y);
                l.Size = new Size(516, 20);
                l.AutoSize = false;
                原因框.Location = new Point(12, y + 22);
                原因框.Size = new Size(516, 56);
                原因框.Multiline = true;
                原因框.MaxLength = 100;
                原因框.ScrollBars = ScrollBars.Vertical;
                this.Controls.Add(l);
                this.Controls.Add(原因框);
            }
            else
            {
                Label l = new Label();
                l.Text = "删除原因：" + (string.IsNullOrEmpty(已有原因) ? "(未填写)" : 已有原因);
                l.Location = new Point(12, y);
                l.Size = new Size(516, 20);
                l.AutoSize = false;
                this.Controls.Add(l);
                if (要密码)
                {
                    Label l2 = new Label();
                    l2.Text = "请输入当前登录账号的密码（验证通过才会执行）：";
                    l2.Location = new Point(12, y + 26);
                    l2.Size = new Size(516, 20);
                    l2.AutoSize = false;
                    密码框.Location = new Point(12, y + 48);
                    密码框.Size = new Size(516, 24);
                    密码框.PasswordChar = '*';
                    this.Controls.Add(l2);
                    this.Controls.Add(密码框);
                }
            }

            Button 确定 = new Button();
            确定.Text = 是确认 ? "确认删除" : "提交申请";
            确定.Location = new Point(330, 308);
            确定.Size = new Size(96, 28);
            确定.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.OK; };

            Button 取消 = new Button();
            取消.Text = "取消";
            取消.Location = new Point(432, 308);
            取消.Size = new Size(96, 28);
            取消.DialogResult = DialogResult.Cancel;

            this.Controls.Add(概要框);
            this.Controls.Add(提示);
            this.Controls.Add(确定);
            this.Controls.Add(取消);
            this.CancelButton = 取消;
            // 故意不设 AcceptButton：回车不提交，必须点确定，才算二次确认。
        }
    }
}
