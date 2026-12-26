using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using SilverPalaceCleanup;

internal static class LogicTests
{
    private static int failures;

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            Console.WriteLine("PASS: " + name);
        }
        else
        {
            failures++;
            Console.WriteLine("FAIL: " + name);
        }
    }

    private static void RunShaderCacheTests(string baseDir)
    {
        string cache = Path.Combine(baseDir, "cache-fixture");
        if (Directory.Exists(cache))
        {
            Directory.Delete(cache, true);
        }

        Directory.CreateDirectory(cache);
        string lockedFile = Path.Combine(cache, "locked.NVPH");
        string emptyFile = Path.Combine(cache, "empty.nvph");
        string keepDat = Path.Combine(cache, "keep.dat");
        string unrelated = Path.Combine(cache, "unrelated.txt");
        string nestedDir = Path.Combine(cache, "nested");
        string nestedFile = Path.Combine(nestedDir, "do-not-delete.nvph");

        try
        {
            File.WriteAllBytes(Path.Combine(cache, "a.nvph"), new byte[1200]);
            File.WriteAllBytes(lockedFile, new byte[3400]);
            File.WriteAllBytes(emptyFile, new byte[0]);
            File.WriteAllBytes(keepDat, new byte[50]);
            File.WriteAllBytes(unrelated, new byte[77]);
            Directory.CreateDirectory(nestedDir);
            File.WriteAllBytes(nestedFile, new byte[900]);

            ShaderCacheInfo scan = ShaderCacheManager.Scan(cache);
            Check(scan.Exists, "cache scan finds the fixture directory");
            Check(scan.FileCount == 3, "cache scan counts only top-level .nvph files, case-insensitively");
            Check(scan.TotalBytes == 4600, "cache scan sums .nvph sizes");
            Check(scan.NewestWriteTime.HasValue, "cache scan records the newest write time");

            ShaderCacheCleanupResult partial;
            using (FileStream hold = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                ShaderCacheInfo withLocked = ShaderCacheManager.Scan(cache);
                Check(withLocked.FileCount == 3 && withLocked.TotalBytes == 4600,
                    "cache scan still lists a locked .nvph file");

                partial = ShaderCacheManager.Clean(cache);
            }

            Check(partial.AttemptedFiles == 3, "cache cleanup attempts every top-level .nvph file");
            Check(partial.DeletedFiles == 2, "cache cleanup deletes unlocked .nvph files, including zero-byte files");
            Check(partial.DeletedBytes == 1200, "cache cleanup reports bytes actually deleted");
            Check(partial.Failures.Count == 1 && partial.Failures[0].FileName == "locked.NVPH",
                "cache cleanup reports the locked file and does not fail silently");
            Check(partial.Failures.Count == 1 && partial.Failures[0].Reason.IndexOf("使用") >= 0,
                "cache cleanup identifies the lock reason in plain Chinese");
            Check(File.Exists(keepDat) && File.Exists(unrelated),
                "cache cleanup preserves .dat and unrelated files");
            Check(File.Exists(nestedFile), "cache cleanup does not recurse into subdirectories");

            ShaderCacheInfo remaining = ShaderCacheManager.Scan(cache);
            Check(remaining.FileCount == 1 && remaining.TotalBytes == 3400,
                "cache scan reports only the locked file after partial cleanup");
            Check(File.Exists(lockedFile), "the locked .nvph file still exists after skipped deletion");

            ShaderCacheCleanupResult second = ShaderCacheManager.Clean(cache);
            Check(second.DeletedFiles == 1 && second.Failures.Count == 0 && second.DeletedBytes == 3400,
                "retry after the lock is released deletes the remaining .nvph file");
            Check(ShaderCacheManager.Scan(cache).FileCount == 0,
                "no top-level .nvph files remain after final cleanup");
            Check(File.Exists(keepDat) && File.Exists(unrelated) && File.Exists(nestedFile),
                "protected files remain after final cleanup");

            string missing = Path.Combine(baseDir, "cache-does-not-exist");
            if (Directory.Exists(missing))
            {
                Directory.Delete(missing, true);
            }
            ShaderCacheInfo none = ShaderCacheManager.Scan(missing);
            Check(!none.Exists && none.FileCount == 0 && none.TotalBytes == 0,
                "missing cache directory scans as empty without creating it");
            Check(!Directory.Exists(missing), "cache scan does not create a missing directory");

            string defaultCache = ShaderCacheManager.GetDefaultCacheDirectory();
            Check(defaultCache.EndsWith(@"\NVIDIA\DXCache", StringComparison.OrdinalIgnoreCase),
                "default cache path is the NVIDIA DXCache under LOCALAPPDATA");
            Check(ShaderCacheManager.FormatBytes(1073741824L) == "1.00 GB"
                && ShaderCacheManager.FormatBytes(1536L) == "1.5 KB"
                && ShaderCacheManager.FormatBytes(12L) == "12 B",
                "byte formatter handles GB, KB, and small values");
        }
        finally
        {
            if (Directory.Exists(cache))
            {
                Directory.Delete(cache, true);
            }
        }
    }

    private static int Main()
    {
        Check(GameProcessManager.IsExpectedImagePath(
            @"D:\Games\Silver Palace\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe"),
            "accepts the actual game path");
        Check(GameProcessManager.IsExpectedImagePath(
            @"X:\Games\Silver Palace\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe"),
            "accepts another drive / launcher folder with the same game layout");
        Check(!GameProcessManager.IsExpectedImagePath(
            @"D:\Games\Silver Palace\launcher\SilverPalaceLauncherCN.exe"),
            "rejects the launcher executable");
        Check(!GameProcessManager.IsExpectedImagePath(
            @"C:\Temp\SilverPalaceClient-Win64-Shipping.exe"),
            "rejects a same-named executable outside the game path");
        Check(!GameProcessManager.IsExpectedImagePath(null),
            "handles a missing path");

        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        RunShaderCacheTests(baseDir);

        string fixture = Path.GetFullPath(Path.Combine(baseDir,
            @"fixture\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe"));
        string wrongFixture = Path.GetFullPath(Path.Combine(baseDir,
            @"wrong\SilverPalaceClient-Win64-Shipping.exe"));
        string sleeper = Path.GetFullPath(Path.Combine(baseDir, "SleepFixture.exe"));

        Directory.CreateDirectory(Path.GetDirectoryName(fixture));
        Directory.CreateDirectory(Path.GetDirectoryName(wrongFixture));
        File.Copy(sleeper, fixture, true);
        File.Copy(sleeper, wrongFixture, true);

        Process expected = Process.Start(fixture);
        Process wrong = Process.Start(wrongFixture);
        try
        {
            Thread.Sleep(500);
            List<GameProcessInfo> scan = GameProcessManager.Scan();
            GameProcessInfo found = scan.Find(delegate(GameProcessInfo item)
            {
                return item.Pid == expected.Id;
            });

            Check(found != null, "scan finds a process at the expected game path");
            Check(found != null && found.PathVerified, "marks the game path as verified");
            Check(found != null && !found.HasVisibleWindow, "detects that the fixture has no window");
            Check(found != null && found.StartTime.HasValue, "captures the process start time");
            Check(scan.TrueForAll(delegate(GameProcessInfo item) { return item.Pid != wrong.Id; }),
                "ignores a same-named executable at another path");

            if (found != null)
            {
                GameProcessInfo guarded = new GameProcessInfo();
                guarded.Pid = found.Pid;
                guarded.StartTime = found.StartTime;
                guarded.HasVisibleWindow = true;
                guarded.ImagePath = found.ImagePath;
                guarded.PathVerified = found.PathVerified;

                CleanupResult refused = GameProcessManager.TerminateResiduals(
                    new List<GameProcessInfo>(new GameProcessInfo[] { guarded }));
                Check(refused.TerminatedPids.Count == 0 && refused.Failures.Count == 1,
                    "refuses to terminate a process marked as having a visible window");
                Check(!expected.HasExited, "the guarded fixture is still running");

                CleanupResult cleaned = GameProcessManager.TerminateResiduals(
                    new List<GameProcessInfo>(new GameProcessInfo[] { found }));
                Check(cleaned.TerminatedPids.Count == 1 && cleaned.TerminatedPids[0] == expected.Id,
                    "terminates a confirmed no-window residual process");
                Check(cleaned.Failures.Count == 0, "reports no failures for the cleanup");
                Check(expected.HasExited, "the residual fixture has exited");
                expected.WaitForExit(1000);

                List<GameProcessInfo> after = GameProcessManager.Scan();
                Check(after.TrueForAll(delegate(GameProcessInfo item) { return item.Pid != expected.Id; }),
                    "a finished process is no longer reported by the scan");
            }
        }
        finally
        {
            foreach (Process p in new Process[] { expected, wrong })
            {
                try
                {
                    if (p != null && !p.HasExited)
                    {
                        p.Kill();
                        p.WaitForExit(2000);
                    }
                }
                catch
                {
                }

                if (p != null)
                {
                    p.Dispose();
                }
            }

            try { File.Delete(fixture); } catch { }
            try { File.Delete(wrongFixture); } catch { }
        }

        Console.WriteLine(failures == 0 ? "ALL TESTS PASSED" : failures + " TEST(S) FAILED");
        return failures == 0 ? 0 : 1;
    }
}
