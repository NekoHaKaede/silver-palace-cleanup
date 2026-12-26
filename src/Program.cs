using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace SilverPalaceCleanup
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public sealed class MainForm : Form
    {
        private static readonly Color Navy = Color.FromArgb(20, 43, 70);
        private static readonly Color NavySoft = Color.FromArgb(199, 213, 229);
        private static readonly Color Page = Color.FromArgb(244, 247, 251);
        private static readonly Color Ink = Color.FromArgb(25, 39, 57);
        private static readonly Color Muted = Color.FromArgb(92, 107, 125);
        private static readonly Color Border = Color.FromArgb(215, 223, 233);
        private static readonly Color Green = Color.FromArgb(21, 128, 61);
        private static readonly Color Amber = Color.FromArgb(180, 83, 9);
        private static readonly Color Red = Color.FromArgb(185, 28, 28);
        private static readonly Color DisabledButton = Color.FromArgb(203, 213, 225);
        private static readonly Color SecondaryButton = Color.FromArgb(226, 232, 240);

        private readonly Label _statusGlyph;
        private readonly Label _statusTitle;
        private readonly Label _statusDetail;
        private readonly ListView _processList;
        private readonly Button _refreshButton;
        private readonly Button _cacheButton;
        private readonly Button _cleanButton;
        private readonly Label _footNote;
        private List<GameProcessInfo> _scan = new List<GameProcessInfo>();

        public MainForm()
        {
            Text = "SilverPalace 清理工具";
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(640, 490);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Icon = SystemIcons.Application;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 84;
            header.BackColor = Navy;
            Controls.Add(header);

            Label heading = new Label();
            heading.Text = "SilverPalace 清理工具";
            heading.AutoSize = false;
            heading.Location = new Point(24, 13);
            heading.Size = new Size(592, 36);
            heading.Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
            heading.ForeColor = Color.White;
            heading.BackColor = Color.Transparent;
            heading.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(heading);

            Label subheading = new Label();
            subheading.Text = "残留进程清理 · SilverPalace 重复着色器缓存清理";
            subheading.AutoSize = false;
            subheading.Location = new Point(25, 49);
            subheading.Size = new Size(590, 24);
            subheading.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            subheading.ForeColor = NavySoft;
            subheading.BackColor = Color.Transparent;
            subheading.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(subheading);

            Panel card = new Panel();
            card.Location = new Point(24, 103);
            card.Size = new Size(592, 91);
            card.BackColor = Color.White;
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Border))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };
            Controls.Add(card);

            _statusGlyph = new Label();
            _statusGlyph.AutoSize = false;
            _statusGlyph.Location = new Point(14, 14);
            _statusGlyph.Size = new Size(48, 56);
            _statusGlyph.Font = new Font("Segoe UI Symbol", 23f, FontStyle.Bold);
            _statusGlyph.Text = "●";
            _statusGlyph.TextAlign = ContentAlignment.MiddleCenter;
            _statusGlyph.BackColor = Color.Transparent;
            card.Controls.Add(_statusGlyph);

            _statusTitle = new Label();
            _statusTitle.AutoSize = false;
            _statusTitle.Location = new Point(70, 12);
            _statusTitle.Size = new Size(506, 31);
            _statusTitle.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
            _statusTitle.TextAlign = ContentAlignment.MiddleLeft;
            _statusTitle.BackColor = Color.Transparent;
            card.Controls.Add(_statusTitle);

            _statusDetail = new Label();
            _statusDetail.AutoSize = false;
            _statusDetail.Location = new Point(70, 44);
            _statusDetail.Size = new Size(506, 38);
            _statusDetail.Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Regular);
            _statusDetail.ForeColor = Muted;
            _statusDetail.TextAlign = ContentAlignment.TopLeft;
            _statusDetail.BackColor = Color.Transparent;
            card.Controls.Add(_statusDetail);

            _processList = new ListView();
            _processList.Location = new Point(24, 210);
            _processList.Size = new Size(592, 160);
            _processList.View = View.Details;
            _processList.FullRowSelect = true;
            _processList.HideSelection = false;
            _processList.MultiSelect = false;
            _processList.GridLines = false;
            _processList.ShowItemToolTips = true;
            _processList.BorderStyle = BorderStyle.FixedSingle;
            _processList.BackColor = Color.White;
            _processList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _processList.Columns.Add("PID", 82, HorizontalAlignment.Left);
            _processList.Columns.Add("进程启动时间", 182, HorizontalAlignment.Left);
            _processList.Columns.Add("窗口状态", 300, HorizontalAlignment.Left);
            Controls.Add(_processList);

            _footNote = new Label();
            _footNote.AutoSize = false;
            _footNote.Location = new Point(26, 378);
            _footNote.Size = new Size(590, 40);
            _footNote.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            _footNote.ForeColor = Muted;
            _footNote.Text =
                "残留进程：只清理无窗口的 SilverPalace 主进程；着色器缓存：只清旧重复组。\r\n" +
                "不会关闭启动器或 NVIDIA 进程，无后台常驻、不联网、不改动游戏设置。";
            Controls.Add(_footNote);

            _refreshButton = new Button();
            _refreshButton.Text = "刷新";
            _refreshButton.Location = new Point(24, 427);
            _refreshButton.Size = new Size(92, 40);
            _refreshButton.FlatStyle = FlatStyle.Flat;
            _refreshButton.FlatAppearance.BorderSize = 1;
            _refreshButton.FlatAppearance.BorderColor = Color.FromArgb(190, 202, 216);
            _refreshButton.BackColor = SecondaryButton;
            _refreshButton.ForeColor = Ink;
            _refreshButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _refreshButton.Cursor = Cursors.Hand;
            _refreshButton.Click += delegate { RefreshScan(null); };
            Controls.Add(_refreshButton);

            _cacheButton = new Button();
            _cacheButton.Text = "着色器缓存…";
            _cacheButton.Location = new Point(124, 427);
            _cacheButton.Size = new Size(158, 40);
            _cacheButton.FlatStyle = FlatStyle.Flat;
            _cacheButton.FlatAppearance.BorderSize = 1;
            _cacheButton.FlatAppearance.BorderColor = Color.FromArgb(234, 179, 8);
            _cacheButton.BackColor = Color.FromArgb(254, 243, 199);
            _cacheButton.ForeColor = Color.FromArgb(120, 53, 15);
            _cacheButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _cacheButton.Cursor = Cursors.Hand;
            _cacheButton.Click += CacheButton_Click;
            Controls.Add(_cacheButton);

            _cleanButton = new Button();
            _cleanButton.Text = "清理残留进程";
            _cleanButton.Location = new Point(396, 427);
            _cleanButton.Size = new Size(220, 40);
            _cleanButton.FlatStyle = FlatStyle.Flat;
            _cleanButton.FlatAppearance.BorderSize = 0;
            _cleanButton.BackColor = Red;
            _cleanButton.ForeColor = Color.White;
            _cleanButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _cleanButton.Cursor = Cursors.Hand;
            _cleanButton.Click += CleanButton_Click;
            Controls.Add(_cleanButton);

            RefreshScan(null);
        }

        private void CacheButton_Click(object sender, EventArgs e)
        {
            using (ShaderCacheForm dialog = new ShaderCacheForm())
            {
                dialog.ShowDialog(this);
            }

            RefreshScan(null);
        }

        private void RefreshScan(string successDetail)
        {
            try
            {
                _scan = GameProcessManager.Scan();
            }
            catch (Exception error)
            {
                _scan = new List<GameProcessInfo>();
                _processList.Items.Clear();
                _processList.Visible = false;
                SetState(Red, "扫描失败", error.Message, false);
                return;
            }

            int withWindow = 0;
            int withoutWindow = 0;
            _processList.BeginUpdate();
            try
            {
                _processList.Items.Clear();
                foreach (GameProcessInfo info in _scan)
                {
                    string started = info.StartTime.HasValue
                        ? info.StartTime.Value.ToString("yyyy-MM-dd HH:mm:ss")
                        : "未知";
                    string windowState;

                    if (info.HasVisibleWindow)
                    {
                        withWindow++;
                        windowState = "有窗口（可能正在运行）";
                    }
                    else
                    {
                        withoutWindow++;
                        windowState = info.PathVerified
                            ? "无窗口（疑似残留）"
                            : "无窗口（路径未验证）";
                    }

                    ListViewItem item = new ListViewItem(new string[]
                    {
                        info.Pid.ToString(), started, windowState
                    });
                    item.ForeColor = info.HasVisibleWindow ? Ink : Red;
                    item.ToolTipText = string.IsNullOrEmpty(info.ImagePath)
                        ? "无法读取完整路径；仅按游戏主进程名校验。"
                        : info.ImagePath;
                    _processList.Items.Add(item);
                }
            }
            finally
            {
                _processList.EndUpdate();
            }

            if (_scan.Count == 0)
            {
                _processList.Visible = false;
                string detail = successDetail ??
                    "SilverPalace 已完全退出，启动器不会再把游戏判定为运行中。";
                SetState(Green, successDetail == null ? "没有残留的游戏进程" : "清理完成", detail, false);
                return;
            }

            _processList.Visible = true;

            if (withWindow > 0)
            {
                string detail = "检测到带窗口的游戏进程。请先在游戏内正常退出，再点击“刷新”。";
                if (withoutWindow > 0)
                {
                    detail = string.Format(
                        "有 {0} 个带窗口的进程，另有 {1} 个无窗口进程。请先退出游戏再刷新。",
                        withWindow, withoutWindow);
                }
                SetState(Amber, "游戏仍在运行，未执行清理", detail, false);
                return;
            }

            SetState(
                Red,
                string.Format("发现 {0} 个残留的游戏进程", withoutWindow),
                "窗口已经关闭，但主进程还没有退出。点击右侧按钮清理并释放显存。",
                true);
        }

        private void SetState(Color color, string title, string detail, bool canClean)
        {
            _statusGlyph.ForeColor = color;
            _statusTitle.ForeColor = color;
            _statusTitle.Text = title;
            _statusDetail.Text = detail;

            _cleanButton.Enabled = canClean;
            _cleanButton.BackColor = canClean ? Red : DisabledButton;
            _cleanButton.Cursor = canClean ? Cursors.Hand : Cursors.Default;
        }

        private void CleanButton_Click(object sender, EventArgs e)
        {
            // Re-scan first. This avoids acting on a stale list if the user
            // started the game again while this window was open.
            try
            {
                _scan = GameProcessManager.Scan();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "重新扫描失败：\r\n" + error.Message,
                    "未执行清理", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RefreshScan(null);
                return;
            }

            if (_scan.Count == 0)
            {
                RefreshScan(null);
                return;
            }

            List<GameProcessInfo> targets = new List<GameProcessInfo>();
            StringBuilder listText = new StringBuilder();
            foreach (GameProcessInfo info in _scan)
            {
                if (info.HasVisibleWindow)
                {
                    // Safety rule: never terminate while any game window exists.
                    RefreshScan(null);
                    MessageBox.Show(
                        this,
                        "检测到游戏窗口仍然存在。为免误杀正在运行的游戏，本次没有清理。\r\n\r\n" +
                        "请先在游戏内退出，再重新打开本工具或点击“刷新”。",
                        "游戏仍在运行",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                targets.Add(info);
                listText.AppendLine(string.Format("    PID {0}    启动于 {1}",
                    info.Pid,
                    info.StartTime.HasValue
                        ? info.StartTime.Value.ToString("HH:mm:ss")
                        : "未知"));
            }

            string question =
                "将结束以下无窗口的 SilverPalace 残留游戏进程：\r\n\r\n" +
                listText.ToString() +
                "\r\n请确认当前游戏已经关闭，没有未保存的进度。\r\n" +
                "只结束游戏主进程，不会关闭启动器或其他程序。\r\n\r\n是否继续？";

            DialogResult answer = MessageBox.Show(
                this,
                question,
                "确认清理残留进程",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (answer != DialogResult.Yes)
            {
                return;
            }

            _refreshButton.Enabled = false;
            _cleanButton.Enabled = false;
            UseWaitCursor = true;
            CleanupResult result;

            try
            {
                result = GameProcessManager.TerminateResiduals(targets);
            }
            catch (Exception error)
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                MessageBox.Show(this, "清理时发生错误：\r\n" + error.Message,
                    "清理失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RefreshScan(null);
                return;
            }
            finally
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
            }

            if (result.Failures.Count > 0)
            {
                StringBuilder message = new StringBuilder();
                message.AppendLine("部分进程没有清理成功：");
                message.AppendLine();
                foreach (string failure in result.Failures)
                {
                    message.AppendLine("• " + failure);
                }

                if (result.TerminatedPids.Count > 0)
                {
                    message.AppendLine();
                    message.AppendLine(string.Format(
                        "已成功结束 {0} 个进程。", result.TerminatedPids.Count));
                }

                MessageBox.Show(this, message.ToString(), "清理未完全成功",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshScan(null);
                return;
            }

            string success;
            if (result.TerminatedPids.Count > 0)
            {
                success = string.Format(
                    "已结束 {0} 个残留游戏进程，相关显存应该已经释放。\r\n现在可以重新打开启动器。",
                    result.TerminatedPids.Count);
            }
            else
            {
                success = "残留进程在清理前已自行退出。现在可以重新打开启动器。";
            }

            RefreshScan(success);

            // RefreshScan rescans; if something unexpectedly remains, show it
            // rather than claiming success. With normal exits the list is empty.
            if (_scan.Count > 0)
            {
                MessageBox.Show(
                    this,
                    string.Format("清理请求已执行，但重新扫描后仍看到 {0} 个同名进程。\r\n" +
                        "请点击“刷新”查看状态，或重启电脑。", _scan.Count),
                    "请再次检查",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
    }
}
