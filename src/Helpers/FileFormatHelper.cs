using System;
using System.Collections.Generic;
using System.IO;
using Pigsty.Models;

namespace Pigsty.Helpers
{
    public static class FileFormatHelper
    {
        private static readonly HashSet<string> PhotoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif", ".gif", ".bmp", ".dng", ".cr2", ".nef", ".arw", ".svg", ".raw", ".ico", ".tiff", ".tif"
        };

        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mkv", ".mov", ".3gp", ".webm", ".avi", ".flv", ".wmv", ".m4v", ".ts", ".mpg", ".mpeg", ".vob"
        };

        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".m4a", ".wav", ".flac", ".aac", ".ogg", ".opus", ".wma", ".mid", ".midi", ".amr", ".m4b", ".alac", ".aif", ".aiff"
        };

        private static readonly HashSet<string> DocumentExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".docx", ".doc", ".xlsx", ".xls", ".pptx", ".ppt", ".txt", ".epub", ".mobi", ".csv", ".rtf", ".odt", ".ods", ".odp", ".tsv", ".json", ".xml", ".html", ".htm", ".md", ".log"
        };

        private static readonly HashSet<string> ApkExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".apk", ".xapk", ".apks", ".aab", ".jar"
        };

        private static readonly HashSet<string> ArchiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".tgz", ".7zip"
        };

        public const long LargeFileThresholdBytes = 50L * 1024L * 1024L; // 50 MB

        public static bool IsInDownloadsFolder(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;

            string normalized = folderPath.Replace('/', '\\');
            string[] segments = normalized.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string seg in segments)
            {
                if (string.Equals(seg, "Download", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(seg, "Downloads", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static CategoryType DetermineCategory(string fileName, string folderPath)
        {
            string ext = "";
            if (!string.IsNullOrEmpty(fileName))
            {
                int idx = fileName.LastIndexOf('.');
                if (idx >= 0 && idx < fileName.Length - 1)
                {
                    ext = fileName.Substring(idx);
                }
            }

            if (ApkExtensions.Contains(ext)) return CategoryType.Apks;
            if (PhotoExtensions.Contains(ext)) return CategoryType.Photos;
            if (VideoExtensions.Contains(ext)) return CategoryType.Videos;
            if (AudioExtensions.Contains(ext)) return CategoryType.Audio;
            if (ArchiveExtensions.Contains(ext)) return CategoryType.Archives;
            if (DocumentExtensions.Contains(ext)) return CategoryType.Documents;
            if (IsInDownloadsFolder(folderPath)) return CategoryType.Downloads;

            return CategoryType.AllFiles;
        }

        public static string GetIconKeyForExtension(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return "IconFile";

            if (PhotoExtensions.Contains(ext)) return "IconPhoto";
            if (VideoExtensions.Contains(ext)) return "IconVideo";
            if (AudioExtensions.Contains(ext)) return "IconAudio";
            if (DocumentExtensions.Contains(ext)) return "IconDoc";
            if (ApkExtensions.Contains(ext)) return "IconApk";
            if (ArchiveExtensions.Contains(ext)) return "IconArchive";

            return "IconFile";
        }

        public static string GetBrushKeyForCategory(CategoryType category)
        {
            switch (category)
            {
                case CategoryType.Photos: return "PhotosBrush";
                case CategoryType.Videos: return "VideosBrush";
                case CategoryType.Audio: return "AudioBrush";
                case CategoryType.Documents: return "DocsBrush";
                case CategoryType.Apks: return "ApksBrush";
                case CategoryType.Downloads: return "DownloadsBrush";
                case CategoryType.Archives: return "ArchivesBrush";
                case CategoryType.LargeFiles: return "DangerBrush";
                default: return "TextMutedBrush";
            }
        }
    }
}
