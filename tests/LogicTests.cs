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
        string noPrimaryCache = Path.Combine(baseDir, "cache-no-primary-fixture");
        if (Directory.Exists(cache))
        {
            Directory.Delete(cache, true);
        }
        if (Directory.Exists(noPrimaryCache))
        {
            Directory.Delete(noPrimaryCache, true);
        }

        Directory.CreateDirectory(cache);
        string primaryA = Path.Combine(cache, "fc52a93b77f0aa1f.nvph");
        string primaryB = Path.Combine(cache, "0002a93b77f0aa1f.nvph");
        string lockedFile = Path.Combine(cache, "fc52a93b77f0aa20.nvph");
        string emptyFile = Path.Combine(cache, "0002a93b77f0aa20.nvph");
        string duplicateThird = Path.Combine(cache, "c1f8a93b77f0aa21.nvph");
        string otherApp = Path.Combine(cache, "fc52a93b7c539175.nvph");
        string outOfRange = Path.Combine(cache, "fc52a93b77f0aa30.nvph");
        string unrecognized = Path.Combine(cache, "odd-name.nvph");
        string keepDat = Path.Combine(cache, "keep.dat");
        string unrelated = Path.Combine(cache, "unrelated.txt");
        string nestedDir = Path.Combine(cache, "nested");
        string nestedFile = Path.Combine(nestedDir, "fc52a93b77f0aa20.nvph");

        try
        {
            uint appKey;
            Check(ShaderCacheManager.TryGetAppKey("fc52a93b77f0aa1f.nvph", out appKey)
                && appKey == 0x77F0AA1Fu, "cache filename decoding reads the trailing application key");
            Check(ShaderCacheManager.GetSilverPalaceKeyRole(0x77F0AA1Fu) == 0,
                "primary app key is recognized as SilverPalace main cache");
            Check(ShaderCacheManager.GetSilverPalaceKeyRole(0x77F0AA20u) == 1
                && ShaderCacheManager.GetSilverPalaceKeyRole(0x77F0AA21u) == 2,
                "next app keys are recognized as extra same-executable instance groups");
            Check(ShaderCacheManager.GetSilverPalaceKeyRole(0x77F0AA30u) == -1,
                "application keys beyond the bounded duplicate range are left alone");
            Check(ShaderCacheManager.GetSilverPalaceKeyRole(0x7C539175u) == -1,
                "another application key is never classified as SilverPalace");
            Check(!ShaderCacheManager.TryGetAppKey("odd-name.nvph", out appKey)
                && !ShaderCacheManager.TryGetAppKey("fc52a93b77f0aa1g.nvph", out appKey),
                "unrecognized cache filenames are rejected");

            File.WriteAllBytes(primaryA, new byte[1200]);
            File.WriteAllBytes(primaryB, new byte[300]);
            File.WriteAllBytes(lockedFile, new byte[3400]);
            File.WriteAllBytes(emptyFile, new byte[0]);
            File.WriteAllBytes(duplicateThird, new byte[1000]);
            File.WriteAllBytes(otherApp, new byte[900]);
            File.WriteAllBytes(outOfRange, new byte[222]);
            File.WriteAllBytes(unrecognized, new byte[100]);
            File.WriteAllBytes(keepDat, new byte[50]);
            File.WriteAllBytes(unrelated, new byte[77]);
            Directory.CreateDirectory(nestedDir);
            File.WriteAllBytes(nestedFile, new byte[900]);

            ShaderCacheInfo scan = ShaderCacheManager.Scan(cache);
            Check(scan.Exists, "cache scan finds the fixture directory");
            Check(scan.TotalFileCount == 8 && scan.TotalBytes == 7122,
                "cache scan counts top-level .nvph files and their total size only");
            Check(scan.PrimaryFileCount == 2 && scan.PrimaryBytes == 1500,
                "cache scan isolates the primary SilverPalace key group");
            Check(scan.DuplicateFileCount == 3 && scan.DuplicateBytes == 4400,
                "cache scan isolates only SilverPalace duplicate-instance key groups");
            Check(scan.OtherFileCount == 3 && scan.OtherBytes == 1222,
                "cache scan leaves other applications, out-of-range keys and unknown names untouched");
            Check(scan.DuplicateAppKeys.Count == 2
                && scan.DuplicateAppKeys[0] == 0x77F0AA20u
                && scan.DuplicateAppKeys[1] == 0x77F0AA21u,
                "cache scan reports the duplicate application keys");

            ShaderCacheCleanupResult partial;
            using (FileStream hold = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                ShaderCacheInfo withLocked = ShaderCacheManager.Scan(cache);
                Check(withLocked.DuplicateFileCount == 3 && withLocked.DuplicateBytes == 4400,
                    "cache scan still lists a locked .nvph file");

                partial = ShaderCacheManager.CleanDuplicates(cache);
            }

            Check(partial.AttemptedFiles == 3, "duplicate cleanup attempts only the three duplicate-key files");
            Check(partial.DeletedFiles == 2, "duplicate cleanup deletes unlocked duplicate files, including zero-byte files");
            Check(partial.DeletedBytes == 1000, "duplicate cleanup reports bytes actually deleted");
            Check(partial.Failures.Count == 1 && partial.Failures[0].FileName == "fc52a93b77f0aa20.nvph",
                "duplicate cleanup reports the locked duplicate and does not fail silently");
            Check(partial.Failures.Count == 1 && partial.Failures[0].Reason.IndexOf("使用") >= 0,
                "duplicate cleanup identifies the lock reason in plain Chinese");
            Check(File.Exists(primaryA) && File.Exists(primaryB),
                "duplicate cleanup never deletes the SilverPalace primary key group");
            Check(File.Exists(otherApp) && File.Exists(outOfRange) && File.Exists(unrecognized),
                "duplicate cleanup never deletes other applications or unrecognized files");
            Check(File.Exists(keepDat) && File.Exists(unrelated) && File.Exists(nestedFile),
                "duplicate cleanup preserves .dat, unrelated files and nested files");

            ShaderCacheInfo remaining = ShaderCacheManager.Scan(cache);
            Check(remaining.PrimaryFileCount == 2 && remaining.PrimaryBytes == 1500
                && remaining.DuplicateFileCount == 1 && remaining.DuplicateBytes == 3400
                && remaining.OtherFileCount == 3 && remaining.OtherBytes == 1222,
                "cache scan reports only the locked duplicate as remaining after partial cleanup");
            Check(File.Exists(lockedFile), "the locked .nvph file still exists after skipped deletion");

            ShaderCacheCleanupResult second = ShaderCacheManager.CleanDuplicates(cache);
            Check(second.DeletedFiles == 1 && second.Failures.Count == 0 && second.DeletedBytes == 3400,
                "retry after the lock is released deletes the remaining duplicate file");
            ShaderCacheInfo final = ShaderCacheManager.Scan(cache);
            Check(final.DuplicateFileCount == 0 && final.DuplicateBytes == 0 && final.DuplicateAppKeys.Count == 0,
                "no SilverPalace duplicate-key files remain after final cleanup");
            Check(final.PrimaryFileCount == 2 && final.PrimaryBytes == 1500,
                "the SilverPalace primary cache group is intact after cleanup");
            Check(final.OtherFileCount == 3 && final.OtherBytes == 1222
                && File.Exists(primaryA) && File.Exists(primaryB) && File.Exists(otherApp)
                && File.Exists(outOfRange) && File.Exists(unrecognized)
                && File.Exists(keepDat) && File.Exists(unrelated) && File.Exists(nestedFile),
                "final cleanup leaves primary, other applications, .dat, nested and unrelated files intact");

            string missing = Path.Combine(baseDir, "cache-does-not-exist");
            if (Directory.Exists(missing))
            {
                Directory.Delete(missing, true);
            }
            ShaderCacheInfo none = ShaderCacheManager.Scan(missing);
            Check(!none.Exists && none.TotalFileCount == 0 && none.TotalBytes == 0,
                "missing cache directory scans as empty without creating it");
            Check(!Directory.Exists(missing), "cache scan does not create a missing directory");

            Directory.CreateDirectory(noPrimaryCache);
            string orphanDuplicate = Path.Combine(noPrimaryCache, "fc52a93b77f0aa20.nvph");
            File.WriteAllBytes(orphanDuplicate, new byte[500]);
            ShaderCacheInfo orphanScan = ShaderCacheManager.Scan(noPrimaryCache);
            Check(orphanScan.PrimaryFileCount == 0 && orphanScan.DuplicateFileCount == 1,
                "an isolated higher-key group is not treated as confirmed SilverPalace data");
            ShaderCacheCleanupResult blocked = ShaderCacheManager.CleanDuplicates(noPrimaryCache);
            Check(blocked.DeletedFiles == 0 && blocked.AttemptedFiles == 0
                && !string.IsNullOrEmpty(blocked.BlockedReason) && File.Exists(orphanDuplicate),
                "cleanup refuses isolated higher-key files when the primary key group is absent");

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
            if (Directory.Exists(noPrimaryCache))
            {
                Directory.Delete(noPrimaryCache, true);
            }
        }
    }

    private static void RunMonitorMetadataTests(string baseDir)
    {
        int pid;
        string valid =
            "{\r\n  \"game_pid\": 17196,\r\n  \"shutdown\": true,\r\n" +
            "  \"appName\": \"com.happyelements.silverpalace.pc\",\r\n" +
            "  \"version\": \"1.0.0.0\"\r\n}";
        Check(GameProcessManager.TryParseMonitorMetadata(valid, out pid) && pid == 17196,
            "launcher monitor metadata yields the recorded game PID");
        Check(!GameProcessManager.TryParseMonitorMetadata(
            "{\"game_pid\": 17196, \"appName\": \"unrelated.application\"}", out pid),
            "monitor metadata from another application is rejected");
        Check(!GameProcessManager.TryParseMonitorMetadata(
            "{\"game_pid\": 0, \"appName\": \"com.happyelements.silverpalace.pc\"}", out pid),
            "monitor metadata with an invalid PID is rejected");
        Check(!GameProcessManager.TryParseMonitorMetadata(
            "{\"shutdown\": true, \"appName\": \"com.happyelements.silverpalace.pc\"}", out pid),
            "monitor metadata without a PID is rejected");

        string launcher = Path.Combine(baseDir, "launcher-fixture");
        string oldVersion = Path.Combine(launcher, "1.2.7.1000");
        string newVersion = Path.Combine(launcher, "1.2.8.2416");
        try
        {
            Directory.CreateDirectory(oldVersion);
            Directory.CreateDirectory(newVersion);
            string oldMeta = Path.Combine(oldVersion, "hesdk_monitor_meta.json");
            string newMeta = Path.Combine(newVersion, "hesdk_monitor_meta.json");
            File.WriteAllText(oldMeta, valid.Replace("17196", "11111"));
            File.WriteAllText(newMeta, valid.Replace("17196", "22222"));
            File.SetLastWriteTimeUtc(oldMeta, new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(newMeta, new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc));
            int hinted;
            Check(GameProcessManager.TryGetHintedGamePid(launcher, out hinted) && hinted == 22222,
                "launcher metadata hint chooses the newest launcher version");

            File.Delete(newMeta);
            Check(GameProcessManager.TryGetHintedGamePid(launcher, out hinted) && hinted == 11111,
                "launcher metadata hint falls back to the next valid version");
            Directory.Delete(newVersion, true);
            Directory.Delete(oldVersion, true);
            Check(!GameProcessManager.TryGetHintedGamePid(launcher, out hinted),
                "launcher directory without metadata does not produce a PID hint");
        }
        finally
        {
            if (Directory.Exists(launcher))
            {
                Directory.Delete(launcher, true);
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
        RunMonitorMetadataTests(baseDir);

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
