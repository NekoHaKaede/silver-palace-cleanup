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
        private readonly Label _identityLabel;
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

            Text = "SilverPalace 着色器缓存清理";
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(640, 500);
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
            heading.Text = "SilverPalace 着色器缓存";
            heading.AutoSize = false;
            heading.Location = new Point(24, 13);
            heading.Size = new Size(592, 36);
            heading.Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
            heading.ForeColor = Color.White;
            heading.BackColor = Color.Transparent;
            heading.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(heading);

            Label subheading = new Label();
            subheading.Text = "只清理《白银之城》旧实例留下的重复缓存组 · 不动其他游戏";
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
            card.Size = new Size(592, 105);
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
            _statusGlyph.Location = new Point(14, 22);
            _statusGlyph.Size = new Size(48, 56);
            _statusGlyph.Font = new Font("Segoe UI Symbol", 23f, FontStyle.Bold);
            _statusGlyph.Text = "●";
            _statusGlyph.TextAlign = ContentAlignment.MiddleCenter;
            _statusGlyph.BackColor = Color.Transparent;
            card.Controls.Add(_statusGlyph);

            _statusTitle = new Label();
            _statusTitle.AutoSize = false;
            _statusTitle.Location = new Point(70, 15);
            _statusTitle.Size = new Size(506, 36);
            _statusTitle.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            _statusTitle.TextAlign = ContentAlignment.MiddleLeft;
            _statusTitle.BackColor = Color.Transparent;
            card.Controls.Add(_statusTitle);

            _statusDetail = new Label();
            _statusDetail.AutoSize = false;
            _statusDetail.Location = new Point(70, 54);
            _statusDetail.Size = new Size(510, 38);
            _statusDetail.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            _statusDetail.ForeColor = Muted;
            _statusDetail.TextAlign = ContentAlignment.TopLeft;
            _statusDetail.BackColor = Color.Transparent;
            card.Controls.Add(_statusDetail);

            Label pathLabel = new Label();
            pathLabel.AutoSize = false;
            pathLabel.Location = new Point(26, 213);
            pathLabel.Size = new Size(590, 22);
            pathLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            pathLabel.ForeColor = Ink;
            pathLabel.AutoEllipsis = true;
            pathLabel.Text = "位置：" + _displayPath;
            Controls.Add(pathLabel);

            _identityLabel = new Label();
            _identityLabel.AutoSize = false;
            _identityLabel.Location = new Point(26, 235);
            _identityLabel.Size = new Size(590, 22);
            _identityLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            _identityLabel.ForeColor = Amber;
            _identityLabel.AutoEllipsis = true;
            Controls.Add(_identityLabel);

            Label notes = new Label();
            notes.AutoSize = false;
            notes.Location = new Point(26, 268);
            notes.Size = new Size(590, 138);
            notes.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular);
            notes.ForeColor = Muted;
            notes.Text =
                "• 保留主键 77f0aa1f 的现有缓存，只清理同一 exe 的 +1、+2… 旧重复组。\r\n" +
                "• 其他程序应用键不同，不会被删；无法识别的文件一律保留。\r\n" +
                "• 游戏或残留进程仍在时不会清理；被其他程序占用的文件会跳过并报告。\r\n" +
                "• 不删除游戏文件、更新或存档；旧重复组若再次需要，游戏会重新生成。";
            Controls.Add(notes);

            _refreshButton = new Button();
            _refreshButton.Text = "刷新";
            _refreshButton.Location = new Point(24, 431);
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
            _cleanButton.Text = "清理重复缓存";
            _cleanButton.Location = new Point(390, 431);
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
                _identityLabel.Text = "";
                return;
            }

            if (!_info.Exists)
            {
                _identityLabel.Text = "";
                SetState(
                    Amber,
                    "没有找到 NVIDIA DXCache 目录",
                    "可能尚未生成缓存，或当前系统没有 NVIDIA 显卡驱动。",
                    false);
                return;
            }

            if (_info.TotalFileCount == 0)
            {
                _identityLabel.Text = "";
                SetState(
                    Green,
                    "DXCache 中没有着色器缓存",
                    "目前没有 .nvph 文件可检查。",
                    false);
                return;
            }

            if (_info.PrimaryFileCount == 0 && _info.DuplicateFileCount == 0)
            {
                _identityLabel.Text = "识别：未匹配到 SilverPalace 应用键 77f0aa1f";
                SetState(
                    Green,
                    "没有发现 SilverPalace 的重复缓存",
                    string.Format(
                        "DXCache 的 {0} 个 .nvph 均不属于已确认的 SilverPalace 应用键，全部保留。",
                        _info.TotalFileCount),
                    false);
                return;
            }

            string keyList = JoinKeys(_info.DuplicateAppKeys);
            if (_info.PrimaryFileCount == 0)
            {
                _identityLabel.Text = "识别：缺少主键 77f0aa1f，拒绝仅凭额外组清理";
                SetState(
                    Amber,
                    "缺少 SilverPalace 主缓存，未允许清理",
                    "只发现更高序号的应用键组，无法确认归属。为避免误删，本工具不会清理它们。",
                    false);
                return;
            }

            int gameFiles = _info.PrimaryFileCount + _info.DuplicateFileCount;
            long gameBytes = _info.PrimaryBytes + _info.DuplicateBytes;
            if (_info.DuplicateFileCount == 0)
            {
                _identityLabel.Text = "识别：主键 77f0aa1f（保留）· 未发现额外重复组";
                SetState(
                    Green,
                    "没有可清理的重复缓存",
                    string.Format(
                        "SilverPalace 共 {0} 个文件（{1}），全部属于需要保留的主缓存。",
                        _info.PrimaryFileCount,
                        ShaderCacheManager.FormatBytes(_info.PrimaryBytes)),
                    false);
                return;
            }

            _identityLabel.Text = "识别：保留主键 77f0aa1f · 仅清理额外重复组 " + keyList;
            SetState(
                Amber,
                string.Format("可清理重复缓存约 {0}", ShaderCacheManager.FormatBytes(_info.DuplicateBytes)),
                string.Format(
                    "SilverPalace 共 {0} 个文件（{1}）；保留主缓存 {2} 个（{3}），{4} 个重复缓存可清理。",
                    gameFiles,
                    ShaderCacheManager.FormatBytes(gameBytes),
                    _info.PrimaryFileCount,
                    ShaderCacheManager.FormatBytes(_info.PrimaryBytes),
                    _info.DuplicateFileCount),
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
            // Never clean while the game (including a windowless residual
            // process) is running. Clean that first in the main window.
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

            if (!_info.Exists || _info.PrimaryFileCount == 0 || _info.DuplicateFileCount == 0)
            {
                Reload();
                return;
            }

            string question =
                "只清理《白银之城》的旧重复缓存组：\r\n\r\n" +
                "    将删除：" + string.Format("{0} 个文件，约 {1}\r\n",
                    _info.DuplicateFileCount, ShaderCacheManager.FormatBytes(_info.DuplicateBytes)) +
                "    应用键：" + JoinKeys(_info.DuplicateAppKeys) + "\r\n\r\n" +
                "    将保留：" + string.Format("主键 77f0aa1f 的 {0} 个文件（{1}）\r\n",
                    _info.PrimaryFileCount, ShaderCacheManager.FormatBytes(_info.PrimaryBytes)) +
                string.Format("    其他程序：{0} 个文件（{1}）完全不动\r\n\r\n",
                    _info.OtherFileCount, ShaderCacheManager.FormatBytes(_info.OtherBytes)) +
                "• 只删除 NVIDIA DXCache 中匹配上述重复应用键的 .nvph 文件。\r\n" +
                "• 当前主缓存和其他游戏/程序的缓存不在清理范围。\r\n" +
                "• 被占用的文件会跳过；不会删除游戏文件、更新或存档。\r\n" +
                "• 旧重复组若以后再次被某个多开实例需要，会重新生成。\r\n\r\n" +
                "是否继续？";

            DialogResult answer = MessageBox.Show(
                this,
                question,
                "确认清理重复缓存",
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
                result = ShaderCacheManager.CleanDuplicates(_cacheDirectory);
            }
            catch (Exception error)
            {
                UseWaitCursor = false;
                _refreshButton.Enabled = true;
                MessageBox.Show(
                    this,
                    "清理重复缓存时发生错误：\r\n" + error.Message,
                    "清理失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Reload();
                return;
            }

            UseWaitCursor = false;
            _refreshButton.Enabled = true;

            if (!string.IsNullOrEmpty(result.BlockedReason))
            {
                SetState(Amber, "未执行清理", result.BlockedReason, false);
                return;
            }

            ShaderCacheInfo after = null;
            try
            {
                after = ShaderCacheManager.Scan(_cacheDirectory);
            }
            catch
            {
            }

            string released = ShaderCacheManager.FormatBytes(result.DeletedBytes);
            if (result.Failures.Count > 0)
            {
                string title = result.DeletedFiles > 0
                    ? string.Format("已释放 {0}，仍有 {1} 个重复文件未清理", released, result.Failures.Count)
                    : string.Format("{0} 个重复文件未能清理", result.Failures.Count);
                string detail = after != null && after.PrimaryFileCount > 0
                    ? string.Format(
                        "成功删除 {0} 个，跳过 {1} 个。主缓存未动；被占用的文件请关闭相关程序或重启后再试。",
                        result.DeletedFiles, result.Failures.Count)
                    : string.Format(
                        "成功删除 {0} 个，跳过 {1} 个。请点击“刷新”查看当前状态。",
                        result.DeletedFiles, result.Failures.Count);
                SetState(
                    Amber,
                    title,
                    detail,
                    after != null && after.PrimaryFileCount > 0 && after.DuplicateFileCount > 0);
                ShowFailureDetails(result);
                return;
            }

            if (result.DeletedFiles == 0)
            {
                Reload();
                return;
            }

            if (after != null && after.DuplicateFileCount == 0)
            {
                SetState(
                    Green,
                    string.Format("清理完成，已释放 {0}", released),
                    string.Format(
                        "已删除 {0} 个旧重复缓存；主缓存（{1} 个，{2}）和其他程序的缓存均未改动。",
                        result.DeletedFiles,
                        after.PrimaryFileCount,
                        ShaderCacheManager.FormatBytes(after.PrimaryBytes)),
                    false);
                return;
            }

            if (after != null)
            {
                SetState(
                    Amber,
                    string.Format("已释放 {0}，又发现 {1} 个重复文件", released, after.DuplicateFileCount),
                    "可能是后台程序重新生成了同名重复组。可关闭相关程序后再刷新重试。",
                    true);
                return;
            }

            SetState(
                Green,
                string.Format("清理完成，已释放 {0}", released),
                string.Format("已删除 {0} 个旧重复缓存。请点击“刷新”查看状态。", result.DeletedFiles),
                false);
        }

        private void ShowFailureDetails(ShaderCacheCleanupResult result)
        {
            StringBuilder message = new StringBuilder();
            message.AppendLine("以下重复缓存文件没有被删除（通常是被其他程序占用）：");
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
            message.AppendLine("主缓存和其他程序的缓存没有被改动。关闭相关程序后点击“刷新”再试；重启电脑也能释放占用。");
            MessageBox.Show(
                this,
                message.ToString(),
                "部分重复缓存被占用",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private static string JoinKeys(List<uint> keys)
        {
            if (keys == null || keys.Count == 0)
            {
                return "无";
            }

            StringBuilder text = new StringBuilder();
            for (int index = 0; index < keys.Count; index++)
            {
                if (index > 0)
                {
                    text.Append("、");
                }

                text.Append(keys[index].ToString("x8"));
            }

            return text.ToString();
        }
    }
}
