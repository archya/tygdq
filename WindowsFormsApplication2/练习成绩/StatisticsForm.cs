using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using TypingPractice.Core;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P1-4：只读「成绩统计」窗口（纯代码构造，不动 Designer）。
    /// 数据来自 PracticeStatistics.计算() 的纯计算结果，本窗口只做格式化展示；
    /// 不写库、不验密、不记审计，与 P1-3 的「显示已逻辑删除」开关同属纯显示动作。
    /// </summary>
    public sealed class StatisticsForm : Form
    {
        public StatisticsForm(PracticeStatisticsResult r, string 范围)
        {
            this.Text = "成绩统计（只读）";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Size = new Size(780, 540);
            this.MinimumSize = new Size(640, 420);
            this.ShowIcon = false;

            Label 汇总 = new Label();
            汇总.Dock = DockStyle.Top;
            汇总.Height = 176;
            汇总.AutoSize = false;
            汇总.Padding = new Padding(12, 10, 12, 6);
            汇总.Text = 汇总文本(r, 范围);

            Label 分组标题 = new Label();
            分组标题.Text = "按本地日分组（stat_date 由完成时刻 UTC 加时区偏移还原）";
            分组标题.Dock = DockStyle.Top;
            分组标题.Height = 22;
            分组标题.Padding = new Padding(12, 4, 0, 0);

            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AllowUserToOrderColumns = false;
            grid.RowHeadersVisible = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            加列(grid, "本地日", 130);
            加列(grid, "段数", 80);
            加列(grid, "字数", 100);
            加列(grid, "键数", 100);
            加列(grid, "用时(秒)", 100);
            加列(grid, "平均速度", 100);
            加列(grid, "最快", 90);
            加列(grid, "最慢", 90);
            if (r != null && r.ByDay != null)
                foreach (DailyPracticeStat d in r.ByDay)
                    grid.Rows.Add(d.StatDate,
                        d.Segments.ToString(CultureInfo.InvariantCulture),
                        d.CharCount.ToString(CultureInfo.InvariantCulture),
                        d.Keystrokes.ToString(CultureInfo.InvariantCulture),
                        数(d.DurationSec), 数(d.AverageSpeed), 数(d.MaxSpeed), 数(d.MinSpeed));

            Panel 底 = new Panel();
            底.Dock = DockStyle.Bottom;
            底.Height = 44;
            Label 说明 = new Label();
            说明.Text = "纯只读统计：不含已逻辑删除段，待确认删除段仍计入；速度/击键/码长按段简单平均，不做加权。";
            说明.Location = new Point(12, 14);
            说明.Size = new Size(590, 20);
            说明.AutoSize = false;
            Button 关闭 = new Button();
            关闭.Text = "关闭";
            关闭.Location = new Point(660, 9);
            关闭.Size = new Size(90, 26);
            关闭.DialogResult = DialogResult.Cancel;
            底.Controls.Add(说明);
            底.Controls.Add(关闭);

            // Dock 顺序：先 Fill，再 Bottom，最后两个 Top。
            this.Controls.Add(grid);
            this.Controls.Add(底);
            this.Controls.Add(分组标题);
            this.Controls.Add(汇总);
            this.CancelButton = 关闭;
        }

        private static void 加列(DataGridView grid, string 名, int 宽)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = 名;
            c.Name = 名;
            c.Width = 宽;
            c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(c);
        }

        private static string 汇总文本(PracticeStatisticsResult r, string 范围)
        {
            if (r == null) return "没有可统计的成绩。";
            StringBuilder b = new StringBuilder();
            b.AppendLine("可见范围：" + 范围
                + "    统计段数：" + r.Segments.ToString(CultureInfo.InvariantCulture)
                + "    日期跨度：" + (string.IsNullOrEmpty(r.FirstStatDate) ? "(无)" : r.FirstStatDate + " ~ " + r.LastStatDate));
            b.AppendLine("总字数：" + r.CharCount.ToString(CultureInfo.InvariantCulture)
                + "    总键数：" + r.Keystrokes.ToString(CultureInfo.InvariantCulture)
                + "    总用时(秒)：" + 数(r.DurationSec)
                + "    总打词：" + r.TypedWords.ToString(CultureInfo.InvariantCulture));
            b.AppendLine("平均速度（按段）：" + 数(r.AverageSpeed)
                + "    最快：" + 数(r.MaxSpeed) + "    最慢：" + 数(r.MinSpeed)
                + "    平均击键：" + 数(r.AverageKeystrokeRate)
                + "    平均码长：" + 数(r.AverageCodeLength));
            b.AppendLine("总回改：" + r.Corrections.ToString(CultureInfo.InvariantCulture)
                + "    总退格：" + r.Backspaces.ToString(CultureInfo.InvariantCulture)
                + "    总错字：" + r.Errors.ToString(CultureInfo.InvariantCulture)
                + "    重打段数：" + r.RetypeSegments.ToString(CultureInfo.InvariantCulture));
            b.AppendLine("待确认删除段数：" + r.PendingDeleteSegments.ToString(CultureInfo.InvariantCulture)
                + "    （已逻辑删除段不计入；raw_goal / detail_json 不参与统计）");
            return b.ToString();
        }

        private static string 数(double v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
