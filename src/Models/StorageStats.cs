using System.Collections.Generic;
using Pigsty.Helpers;

namespace Pigsty.Models
{
    public class StorageStats
    {
        public int TotalFileCount { get; set; }
        public long TotalSizeBytes { get; set; }

        public int PhotosCount { get; set; }
        public long PhotosSizeBytes { get; set; }

        public int VideosCount { get; set; }
        public long VideosSizeBytes { get; set; }

        public int AudioCount { get; set; }
        public long AudioSizeBytes { get; set; }

        public int DocumentsCount { get; set; }
        public long DocumentsSizeBytes { get; set; }

        public int ApksCount { get; set; }
        public long ApksSizeBytes { get; set; }

        public int DownloadsCount { get; set; }
        public long DownloadsSizeBytes { get; set; }

        public int ArchivesCount { get; set; }
        public long ArchivesSizeBytes { get; set; }

        public int LargeFilesCount { get; set; }
        public long LargeFilesSizeBytes { get; set; }

        public int OtherCount { get; set; }
        public long OtherSizeBytes { get; set; }

        public static StorageStats Calculate(IEnumerable<AndroidFileItem> items)
        {
            var stats = new StorageStats();
            if (items == null) return stats;

            foreach (var item in items)
            {
                if (item == null || item.IsFolder) continue;

                long sz = item.SizeBytes > 0 ? item.SizeBytes : 0;
                stats.TotalFileCount++;
                stats.TotalSizeBytes += sz;

                if (item.IsLargeFile)
                {
                    stats.LargeFilesCount++;
                    stats.LargeFilesSizeBytes += sz;
                }

                // Consistent Downloads smart-view tracking (matches Downloads category filter)
                if (item.Category == CategoryType.Downloads || FileFormatHelper.IsInDownloadsFolder(item.DirectoryPath))
                {
                    stats.DownloadsCount++;
                    stats.DownloadsSizeBytes += sz;
                }

                // Mutually exclusive primary buckets for proportional storage bar
                switch (item.Category)
                {
                    case CategoryType.Photos:
                        stats.PhotosCount++;
                        stats.PhotosSizeBytes += sz;
                        break;
                    case CategoryType.Videos:
                        stats.VideosCount++;
                        stats.VideosSizeBytes += sz;
                        break;
                    case CategoryType.Audio:
                        stats.AudioCount++;
                        stats.AudioSizeBytes += sz;
                        break;
                    case CategoryType.Documents:
                        stats.DocumentsCount++;
                        stats.DocumentsSizeBytes += sz;
                        break;
                    case CategoryType.Apks:
                        stats.ApksCount++;
                        stats.ApksSizeBytes += sz;
                        break;
                    case CategoryType.Archives:
                        stats.ArchivesCount++;
                        stats.ArchivesSizeBytes += sz;
                        break;
                    default:
                        stats.OtherCount++;
                        stats.OtherSizeBytes += sz;
                        break;
                }
            }

            return stats;
        }
    }
}
