using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SilverPalaceCleanup
{
    public sealed class GameProcessInfo
    {
        public int Pid { get; set; }
        public DateTime? StartTime { get; set; }
        public bool HasVisibleWindow { get; set; }
        public string ImagePath { get; set; }
        public bool PathVerified { get; set; }
    }

    public sealed class CleanupResult
    {
        public CleanupResult()
        {
            TerminatedPids = new List<int>();
            AlreadyExitedPids = new List<int>();
            Failures = new List<string>();
        }

        public List<int> TerminatedPids { get; private set; }
        public List<int> AlreadyExitedPids { get; private set; }
        public List<string> Failures { get; private set; }
    }

    /// <summary>
    /// Locates only SilverPalace's shipping game process and terminates only
    /// processes that have no visible window at the moment of the action.
    /// </summary>
    public static class GameProcessManager
    {
        public const string ProcessName = "SilverPalaceClient-Win64-Shipping";

        // The final path components identify this game installation; the drive
        // and launcher folder are deliberately not hard-coded.
        private const string ExpectedPathSuffix =
            @"\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe";

        private const uint ProcessQueryLimitedInformation = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(
            uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageNameW(
            IntPtr processHandle, uint flags, StringBuilder exeName, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public static string TryGetImagePath(int pid)
        {
            IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                StringBuilder buffer = new StringBuilder(2048);
                int length = buffer.Capacity;
                if (QueryFullProcessImageNameW(handle, 0, buffer, ref length))
                {
                    return buffer.ToString();
                }

                return null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        public static bool IsExpectedImagePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string normalized = path.Replace('/', '\\');
            return normalized.EndsWith(ExpectedPathSuffix, StringComparison.OrdinalIgnoreCase);
        }

        public static List<GameProcessInfo> Scan()
        {
            List<GameProcessInfo> found = new List<GameProcessInfo>();
            Process[] processes = Process.GetProcessesByName(ProcessName);

            try
            {
                foreach (Process process in processes)
                {
                    try
                    {
                        process.Refresh();

                        // A terminated process can remain briefly visible while
                        // another program still holds a handle. It is not a
                        // residual process and must not be listed as one.
                        try
                        {
                            if (process.HasExited)
                            {
                                continue;
                            }
                        }
                        catch (InvalidOperationException)
                        {
                            continue;
                        }
                        catch (Win32Exception)
                        {
                            // A restricted query does not mean the process has exited.
                        }

                        string path = TryGetImagePath(process.Id);
                        bool verified = IsExpectedImagePath(path);

                        // If Windows let us read the path and it is not the game,
                        // ignore a process that merely happens to share the name.
                        if (!string.IsNullOrEmpty(path) && !verified)
                        {
                            continue;
                        }

                        bool hasWindow = false;
                        try
                        {
                            process.Refresh();
                            hasWindow = process.MainWindowHandle != IntPtr.Zero;
                        }
                        catch (InvalidOperationException)
                        {
                            continue;
                        }
                        catch (Win32Exception)
                        {
                            // Be conservative: an unreadable window state is
                            // treated as "could still be in use".
                            hasWindow = true;
                        }

                        DateTime? startTime = null;
                        try
                        {
                            startTime = process.StartTime;
                        }
                        catch (Win32Exception)
                        {
                        }
                        catch (InvalidOperationException)
                        {
                        }

                        GameProcessInfo info = new GameProcessInfo();
                        info.Pid = process.Id;
                        info.StartTime = startTime;
                        info.HasVisibleWindow = hasWindow;
                        info.ImagePath = path;
                        info.PathVerified = verified;
                        found.Add(info);
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }
            finally
            {
                foreach (Process process in processes)
                {
                    try
                    {
                        process.Dispose();
                    }
                    catch
                    {
                    }
                }
            }

            found.Sort(delegate(GameProcessInfo left, GameProcessInfo right)
            {
                return left.Pid.CompareTo(right.Pid);
            });

            return found;
        }

        public static CleanupResult TerminateResiduals(IEnumerable<GameProcessInfo> scan)
        {
            CleanupResult result = new CleanupResult();

            foreach (GameProcessInfo info in scan)
            {
                if (info == null)
                {
                    continue;
                }

                if (info.HasVisibleWindow)
                {
                    result.Failures.Add(string.Format(
                        "PID {0} 带有可见窗口，可能仍在游戏中使用，已跳过。", info.Pid));
                    continue;
                }

                Process process = null;
                try
                {
                    process = Process.GetProcessById(info.Pid);

                    if (!string.Equals(process.ProcessName, ProcessName,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 已被其他进程复用，已跳过。", info.Pid));
                        continue;
                    }

                    if (info.StartTime.HasValue)
                    {
                        try
                        {
                            TimeSpan age = process.StartTime - info.StartTime.Value;
                            if (Math.Abs(age.TotalSeconds) > 0.02)
                            {
                                result.Failures.Add(string.Format(
                                    "PID {0} 的启动时间已变化，进程可能被复用，已跳过。",
                                    info.Pid));
                                continue;
                            }
                        }
                        catch (Win32Exception)
                        {
                        }
                    }

                    string freshPath = TryGetImagePath(info.Pid);
                    if (!string.IsNullOrEmpty(freshPath) &&
                        !IsExpectedImagePath(freshPath))
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 的路径已变化，进程可能被复用，已跳过。", info.Pid));
                        continue;
                    }

                    process.Refresh();
                    if (process.MainWindowHandle != IntPtr.Zero)
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 刚刚出现了游戏窗口，已跳过。", info.Pid));
                        continue;
                    }

                    process.Kill();

                    if (process.WaitForExit(5000))
                    {
                        result.TerminatedPids.Add(info.Pid);
                    }
                    else
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 已收到结束请求，但 5 秒内尚未退出。", info.Pid));
                    }
                }
                catch (ArgumentException)
                {
                    // It exited on its own between the scan and the action.
                    result.AlreadyExitedPids.Add(info.Pid);
                }
                catch (InvalidOperationException)
                {
                    // The process handle is no longer attached to a running process.
                    result.AlreadyExitedPids.Add(info.Pid);
                }
                catch (Win32Exception error)
                {
                    if (error.NativeErrorCode == 5)
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 拒绝访问。请关闭本工具，右键选择“以管理员身份运行”后再试。",
                            info.Pid));
                    }
                    else
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 结束失败：{1}", info.Pid, error.Message));
                    }
                }
                catch (NotSupportedException error)
                {
                    result.Failures.Add(string.Format(
                        "PID {0} 结束失败：{1}", info.Pid, error.Message));
                }
                finally
                {
                    if (process != null)
                    {
                        process.Dispose();
                    }
                }
            }

            return result;
        }
    }
}
