using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;

namespace SilverPalaceCleanup
{
    public sealed class ShaderCacheInfo
    {
        public string DirectoryPath { get; set; }
        public bool Exists { get; set; }
        public int FileCount { get; set; }
        public long TotalBytes { get; set; }
        public DateTime? NewestWriteTime { get; set; }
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
        public List<ShaderCacheFailure> Failures { get; private set; }
    }

    /// <summary>
    /// Handles the global NVIDIA DirectX shader cache (DXCache).
    ///
    /// The .nvph files are a machine-wide, hash-named cache shared by DirectX
    /// applications. This code deliberately does not guess which game owns a
    /// cache file. It removes only top-level regular .nvph files and never
    /// follows a symbolic link or deletes a directory.
    /// </summary>
    public static class ShaderCacheManager
    {
        public const string CacheFileExtension = ".nvph";

        public static string GetDefaultCacheDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NVIDIA",
                "DXCache");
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
                    DateTime modified = file.LastWriteTime;
                    info.FileCount++;
                    info.TotalBytes += length;
                    if (!info.NewestWriteTime.HasValue || modified > info.NewestWriteTime.Value)
                    {
                        info.NewestWriteTime = modified;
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
                    // A file could disappear between enumeration and metadata
                    // reading. A locked file still contributes its directory
                    // entry metadata; if it cannot, omit only that entry.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return info;
        }

        public static ShaderCacheCleanupResult Clean(string directory)
        {
            string fullPath = NormalizeDirectory(directory);
            ShaderCacheCleanupResult result = new ShaderCacheCleanupResult();
            if (!Directory.Exists(fullPath))
            {
                return result;
            }

            string[] paths = Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly);
            foreach (string path in paths)
            {
                if (!IsNvphFile(path))
                {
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

                // Never delete a symbolic link itself or its target. Cache
                // entries are ordinary files; anything else is left alone.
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
