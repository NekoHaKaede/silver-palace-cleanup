using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;

namespace SilverPalaceCleanup
{
    public sealed class ShaderCacheInfo
    {
        public ShaderCacheInfo()
        {
            DuplicateAppKeys = new List<uint>();
        }

        public string DirectoryPath { get; set; }
        public bool Exists { get; set; }
        public int TotalFileCount { get; set; }
        public long TotalBytes { get; set; }
        public int PrimaryFileCount { get; set; }
        public long PrimaryBytes { get; set; }
        public int DuplicateFileCount { get; set; }
        public long DuplicateBytes { get; set; }
        public int OtherFileCount { get; set; }
        public long OtherBytes { get; set; }
        public List<uint> DuplicateAppKeys { get; private set; }
    }

    public sealed class ShaderCacheFailure
    {
        public string FileName { get; set; }
        public long Bytes { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ShaderCacheCleanupResult
    {
        public ShaderCacheCleanupResult()
        {
            Failures = new List<ShaderCacheFailure>();
        }

        public int AttemptedFiles { get; set; }
        public int DeletedFiles { get; set; }
        public long DeletedBytes { get; set; }
        public int SkippedReparsePoints { get; set; }
        public string BlockedReason { get; set; }
        public List<ShaderCacheFailure> Failures { get; private set; }
    }

    /// <summary>
    /// NVIDIA DXCache attribution and conservative cleanup for SilverPalace.
    ///
    /// On the tested NVIDIA 610.88 driver, a DXCache .nvph filename has this
    /// shape: TTTT MMMM KKKKKKKK.nvph
    ///   TTTT     = cache type (fc52 shader cache, c54e ray-tracing state, ...)
    ///   MMMM     = driver-dependent value
    ///   KKKKKKKK = application key (8 hex digits)
    ///
    /// A controlled launch showed that SilverPalaceClient-Win64-Shipping.exe
    /// uses application key 77f0aa1f. The next keys (77f0aa20, 77f0aa21, ...)
    /// are the driver's keys for additional concurrent processes of the same
    /// executable. They are the old duplicate-instance cache groups this tool
    /// is allowed to remove. The primary key group and every unrelated key are
    /// never cleanup targets.
    /// </summary>
    public static class ShaderCacheManager
    {
        public const string CacheFileExtension = ".nvph";
        public const uint SilverPalaceAppKey = 0x77F0AA1Fu;

        // Observed duplicates are the immediately following instance keys.
        // A small bounded range avoids treating unrelated hash values as ours.
        public const uint MaxDuplicateOffset = 16;

        public static string GetDefaultCacheDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NVIDIA",
                "DXCache");
        }

        public static bool TryGetAppKey(string fileName, out uint appKey)
        {
            appKey = 0;
            string name = Path.GetFileName(fileName);
            if (!name.EndsWith(CacheFileExtension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string stem = name.Substring(0, name.Length - CacheFileExtension.Length);
            if (stem.Length != 16)
            {
                return false;
            }

            for (int index = 0; index < stem.Length; index++)
            {
                if (!Uri.IsHexDigit(stem[index]))
                {
                    return false;
                }
            }

            return uint.TryParse(
                stem.Substring(8, 8),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out appKey);
        }

        /// <summary>
        /// Returns 0 for the primary game key, 1..MaxDuplicateOffset for
        /// additional same-name instance keys, and -1 for every other key.
        /// </summary>
        public static int GetSilverPalaceKeyRole(uint appKey)
        {
            if (appKey == SilverPalaceAppKey)
            {
                return 0;
            }

            if (appKey > SilverPalaceAppKey &&
                appKey - SilverPalaceAppKey <= MaxDuplicateOffset)
            {
                return (int)(appKey - SilverPalaceAppKey);
            }

            return -1;
        }

        public static ShaderCacheInfo Scan(string directory)
        {
            string fullPath = NormalizeDirectory(directory);
            ShaderCacheInfo info = new ShaderCacheInfo();
            info.DirectoryPath = fullPath;
            info.Exists = Directory.Exists(fullPath);
            if (!info.Exists)
            {
                return info;
            }

            SortedSet<uint> duplicateKeys = new SortedSet<uint>();
            string[] paths = Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly);
            foreach (string path in paths)
            {
                if (!IsNvphFile(path))
                {
                    continue;
                }

                try
                {
                    FileInfo file = new FileInfo(path);
                    if ((file.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    long length = file.Length;
                    info.TotalFileCount++;
                    info.TotalBytes += length;

                    uint appKey;
                    if (!TryGetAppKey(file.Name, out appKey))
                    {
                        info.OtherFileCount++;
                        info.OtherBytes += length;
                        continue;
                    }

                    int role = GetSilverPalaceKeyRole(appKey);
                    if (role == 0)
                    {
                        info.PrimaryFileCount++;
                        info.PrimaryBytes += length;
                    }
                    else if (role > 0)
                    {
                        info.DuplicateFileCount++;
                        info.DuplicateBytes += length;
                        duplicateKeys.Add(appKey);
                    }
                    else
                    {
                        info.OtherFileCount++;
                        info.OtherBytes += length;
                    }
                }
                catch (FileNotFoundException)
                {
                }
                catch (DirectoryNotFoundException)
                {
                }
                catch (IOException)
                {
                    // A file may disappear while scanning. Do not guess about it.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            info.DuplicateAppKeys.AddRange(duplicateKeys);
            return info;
        }

        /// <summary>
        /// Deletes only top-level regular .nvph files whose application key is
        /// SilverPalace's primary key + 1..MaxDuplicateOffset. Refuses unless a
        /// primary-key file exists, so it cannot act on isolated hash guesses.
        /// In-use files are skipped and reported. No directory, .dat file,
        /// unrelated file or reparse point is touched.
        /// </summary>
        public static ShaderCacheCleanupResult CleanDuplicates(string directory)
        {
            string fullPath = NormalizeDirectory(directory);
            ShaderCacheCleanupResult result = new ShaderCacheCleanupResult();
            if (!Directory.Exists(fullPath))
            {
                return result;
            }

            ShaderCacheInfo before = Scan(fullPath);
            if (before.PrimaryFileCount == 0)
            {
                result.BlockedReason = "未找到主应用键 77f0aa1f，无法确认重复组的归属，未删除任何文件。";
                return result;
            }

            string[] paths = Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly);
            foreach (string path in paths)
            {
                if (!IsNvphFile(path))
                {
                    continue;
                }

                uint appKey;
                if (!TryGetAppKey(path, out appKey) || GetSilverPalaceKeyRole(appKey) <= 0)
                {
                    // Primary key group and every unrelated application key are
                    // outside the cleanup scope.
                    continue;
                }

                FileAttributes attributes;
                try
                {
                    attributes = File.GetAttributes(path);
                }
                catch (FileNotFoundException)
                {
                    continue;
                }
                catch (DirectoryNotFoundException)
                {
                    continue;
                }
                catch (IOException)
                {
                    attributes = FileAttributes.Normal;
                }
                catch (UnauthorizedAccessException)
                {
                    attributes = FileAttributes.Normal;
                }

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    continue;
                }

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    result.SkippedReparsePoints++;
                    continue;
                }

                long length = 0;
                try
                {
                    length = new FileInfo(path).Length;
                }
                catch (FileNotFoundException)
                {
                    continue;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }

                result.AttemptedFiles++;
                try
                {
                    File.Delete(path);
                    if (File.Exists(path))
                    {
                        throw new IOException("系统仍报告该文件存在。");
                    }

                    result.DeletedFiles++;
                    result.DeletedBytes += length;
                }
                catch (UnauthorizedAccessException)
                {
                    AddFailure(result, path, length, "拒绝访问");
                }
                catch (IOException error)
                {
                    AddFailure(result, path, length, DescribeIoError(error));
                }
                catch (SecurityException)
                {
                    AddFailure(result, path, length, "安全权限不足");
                }
                catch (NotSupportedException error)
                {
                    AddFailure(result, path, length, error.Message);
                }
            }

            return result;
        }

        public static string FormatBytes(long bytes)
        {
            const double Kibi = 1024.0;
            if (bytes >= (long)(1024 * 1024 * 1024))
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F2} GB", bytes / (Kibi * Kibi * Kibi));
            }

            if (bytes >= 1024 * 1024)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F1} MB", bytes / (Kibi * Kibi));
            }

            if (bytes >= 1024)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F1} KB", bytes / Kibi);
            }

            return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        }

        private static bool IsNvphFile(string path)
        {
            return string.Equals(
                Path.GetExtension(path),
                CacheFileExtension,
                StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("未指定着色器缓存目录。", "directory");
            }

            return Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static string DescribeIoError(IOException error)
        {
            int code = error.HResult & 0xFFFF;
            if (code == 32 || code == 33)
            {
                return "正被其他程序使用";
            }

            if (code == 5)
            {
                return "拒绝访问";
            }

            return error.Message;
        }

        private static void AddFailure(
            ShaderCacheCleanupResult result, string path, long length, string reason)
        {
            ShaderCacheFailure failure = new ShaderCacheFailure();
            failure.FileName = Path.GetFileName(path);
            failure.Bytes = length;
            failure.Reason = reason;
            result.Failures.Add(failure);
        }
    }
}
