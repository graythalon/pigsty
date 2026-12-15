using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pigsty.Models;

namespace Pigsty.Services
{
    public class TransferResult
    {
        public int SucceededCount { get; set; }
        public int FailedCount { get; set; }
        public long TotalBytes { get; set; }
        public bool Cancelled { get; set; }
    }

    public interface IMtpDeviceService : IDisposable
    {
        Task<List<AndroidDevice>> DetectDevicesAsync();
        Task<List<AndroidFileItem>> ScanFilesAsync(AndroidDevice device, Action<string, int> progressCallback, Func<bool> isCancelled = null);
        Task<TransferResult> ExportFilesAsync(List<AndroidFileItem> files, string destinationFolder, Action<int, int, string> progressCallback, Func<bool> isCancelled = null);
        Task<TransferResult> ImportFilesAsync(AndroidDevice device, List<string> sourceFilePaths, string targetFolderName, Action<int, int, string> progressCallback, Func<bool> isCancelled = null);
        Task<TransferResult> DeleteFilesAsync(List<AndroidFileItem> files, Action<int, int, string> progressCallback, Func<bool> isCancelled = null);
    }
}
