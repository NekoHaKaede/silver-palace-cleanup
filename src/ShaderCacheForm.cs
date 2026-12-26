using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace SilverPalaceCleanup
{
    public sealed class ShaderCacheForm : Form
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
        private static readonly Color Accent = Color.FromArgb(194, 65, 12);
        private static readonly Color DisabledButton = Color.FromArgb(203, 213, 225);
        private static readonly Color SecondaryButton = Color.FromArgb(226, 232, 240);

        private readonly string _cacheDirectory;
        private readonly string _displayPath;
        private readonly Label _statusGlyph;
        private readonly Label _statusTitle;
        private readonly Label _statusDetail;
        private readonly Button _refreshButton;
        private readonly Button _cleanButton;
        private ShaderCacheInfo _info;

        public ShaderCacheForm()
            : this(ShaderCacheManager.GetDefaultCacheDirectory(), true)
        {
        }

        public ShaderCacheForm(string cacheDirectory)
            : this(cacheDirectory, false)
        {
        }

        private ShaderCacheForm(string cacheDirectory, bool showDefaultAlias)
        {
            _cacheDirectory = Path.GetFullPath(cacheDirectory);
            _displayPath = showDefaultAlias
                ? @"%LOCALAPPDATA%\NVIDIA\DXCache"
                : _cacheDirectory;

            Text = "NVIDIA 着色器缓存清理";
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(640, 458);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Icon = SystemIcons.Application;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 84;
            header.BackColor = Navy;
            Controls.Add(header);

            Label heading = new Label();
            heading.Text = "NVIDIA 着色器缓存清理";
            heading.AutoSize = false;
            heading.Location = new Point(24, 13);
            heading.Size = new Size(592, 36);
            heading.Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
            heading.ForeColor = Color.White;
            heading.BackColor = Color.Transparent;
            heading.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(heading);

            Label subheading = new Label();
            subheading.Text = "清理 DXCache 的 .nvph 缓存 · 释放 C 盘空间";
            subheading.AutoSize = false;
            subheading.Location = new Point(25, 49);
            subheading.Size = new Size(590, 24);
            subheading.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            subheading.ForeColor = NavySoft;
            subheading.BackColor = Color.Transparent;
            subheading.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(subheading);

            Panel card = new Panel();
            card.Location = new Point(24, 101);
            card.Size = new Size(592, 99);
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
            _statusGlyph.Location = new Point(14, 19);
            _statusGlyph.Size = new Size(48, 56);
            _statusGlyph.Font = new Font("Segoe UI Symbol", 23f, FontStyle.Bold);
            _statusGlyph.Text = "●";
            _statusGlyph.TextAlign = ContentAlignment.MiddleCenter;
            _statusGlyph.BackColor = Color.Transparent;
            card.Controls.Add(_statusGlyph);

            _statusTitle = new Label();
            _statusTitle.AutoSize = false;
            _statusTitle.Location = new Point(70, 13);
            _statusTitle.Size = new Size(506, 34);
            _statusTitle.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            _statusTitle.TextAlign = ContentAlignment.MiddleLeft;
            _statusTitle.BackColor = Color.Transparent;
            card.Controls.Add(_statusTitle);

            _statusDetail = new Label();
            _statusDetail.AutoSize = false;
            _statusDetail.Location = new Point(70, 49);
            _statusDetail.Size = new Size(506, 32);
            _statusDetail.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            _statusDetail.ForeColor = Muted;
            _statusDetail.TextAlign = ContentAlignment.TopLeft;
            _statusDetail.BackColor = Color.Transparent;
            card.Controls.Add(_statusDetail);

            Label pathLabel = new Label();
            pathLabel.AutoSize = false;
            pathLabel.Location = new Point(26, 210);
            pathLabel.Size = new Size(590, 24);
            pathLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            pathLabel.ForeColor = Ink;
            pathLabel.AutoEllipsis = true;
            pathLabel.Text = "位置：" + _displayPath;
            Controls.Add(pathLabel);

            Label notes = new Label();
            notes.AutoSize = false;
            notes.Location = new Point(26, 244);
            notes.Size = new Size(590, 116);
            notes.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular);
            notes.ForeColor = Muted;
            notes.Text =
                "清理范围：DXCache 顶层的全部 .nvph 文件（保留 .dat、其他文件和子目录）。\r\n" +
                "• 这些缓存由全机 DirectX 程序共享，无法可靠按游戏区分。\r\n" +
                "• 清理后游戏首次启动会重新编译着色器，可能暂时变慢或卡顿。\r\n" +
                "• 游戏或其残留进程仍在时不会清理；被其他程序占用的文件会跳过。";
            Controls.Add(notes);

            _refreshButton = new Button();
            _refreshButton.Text = "刷新";
            _refreshButton.Location = new Point(24, 391);
            _refreshButton.Size = new Size(100, 40);
            _refreshButton.FlatStyle = FlatStyle.Flat;
            _refreshButton.FlatAppearance.BorderSize = 1;
            _refreshButton.FlatAppearance.BorderColor = Color.FromArgb(190, 202, 216);
            _refreshButton.BackColor = SecondaryButton;
            _refreshButton.ForeColor = Ink;
            _refreshButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _refreshButton.Cursor = Cursors.Hand;
            _refreshButton.Click += delegate { Reload(); };
            Controls.Add(_refreshButton);

            _cleanButton = new Button();
            _cleanButton.Text = "清空 DXCache";
            _cleanButton.Location = new Point(390, 391);
            _cleanButton.Size = new Size(226, 40);
            _cleanButton.FlatStyle = FlatStyle.Flat;
            _cleanButton.FlatAppearance.BorderSize = 0;
            _cleanButton.BackColor = Accent;
            _cleanButton.ForeColor = Color.White;
            _cleanButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _cleanButton.Cursor = Cursors.Hand;
            _cleanButton.Click += CleanButton_Click;
            Controls.Add(_cleanButton);

            Load += delegate { Reload(); };
        }

        private void Reload()
        {
            try
            {
                _info = ShaderCacheManager.Scan(_cacheDirectory);
            }
            catch (Exception error)
            {
                SetState(Red, "扫描着色器缓存失败", error.Message, false);
                return;
            }

            if (!_info.Exists)
            {
                SetState(
                    Amber,
                    "没有找到 NVIDIA DXCache 目录",
                    "可能尚未生成缓存，或当前系统没有 NVIDIA 显卡驱动。",
                    false);
                return;
            }

            if (_info.FileCount == 0)
            {
                SetState(
                    Green,
                    "没有可清理的着色器缓存",
                    "DXCache 中目前没有 .nvph 文件。",
                    false);
                return;
            }

            string detail = string.Format(
                "{0} 个 .nvph 文件 · 最近写入 {1}",
                _info.FileCount,
                _info.NewestWriteTime.HasValue
                    ? _info.NewestWriteTime.Value.ToString("yyyy-MM-dd HH:mm")
                    : "未知");
            SetState(
                Amber,
                string.Format("DXCache 占用约 {0}", ShaderCacheManager.FormatBytes(_info.TotalBytes)),
                detail,
                true);
        }

        private void SetState(Color color, string title, string detail, bool canClean)
        {
            _statusGlyph.ForeColor = color;
            _statusTitle.ForeColor = color;
            _statusTitle.Text = title;
            _statusDetail.Text = detail;

            _cleanButton.Enabled = canClean;
            _cleanButton.BackColor = canClean ? Accent : DisabledButton;
            _cleanButton.Cursor = canClean ? Cursors.Hand : Cursors.Default;
        }

        private void CleanButton_Click(object sender, EventArgs e)
        {
            // Never clear a cache while the game (including a windowless
            // residual process) is running. The user can clean that first in
            // the main window, then return here.
            List<GameProcessInfo> running;
            try
            {
                running = GameProcessManager.Scan();
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    this,
                    "无法检查游戏进程，本次没有清理缓存：\r\n" + error.Message,
                    "未执行清理",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (running.Count > 0)
            {
                MessageBox.Show(
                    this,
                    "检测到 SilverPalace 游戏进程仍在运行（包括无窗口的残留进程）。\r\n\r\n" +
                    "请先正常退出游戏。若窗口已关闭但进程残留，请先回到主窗口使用“清理残留进程”，" +
                    "再回到这里点击“刷新”。\r\n\r\n本次没有删除任何缓存文件。",
                    "游戏尚未完全退出",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Reload();
                return;
            }

            try
            {
                _info = ShaderCacheManager.Scan(_cacheDirectory);
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    this,
                    "重新扫描缓存失败，本次没有清理：\r\n" + error.Message,
                    "未执行清理",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Reload();
                return;
            }

            if (!_info.Exists || _info.FileCount == 0)
            {
                Reload();
                return;
            }

            string question =
                "即将清空 NVIDIA DXCache 中的 .nvph 着色器缓存：\r\n\r\n" +
                "    位置：" + _displayPath + "\r\n" +
                string.Format("    文件：{0} 个，共约 {1}\r\n\r\n",
                    _info.FileCount, ShaderCacheManager.FormatBytes(_info.TotalBytes)) +
                "• 这是全机 DirectX 程序共享的缓存，无法只清理某一款游戏。\r\n" +
                "• 清理后首次启动游戏会重新编译着色器，可能变慢或短暂卡顿。\r\n" +
                "• 不会删除 .dat、其他文件、游戏文件或存档。\r\n" +
                "• 正被其他程序占用的文件会跳过。\r\n\r\n" +
                "请确认没有其他重要游戏或 3D 程序正在使用缓存。是否继续？";

            DialogResult answer = MessageBox.Show(
                this,
                question,
                "确认清空 NVIDIA 着色器缓存",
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

            ShaderCacheCleanupResult result;
            try
            {
                result = ShaderCacheManager.Clean(_cacheDirectory);
            }
            catch (Exception error)
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                MessageBox.Show(
                    this,
                    "清理缓存时发生错误：\r\n" + error.Message,
                    "清理失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Reload();
                return;
            }

            UseWaitCursor = false;
            _refreshButton.Enabled = true;

            try
            {
                _info = ShaderCacheManager.Scan(_cacheDirectory);
            }
            catch
            {
                _info = null;
            }

            int remainingFiles = _info == null ? -1 : _info.FileCount;
            long remainingBytes = _info == null ? 0 : _info.TotalBytes;
            string released = ShaderCacheManager.FormatBytes(result.DeletedBytes);

            if (result.Failures.Count > 0)
            {
                string title = result.DeletedFiles > 0
                    ? string.Format("已释放 {0}，仍有 {1} 个文件未清理", released, result.Failures.Count)
                    : string.Format("{0} 个文件未能清理", result.Failures.Count);
                string detail = remainingFiles >= 0
                    ? string.Format(
                        "成功删除 {0} 个，跳过 {1} 个。剩余约 {2}；被占用的文件请关闭相关程序或重启后再试。",
                        result.DeletedFiles, result.Failures.Count,
                        ShaderCacheManager.FormatBytes(remainingBytes))
                    : "已删除部分文件，但有文件未能清理。请关闭相关程序或重启后再试。";
                SetState(Amber, title, detail, remainingFiles > 0);
                ShowFailureDetails(result);
                return;
            }

            if (result.DeletedFiles == 0)
            {
                Reload();
                return;
            }

            if (remainingFiles == 0)
            {
                SetState(
                    Green,
                    string.Format("清理完成，已释放 {0}", released),
                    string.Format(
                        "已删除 {0} 个 .nvph 文件。首次进入游戏时会重新编译着色器，短暂卡顿属于正常现象。",
                        result.DeletedFiles),
                    false);
                return;
            }

            if (remainingFiles > 0)
            {
                SetState(
                    Amber,
                    string.Format("已释放 {0}，但检测到新缓存", released),
                    string.Format(
                        "已删除 {0} 个；清理后又出现 {1} 个（约 {2}）。通常是后台程序重新写入，可关闭 NVIDIA App/录制后再刷新。",
                        result.DeletedFiles, remainingFiles,
                        ShaderCacheManager.FormatBytes(remainingBytes)),
                    true);
                return;
            }

            SetState(
                Green,
                string.Format("清理完成，已释放 {0}", released),
                string.Format("已删除 {0} 个 .nvph 文件。请点击“刷新”查看当前缓存状态。", result.DeletedFiles),
                false);
        }

        private void ShowFailureDetails(ShaderCacheCleanupResult result)
        {
            StringBuilder message = new StringBuilder();
            message.AppendLine("以下缓存文件没有被删除（通常是被其他程序占用）：");
            message.AppendLine();

            int shown = 0;
            foreach (ShaderCacheFailure failure in result.Failures)
            {
                if (shown >= 8)
                {
                    break;
                }

                message.AppendLine(string.Format(
                    "• {0}（{1}）：{2}",
                    failure.FileName,
                    ShaderCacheManager.FormatBytes(failure.Bytes),
                    failure.Reason));
                shown++;
            }

            if (result.Failures.Count > shown)
            {
                message.AppendLine(string.Format("……以及另外 {0} 个文件。", result.Failures.Count - shown));
            }

            message.AppendLine();
            message.AppendLine("关闭 NVIDIA App / 叠加层 / 录制或其他游戏后，点击“刷新”再试；重启电脑也能释放占用。");
            MessageBox.Show(
                this,
                message.ToString(),
                "部分缓存被占用",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }
}
