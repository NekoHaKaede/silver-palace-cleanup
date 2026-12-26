using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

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

        private delegate bool EnumWindowsProc(IntPtr windowHandle, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeFileTime
        {
            public uint Low;
            public uint High;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(
            uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageNameW(
            IntPtr processHandle, uint flags, StringBuilder exeName, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(
            IntPtr processHandle,
            out NativeFileTime creationTime,
            out NativeFileTime exitTime,
            out NativeFileTime kernelTime,
            out NativeFileTime userTime);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr windowHandle);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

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

        public static bool TryParseMonitorMetadata(string json, out int gamePid)
        {
            gamePid = 0;
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            // Only accept metadata that identifies the SilverPalace SDK app.
            if (json.IndexOf("com.happyelements.silverpalace.pc", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            Match match = Regex.Match(json, "\"game_pid\"\\s*:\\s*\"?(\\d+)\"?", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return false;
            }

            int parsed;
            if (!int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed)
                || parsed <= 0)
            {
                return false;
            }

            gamePid = parsed;
            return true;
        }

        public static bool TryGetHintedGamePid(string launcherRoot, out int gamePid)
        {
            gamePid = 0;
            if (string.IsNullOrEmpty(launcherRoot) || !Directory.Exists(launcherRoot))
            {
                return false;
            }

            List<KeyValuePair<DateTime, string>> candidates = new List<KeyValuePair<DateTime, string>>();
            try
            {
                string direct = Path.Combine(launcherRoot, "hesdk_monitor_meta.json");
                if (File.Exists(direct))
                {
                    candidates.Add(new KeyValuePair<DateTime, string>(
                        File.GetLastWriteTimeUtc(direct), direct));
                }

                foreach (string directory in Directory.GetDirectories(launcherRoot))
                {
                    string metadata = Path.Combine(directory, "hesdk_monitor_meta.json");
                    if (File.Exists(metadata))
                    {
                        candidates.Add(new KeyValuePair<DateTime, string>(
                            File.GetLastWriteTimeUtc(metadata), metadata));
                    }
                }
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            candidates.Sort(delegate(KeyValuePair<DateTime, string> left, KeyValuePair<DateTime, string> right)
            {
                return right.Key.CompareTo(left.Key);
            });

            foreach (KeyValuePair<DateTime, string> candidate in candidates)
            {
                try
                {
                    int parsed;
                    if (TryParseMonitorMetadata(File.ReadAllText(candidate.Value), out parsed))
                    {
                        gamePid = parsed;
                        return true;
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return false;
        }

        public static List<GameProcessInfo> Scan()
        {
            List<GameProcessInfo> found = new List<GameProcessInfo>();
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(ProcessName);
            }
            catch (InvalidOperationException)
            {
                processes = new Process[0];
            }
            catch (Win32Exception)
            {
                processes = new Process[0];
            }
            catch (NotSupportedException)
            {
                processes = new Process[0];
            }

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

            AddMonitorMetadataCandidates(found);

            found.Sort(delegate(GameProcessInfo left, GameProcessInfo right)
            {
                return left.Pid.CompareTo(right.Pid);
            });

            return found;
        }

        private static void AddMonitorMetadataCandidates(List<GameProcessInfo> found)
        {
            // A process launched with Low integrity (for example by a chat
            // file card) can receive an empty Process.GetProcessesByName list
            // even though the game process still exists. The game's own
            // launcher metadata records the PID. Verify that PID independently
            // using native APIs before believing it.
            List<string> roots = FindLauncherInstallRoots();
            foreach (string root in roots)
            {
                int hintedPid;
                if (!TryGetHintedGamePid(root, out hintedPid))
                {
                    continue;
                }

                bool alreadyFound = false;
                foreach (GameProcessInfo existing in found)
                {
                    if (existing.Pid == hintedPid)
                    {
                        alreadyFound = true;
                        break;
                    }
                }
                if (alreadyFound)
                {
                    continue;
                }

                string imagePath = TryGetImagePath(hintedPid);
                if (!IsExpectedImagePath(imagePath))
                {
                    // Dead PID, reused PID, or an executable somewhere else:
                    // never trust the metadata PID on its own.
                    continue;
                }

                bool windowQueryOk;
                bool hasWindow = HasVisibleWindowForPid(hintedPid, out windowQueryOk);
                if (!windowQueryOk)
                {
                    hasWindow = true;
                }

                DateTime? startTime;
                TryGetProcessCreationTime(hintedPid, out startTime);

                GameProcessInfo info = new GameProcessInfo();
                info.Pid = hintedPid;
                info.StartTime = startTime;
                info.HasVisibleWindow = hasWindow;
                info.ImagePath = imagePath;
                info.PathVerified = true;
                found.Add(info);
            }
        }

        private static List<string> FindLauncherInstallRoots()
        {
            List<string> roots = new List<string>();
            string registryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SilverPalaceLauncherCN";
            foreach (RegistryKey hive in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (RegistryKey key = hive.OpenSubKey(registryPath))
                    {
                        if (key != null)
                        {
                            string location = key.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(location)
                                && Directory.Exists(location)
                                && !roots.Contains(location))
                            {
                                roots.Add(location);
                            }
                        }
                    }
                }
                catch (System.Security.SecurityException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            // Registry is the primary source. As a fallback, an official
            // launcher on a fixed drive normally sits in this named root.
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                    {
                        continue;
                    }
                    string candidate = Path.Combine(drive.RootDirectory.FullName, "SilverPalaceLauncherCN");
                    if (Directory.Exists(candidate) && !roots.Contains(candidate))
                    {
                        roots.Add(candidate);
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return roots;
        }

        public static bool HasVisibleWindowForPid(int pid, out bool querySucceeded)
        {
            bool found = false;
            bool ok = EnumWindows(delegate(IntPtr windowHandle, IntPtr lParam)
            {
                uint windowPid;
                GetWindowThreadProcessId(windowHandle, out windowPid);
                if (windowPid == (uint)pid && IsWindowVisible(windowHandle))
                {
                    found = true;
                    return false;
                }

                return true;
            }, IntPtr.Zero);

            querySucceeded = ok;
            return found;
        }

        private static bool TryGetProcessCreationTime(int pid, out DateTime? startTime)
        {
            startTime = null;
            IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (handle == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                NativeFileTime creation;
                NativeFileTime exit;
                NativeFileTime kernel;
                NativeFileTime user;
                if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user))
                {
                    return false;
                }

                long fileTime = ((long)creation.High << 32) | creation.Low;
                try
                {
                    startTime = DateTime.FromFileTime(fileTime);
                    return true;
                }
                catch (ArgumentOutOfRangeException)
                {
                    return false;
                }
            }
            finally
            {
                CloseHandle(handle);
            }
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

                    bool windowQueryOk;
                    bool hasVisibleWindow = HasVisibleWindowForPid(info.Pid, out windowQueryOk);
                    if (!windowQueryOk)
                    {
                        result.Failures.Add(string.Format(
                            "PID {0} 的窗口状态无法确认，已跳过。", info.Pid));
                        continue;
                    }

                    if (hasVisibleWindow)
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
