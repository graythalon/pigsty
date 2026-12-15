using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Pigsty.Helpers;
using Pigsty.Models;

namespace Pigsty.Services
{
    public class ShellMtpDeviceService : IMtpDeviceService
    {
        private static readonly HashSet<string> SkipFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".thumbnails", ".cache", "cache", ".trash", ".trashed", ".SystemConfig", "LOST.DIR"
        };

        private static readonly string[] ExcludedVirtualClsidFragments = new string[]
        {
            "{B4BFCC3A-", // Desktop
            "{A8CDFF1C-", // Documents
            "{374DE290-", // Downloads
            "{1CF1260C-", // Music
            "{3ADD1653-", // Pictures
            "{A0953C92-", // Videos
            "{0DB7E03F-", // 3D Objects
            "{B2B4A4D1-", // Linux / WSL
            "{018D5C66-", // OneDrive
            "{645FF040-", // Recycle Bin
            "{F02C1A0D-", // Network
            "{26EE0668-", // Control Panel
            "{031E4825-"  // Libraries
        };

        private static readonly string[] ExcludedVirtualNames = new string[]
        {
            "OneDrive", "Dropbox", "Google Drive", "iCloud", "Linux", "Network", "Control Panel", "Recycle Bin", "Home", "Gallery"
        };

        // Shell CopyHere flags:
        // 4    = FOF_SILENT
        // 8    = FOF_RENAMEONCOLLISION (prevents silent data overwrite!)
        // 16   = FOF_NOCONFIRMATION
        // 512  = FOF_NOCONFIRMMKDIR
        // 1024 = FOF_NOERRORUI
        private const int ShellCopyFlags = 4 | 8 | 16 | 512 | 1024;

        private readonly BlockingCollection<Action> _staQueue = new BlockingCollection<Action>();
        private readonly Thread _staThread;
        private volatile bool _disposed;

        public ShellMtpDeviceService()
        {
            _staThread = new Thread(StaWorkerLoop)
            {
                Name = "Pigsty-MTP-STA-Worker",
                IsBackground = true
            };
            _staThread.SetApartmentState(ApartmentState.STA);
            _staThread.Start();
        }

        private void StaWorkerLoop()
        {
            try
            {
                foreach (var work in _staQueue.GetConsumingEnumerable())
                {
                    try
                    {
                        work();
                    }
                    catch
                    {
                    }
                }
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private Task<T> RunOnStaAsync<T>(Func<T> func)
        {
            var tcs = new TaskCompletionSource<T>();
            if (_disposed)
            {
                tcs.TrySetResult(default(T));
                return tcs.Task;
            }

            try
            {
                _staQueue.Add(() =>
                {
                    try
                    {
                        T result = func();
                        tcs.TrySetResult(result);
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                });
            }
            catch (InvalidOperationException)
            {
                tcs.TrySetResult(default(T));
            }

            return tcs.Task;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _staQueue.CompleteAdding();
            }
            catch
            {
            }
        }

        public Task<List<AndroidDevice>> DetectDevicesAsync()
        {
            return RunOnStaAsync(() => DetectDevicesInternal());
        }

        internal static bool IsPortableMtpItem(string name, string type, string path)
        {
            name = name ?? "";
            type = type ?? "";
            path = path ?? "";

            // Exclude standard drive letters (C:\, D:\) and UNC network shares (\\server\share)
            bool isDriveLetter = path.Length >= 2 && path[1] == ':' && (path.Length == 2 || path.Length == 3);
            if (isDriveLetter) return false;

            if (path.StartsWith(@"\\", StringComparison.Ordinal) &&
                !path.StartsWith(@"\\?\usb", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith(@"\\?\swd#wpdbusenum", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith(@"\\?\wpdbusenum", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Exclude known non-device Windows virtual namespace folders
            foreach (string clsid in ExcludedVirtualClsidFragments)
            {
                if (path.IndexOf(clsid, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            foreach (string excluded in ExcludedVirtualNames)
            {
                if (string.Equals(name.Trim(), excluded, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            // Definite Windows Portable Device (WPD / MTP) hardware paths
            if (path.IndexOf(@"\\?\usb#", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("wpdbusenum", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // Explicit Shell type matches for MTP / PTP devices
            if (type.IndexOf("Portable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Mobile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Phone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Digital Camera", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Media Player", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return false;
        }

        private List<AndroidDevice> DetectDevicesInternal()
        {
            var devices = new List<AndroidDevice>();

            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return devices;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic myComputer = shell.NameSpace(17); // ssfDRIVES (This PC)
                if (myComputer == null) return devices;

                dynamic items = myComputer.Items();
                if (items == null) return devices;

                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        dynamic item = items.Item(i);
                        if (item == null) continue;

                        string path = Convert.ToString(item.Path) ?? "";
                        string type = Convert.ToString(item.Type) ?? "";
                        string name = Convert.ToString(item.Name) ?? "";

                        if (IsPortableMtpItem(name, type, path))
                        {
                            var device = new AndroidDevice
                            {
                                Id = path,
                                Name = string.IsNullOrWhiteSpace(name) ? "Android" : name.Trim()
                            };

                            dynamic devFolder = item.GetFolder;
                            if (devFolder != null)
                            {
                                device.RootShellFolder = devFolder;
                                dynamic subItems = devFolder.Items();
                                if (subItems != null)
                                {
                                    int subCount = subItems.Count;
                                    for (int j = 0; j < subCount; j++)
                                    {
                                        try
                                        {
                                            dynamic subItem = subItems.Item(j);
                                            if (subItem == null) continue;

                                            string subName = Convert.ToString(subItem.Name) ?? "Storage";
                                            dynamic subFolder = subItem.GetFolder;
                                            if (subFolder == null) continue;

                                            long totalBytes = TryReadExtendedLong(subItem, "System.Capacity");
                                            long freeBytes = TryReadExtendedLong(subItem, "System.FreeSpace");

                                            if (totalBytes <= 0)
                                            {
                                                string totalStr = Convert.ToString(devFolder.GetDetailsOf(subItem, 2));
                                                totalBytes = SizeFormatter.ParseSizeString(totalStr);
                                            }
                                            if (freeBytes <= 0)
                                            {
                                                string freeStr = Convert.ToString(devFolder.GetDetailsOf(subItem, 3));
                                                freeBytes = SizeFormatter.ParseSizeString(freeStr);
                                            }

                                            var vol = new StorageVolumeInfo
                                            {
                                                Name = subName,
                                                TotalBytes = totalBytes,
                                                FreeBytes = freeBytes,
                                                ShellFolder = subFolder
                                            };

                                            device.StorageVolumes.Add(vol);
                                            device.TotalSpaceBytes += totalBytes;
                                            device.FreeSpaceBytes += freeBytes;

                                            if (string.IsNullOrEmpty(device.StorageName))
                                            {
                                                device.StorageName = subName;
                                            }
                                        }
                                        catch
                                        {
                                        }
                                    }
                                }
                            }

                            devices.Add(device);
                        }
                    }
                    catch (COMException)
                    {
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return devices;
        }

        private static long TryReadExtendedLong(dynamic shellItem, string propName)
        {
            try
            {
                object val = shellItem.ExtendedProperty(propName);
                if (val != null)
                {
                    return Convert.ToInt64(val);
                }
            }
            catch
            {
            }
            return 0;
        }

        public Task<List<AndroidFileItem>> ScanFilesAsync(AndroidDevice device, Action<string, int> progressCallback, Func<bool> isCancelled = null)
        {
            return RunOnStaAsync(() =>
            {
                var result = new List<AndroidFileItem>();
                if (device == null || device.StorageVolumes == null || device.StorageVolumes.Count == 0)
                {
                    return result;
                }

                int totalVolumes = device.StorageVolumes.Count;
                for (int v = 0; v < totalVolumes; v++)
                {
                    if (isCancelled != null && isCancelled()) break;

                    var vol = device.StorageVolumes[v];
                    if (vol.ShellFolder == null) continue;

                    string volName = vol.Name ?? "Storage";
                    if (progressCallback != null)
                    {
                        progressCallback(string.Format("Scanning {0}...", volName), (v * 100) / totalVolumes);
                    }

                    try
                    {
                        ScanFolderRecursive(vol.ShellFolder, @"\" + volName, 0, 6, result, progressCallback, isCancelled);
                    }
                    catch (COMException)
                    {
                        break;
                    }
                }

                return result;
            });
        }

        private void ScanFolderRecursive(dynamic folder, string currentPath, int depth, int maxDepth, List<AndroidFileItem> result, Action<string, int> progressCallback, Func<bool> isCancelled)
        {
            if (folder == null || depth > maxDepth) return;
            if (isCancelled != null && isCancelled()) return;

            try
            {
                dynamic items = folder.Items();
                if (items == null) return;

                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    if (isCancelled != null && isCancelled()) return;

                    try
                    {
                        dynamic item = items.Item(i);
                        if (item == null) continue;

                        string itemName = Convert.ToString(item.Name) ?? "";
                        if (string.IsNullOrEmpty(itemName)) continue;

                        // Skip dotfiles and known cache/trash directories
                        if (itemName.StartsWith(".", StringComparison.Ordinal)) continue;
                        if (SkipFolderNames.Contains(itemName)) continue;

                        bool isFolder = false;
                        try
                        {
                            isFolder = item.IsFolder;
                        }
                        catch { }

                        if (isFolder)
                        {
                            string subPath = currentPath + @"\" + itemName;

                            // Check protected Android app data paths BEFORE calling item.GetFolder
                            if (subPath.IndexOf(@"\Android\data", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                subPath.IndexOf(@"\Android\obb", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                continue;
                            }

                            if (depth < maxDepth)
                            {
                                dynamic subFolder = item.GetFolder;
                                if (subFolder != null)
                                {
                                    if (progressCallback != null && (result.Count % 60 == 0))
                                    {
                                        progressCallback(string.Format("Scanning {0}...", itemName), 50);
                                    }
                                    ScanFolderRecursive(subFolder, subPath, depth + 1, maxDepth, result, progressCallback, isCancelled);
                                }
                            }
                        }
                        else
                        {
                            long size = TryReadExtendedLong(item, "System.Size");
                            if (size <= 0)
                            {
                                try
                                {
                                    size = Convert.ToInt64(item.Size);
                                }
                                catch
                                {
                                    try
                                    {
                                        string sizeStr = Convert.ToString(folder.GetDetailsOf(item, 1));
                                        size = SizeFormatter.ParseSizeString(sizeStr);
                                    }
                                    catch { }
                                }
                            }
                            if (size < 0) size = 0;

                            DateTime? modDate = null;
                            try
                            {
                                object extDate = item.ExtendedProperty("System.DateModified");
                                if (extDate is DateTime)
                                {
                                    modDate = ((DateTime)extDate).ToLocalTime();
                                }
                                else
                                {
                                    DateTime dt = (DateTime)item.ModifyDate;
                                    if (dt.Year > 1980) modDate = dt;
                                }
                            }
                            catch { }

                            string shellPath = null;
                            try
                            {
                                shellPath = Convert.ToString(item.Path);
                            }
                            catch { }

                            var category = FileFormatHelper.DetermineCategory(itemName, currentPath);

                            var fileItem = new AndroidFileItem
                            {
                                Name = itemName,
                                SizeBytes = size,
                                DateModified = modDate,
                                DirectoryPath = currentPath,
                                Category = category,
                                IsFolder = false,
                                IsSelected = false,
                                ShellItem = item,
                                ParentFolder = folder,
                                ShellPath = shellPath
                            };

                            result.Add(fileItem);
                        }
                    }
                    catch (COMException)
                    {
                    }
                    catch
                    {
                    }
                }
            }
            catch (COMException)
            {
                throw;
            }
            catch
            {
            }
        }

        public Task<TransferResult> ExportFilesAsync(List<AndroidFileItem> files, string destinationFolder, Action<int, int, string> progressCallback, Func<bool> isCancelled = null)
        {
            return RunOnStaAsync(() =>
            {
                var res = new TransferResult();
                if (files == null || files.Count == 0) return res;
                if (!PathSanitizer.IsValidDestinationDirectory(destinationFolder)) return res;

                string fullDest = Path.GetFullPath(destinationFolder);
                if (!Directory.Exists(fullDest))
                {
                    Directory.CreateDirectory(fullDest);
                }

                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return res;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic dstFolder = shell.NameSpace(fullDest);
                if (dstFolder == null) return res;

                for (int i = 0; i < files.Count; i++)
                {
                    if (isCancelled != null && isCancelled())
                    {
                        res.Cancelled = true;
                        break;
                    }

                    var file = files[i];
                    if (file == null || file.ShellItem == null)
                    {
                        res.FailedCount++;
                        continue;
                    }

                    string safeName = PathSanitizer.SanitizeFileName(file.Name);
                    if (progressCallback != null)
                    {
                        progressCallback(i + 1, files.Count, safeName);
                    }

                    try
                    {
                        if (!string.Equals(file.Name, safeName, StringComparison.Ordinal))
                        {
                            // Stage items with unsafe names inside a temporary subfolder on the same volume, then safely rename
                            string stageDir = Path.Combine(fullDest, ".pigsty_" + Guid.NewGuid().ToString("N"));
                            Directory.CreateDirectory(stageDir);
                            try
                            {
                                dynamic stageFolder = shell.NameSpace(stageDir);
                                stageFolder.CopyHere(file.ShellItem, ShellCopyFlags);
                                Thread.Sleep(50);

                                string[] stagedFiles = Directory.GetFiles(stageDir);
                                if (stagedFiles.Length > 0)
                                {
                                    string safeTarget = PathSanitizer.GetSafeExportPath(fullDest, file.Name);
                                    File.Move(stagedFiles[0], safeTarget);
                                    res.SucceededCount++;
                                    res.TotalBytes += file.SizeBytes > 0 ? file.SizeBytes : 0;
                                }
                                else
                                {
                                    res.FailedCount++;
                                }
                            }
                            finally
                            {
                                try { Directory.Delete(stageDir, true); } catch { }
                            }
                        }
                        else
                        {
                            dstFolder.CopyHere(file.ShellItem, ShellCopyFlags);
                            res.SucceededCount++;
                            res.TotalBytes += file.SizeBytes > 0 ? file.SizeBytes : 0;
                            Thread.Sleep(45);
                        }
                    }
                    catch (COMException ex)
                    {
                        res.FailedCount++;
                        if (ex.ErrorCode == unchecked((int)0x80070015) || ex.ErrorCode == unchecked((int)0x800706BA))
                        {
                            break;
                        }
                    }
                    catch
                    {
                        res.FailedCount++;
                    }
                }

                return res;
            });
        }

        public Task<TransferResult> ImportFilesAsync(AndroidDevice device, List<string> sourceFilePaths, string targetFolderName, Action<int, int, string> progressCallback, Func<bool> isCancelled = null)
        {
            return RunOnStaAsync(() =>
            {
                var res = new TransferResult();
                if (device == null || device.StorageVolumes == null || device.StorageVolumes.Count == 0 || sourceFilePaths == null)
                {
                    return res;
                }

                dynamic primaryStorage = device.StorageVolumes[0].ShellFolder;
                if (primaryStorage == null) return res;

                dynamic targetFolder = null;
                if (!string.IsNullOrEmpty(targetFolderName))
                {
                    try
                    {
                        dynamic items = primaryStorage.Items();
                        if (items != null)
                        {
                            int count = items.Count;
                            for (int i = 0; i < count; i++)
                            {
                                dynamic sub = items.Item(i);
                                if (sub != null && string.Equals(Convert.ToString(sub.Name), targetFolderName, StringComparison.OrdinalIgnoreCase))
                                {
                                    targetFolder = sub.GetFolder;
                                    break;
                                }
                            }
                        }
                    }
                    catch { }
                }

                if (targetFolder == null)
                {
                    targetFolder = primaryStorage;
                }

                for (int i = 0; i < sourceFilePaths.Count; i++)
                {
                    if (isCancelled != null && isCancelled())
                    {
                        res.Cancelled = true;
                        break;
                    }

                    string filePath = sourceFilePaths[i];
                    if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                    {
                        res.FailedCount++;
                        continue;
                    }

                    string fileName = Path.GetFileName(filePath);
                    if (progressCallback != null)
                    {
                        progressCallback(i + 1, sourceFilePaths.Count, fileName);
                    }

                    try
                    {
                        long len = 0;
                        try { len = new FileInfo(filePath).Length; } catch { }

                        targetFolder.CopyHere(filePath, ShellCopyFlags);
                        res.SucceededCount++;
                        res.TotalBytes += len;
                        Thread.Sleep(55);
                    }
                    catch (COMException ex)
                    {
                        res.FailedCount++;
                        if (ex.ErrorCode == unchecked((int)0x80070015) || ex.ErrorCode == unchecked((int)0x800706BA))
                        {
                            break;
                        }
                    }
                    catch
                    {
                        res.FailedCount++;
                    }
                }

                return res;
            });
        }

        public Task<TransferResult> DeleteFilesAsync(List<AndroidFileItem> files, Action<int, int, string> progressCallback, Func<bool> isCancelled = null)
        {
            return RunOnStaAsync(() =>
            {
                var res = new TransferResult();
                if (files == null || files.Count == 0) return res;

                for (int i = 0; i < files.Count; i++)
                {
                    if (isCancelled != null && isCancelled())
                    {
                        res.Cancelled = true;
                        break;
                    }

                    var file = files[i];
                    if (file == null || file.ShellItem == null)
                    {
                        res.FailedCount++;
                        continue;
                    }

                    if (!PathSanitizer.IsSafeDeletionTarget(file))
                    {
                        res.FailedCount++;
                        continue;
                    }

                    if (progressCallback != null)
                    {
                        progressCallback(i + 1, files.Count, file.Name);
                    }

                    try
                    {
                        bool deleted = false;

                        // Prefer silent IFileOperation to avoid per-file Windows Explorer confirmation popups
                        if (!string.IsNullOrWhiteSpace(file.ShellPath))
                        {
                            deleted = NativeShellHelper.TrySilentDeleteByParsingPath(file.ShellPath);
                        }

                        // Fallback to Shell verb if WPD driver doesn't accept parsing path
                        if (!deleted)
                        {
                            file.ShellItem.InvokeVerb("delete");
                            deleted = true;
                        }

                        if (deleted)
                        {
                            res.SucceededCount++;
                            res.TotalBytes += file.SizeBytes > 0 ? file.SizeBytes : 0;
                        }
                        else
                        {
                            res.FailedCount++;
                        }

                        Thread.Sleep(30);
                    }
                    catch (COMException ex)
                    {
                        res.FailedCount++;
                        if (ex.ErrorCode == unchecked((int)0x80070015) || ex.ErrorCode == unchecked((int)0x800706BA))
                        {
                            break;
                        }
                    }
                    catch
                    {
                        res.FailedCount++;
                    }
                }

                return res;
            });
        }
    }
}
