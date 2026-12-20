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
