using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-4：管理员全量导出的验密框（纯代码构造，不动 Designer）。
    /// 与 P1-2 的 DeleteActionForm、P1-3 的 RestoreActionForm 分开新建，
    /// 避免改动已验收的删除 / 恢复链路，也避免「确认删除」文案出现在本窗口。
    /// 默认按钮是「取消」，且故意不设 AcceptButton —— 回车不会误触发落盘。
    /// </summary>
    public sealed class ExportActionForm : Form
    {
        private readonly TextBox 密码框 = new TextBox();

        public string 密码 { get { return 密码框.Text; } }

        public ExportActionForm(string 概要)
        {
            this.Text = "导出成绩明细（管理员确认）";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(560, 330);

            TextBox 概要框 = new TextBox();
            概要框.Location = new Point(12, 12);
            概要框.Size = new Size(536, 112);
            概要框.Multiline = true;
            概要框.ReadOnly = true;
            概要框.WordWrap = false;
            概要框.ScrollBars = ScrollBars.Both;
            概要框.BackColor = Color.White;
            概要框.Text = 概要;

            Label 提示 = new Label();
            提示.Location = new Point(12, 132);
            提示.Size = new Size(536, 44);
            提示.AutoSize = false;
            提示.Text = "导出的 CSV 会写到本地磁盘，含成绩明细与账号 ID 快照，请自行保管；不含成绩全文 raw_goal 与 detail_json，也不含已逻辑删除的段。保存位置在下一步选择，可取消。";

            Label 范围 = new Label();
            范围.Text = "格式：UTF-8 with BOM，逗号分隔，Excel 可直接打开；仅导出当前可见范围。";
            范围.Location = new Point(12, 180);
            范围.Size = new Size(536, 20);
            范围.AutoSize = false;

            Label 密码提示 = new Label();
            密码提示.Text = "请输入当前登录管理员的密码（验证通过才会选择保存位置）：";
            密码提示.Location = new Point(12, 208);
            密码提示.Size = new Size(536, 20);
            密码提示.AutoSize = false;

            密码框.Location = new Point(12, 230);
            密码框.Size = new Size(536, 24);
            密码框.PasswordChar = '*';

            Button 确定 = new Button();
            确定.Text = "导出并保存";
            确定.Location = new Point(344, 290);
            确定.Size = new Size(100, 28);
            确定.Click += delegate(object s, EventArgs e) { this.DialogResult = DialogResult.OK; };

            Button 取消 = new Button();
            取消.Text = "取消";
            取消.Location = new Point(448, 290);
            取消.Size = new Size(100, 28);
            取消.DialogResult = DialogResult.Cancel;

            this.Controls.Add(概要框);
            this.Controls.Add(提示);
            this.Controls.Add(范围);
            this.Controls.Add(密码提示);
            this.Controls.Add(密码框);
            this.Controls.Add(确定);
            this.Controls.Add(取消);
            this.CancelButton = 取消;
            // 故意不设 AcceptButton：回车不提交。
        }
    }
}
