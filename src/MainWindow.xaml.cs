using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Pigsty.Helpers;
using Pigsty.Models;
using Pigsty.Services;
using Pigsty.UI;

namespace Pigsty
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private readonly IMtpDeviceService _mtpService;

        private List<AndroidDevice> _connectedDevices;
        private AndroidDevice _selectedDevice;
        private List<AndroidFileItem> _allDiscoveredFiles;
        private List<AndroidFileItem> _currentCategoryFiles;
        private CategoryType _currentCategory;
        private bool _isInitialized;
        private bool _isPopulatingCombo;
        private bool _isBusy;
        private bool? _selectAllState = false;

        public bool? SelectAllState
        {
            get { return _selectAllState; }
            private set
            {
                if (_selectAllState != value)
                {
                    _selectAllState = value;
                    OnPropertyChanged("SelectAllState");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string propName)
        {
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propName));
            }
        }

        public MainWindow()
        {
            InitializeComponent();
            _isInitialized = true;

            _mtpService = new ShellMtpDeviceService();
            _allDiscoveredFiles = new List<AndroidFileItem>();
            _currentCategoryFiles = new List<AndroidFileItem>();
            _currentCategory = CategoryType.Overview;

            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            WindowChromeHelper.ApplyDarkTitleBar(this);
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            try
            {
                _mtpService.Dispose();
            }
            catch
            {
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshDevicesAsync();
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            RefreshDevicesButton.IsEnabled = !busy;
            OverlayScanButton.IsEnabled = !busy;
            DeviceComboBox.IsEnabled = !busy;
            UpdateActionButtons();
        }

        public async Task RefreshDevicesAsync()
        {
            if (_isBusy) return;
            SetBusy(true);
            StatusBarStatusText.Text = "Scanning...";

            try
            {
                var realDevices = await _mtpService.DetectDevicesAsync();

                _isPopulatingCombo = true;
                DeviceComboBox.Items.Clear();

                if (realDevices != null && realDevices.Count > 0)
                {
                    _connectedDevices = realDevices;

                    foreach (var dev in realDevices)
                    {
                        var cbi = new ComboBoxItem { Content = dev.Name, Tag = dev };
                        DeviceComboBox.Items.Add(cbi);
                    }
                    DeviceComboBox.SelectedIndex = 0;
                    _selectedDevice = realDevices[0];
                    _isPopulatingCombo = false;

                    if (_selectedDevice.IsLocked)
                    {
                        _allDiscoveredFiles.Clear();
                        _currentCategoryFiles.Clear();
                        UpdateConnectionUI(false, _selectedDevice.Name);
                        StatusBarStatusText.Text = "Unlock phone • File Transfer";
                    }
                    else
                    {
                        UpdateConnectionUI(true, null);
                        await ScanSelectedDeviceInternalAsync();
                    }
                }
                else
                {
                    _isPopulatingCombo = false;
                    _selectedDevice = null;
                    _allDiscoveredFiles.Clear();
                    _currentCategoryFiles.Clear();
                    UpdateConnectionUI(false, null);
                    StatusBarStatusText.Text = "Ready";
                }
            }
            catch (Exception ex)
            {
                _isPopulatingCombo = false;
                StatusBarStatusText.Text = ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void UpdateConnectionUI(bool isConnected, string lockedDeviceName)
        {
            if (isConnected)
            {
                NoDeviceOverlay.Visibility = Visibility.Collapsed;
                WorkspaceGrid.Visibility = Visibility.Visible;
                StorageOverviewPanel.Visibility = Visibility.Visible;
                DeviceComboBox.Visibility = Visibility.Visible;

                StatusDot.Fill = (Brush)FindResource("SuccessBrush");
                StatusDot.ToolTip = "Connected";
            }
            else
            {
                NoDeviceOverlay.Visibility = Visibility.Visible;
                WorkspaceGrid.Visibility = Visibility.Collapsed;
                StorageOverviewPanel.Visibility = Visibility.Collapsed;

                if (!string.IsNullOrEmpty(lockedDeviceName))
                {
                    NoDeviceTitleText.Text = lockedDeviceName;
                    NoDeviceHintText.Text = "Unlock • File Transfer";
                    DeviceComboBox.Visibility = Visibility.Visible;
                    StatusDot.Fill = (Brush)FindResource("ApksBrush");
                    StatusDot.ToolTip = "Locked";
                }
                else
                {
                    NoDeviceTitleText.Text = "No device";
                    NoDeviceHintText.Text = "USB • File Transfer";
                    DeviceComboBox.Visibility = Visibility.Collapsed;
                    StatusDot.Fill = (Brush)FindResource("TextMutedBrush");
                    StatusDot.ToolTip = "Disconnected";
                }

                ResetSidebarBadges();
            }
        }

        private void ResetSidebarBadges()
        {
            PhotosBadge.Text = "0";
            VideosBadge.Text = "0";
            AudioBadge.Text = "0";
            DocsBadge.Text = "0";
            ApksBadge.Text = "0";
            DownloadsBadge.Text = "0";
            ArchivesBadge.Text = "0";
            LargeFilesBadge.Text = "0";
            AllFilesBadge.Text = "0";
            StatusBarSelectionText.Text = "";
            SelectAllState = false;
            UpdateActionButtons();
        }

        private async Task ScanSelectedDeviceInternalAsync()
        {
            if (_selectedDevice == null || _selectedDevice.IsLocked) return;

            StatusBarStatusText.Text = "Indexing...";

            try
            {
                var files = await _mtpService.ScanFilesAsync(_selectedDevice, (status, pct) =>
                {
                    if (!Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            StatusBarStatusText.Text = status;
                        }));
                    }
                });

                _allDiscoveredFiles = files ?? new List<AndroidFileItem>();
                UpdateStorageOverview();
                ApplyCategoryFilter();
                StatusBarStatusText.Text = string.Format("{0} files • {1}",
                    _allDiscoveredFiles.Count, SizeFormatter.FormatBytes(_allDiscoveredFiles.Sum(f => f.SizeBytes)));
            }
            catch (Exception ex)
            {
                StatusBarStatusText.Text = ex.Message;
            }
        }

        private void UpdateStorageOverview()
        {
            if (!_isInitialized || _selectedDevice == null || DeviceTitleText == null || StorageBarGrid == null) return;

            DeviceTitleText.Text = _selectedDevice.Name;
            StorageVolumeText.Text = string.IsNullOrEmpty(_selectedDevice.StorageName) ? "" : _selectedDevice.StorageName;

            var stats = StorageStats.Calculate(_allDiscoveredFiles);

            PhotosBadge.Text = stats.PhotosCount.ToString();
            VideosBadge.Text = stats.VideosCount.ToString();
            AudioBadge.Text = stats.AudioCount.ToString();
            DocsBadge.Text = stats.DocumentsCount.ToString();
            ApksBadge.Text = stats.ApksCount.ToString();
            DownloadsBadge.Text = stats.DownloadsCount.ToString();
            ArchivesBadge.Text = stats.ArchivesCount.ToString();
            LargeFilesBadge.Text = stats.LargeFilesCount.ToString();
            AllFilesBadge.Text = stats.TotalFileCount.ToString();

            long totalCap = _selectedDevice.TotalSpaceBytes;
            long freeSpace = Math.Max(0, _selectedDevice.FreeSpaceBytes);
            long usedSpace = _selectedDevice.UsedSpaceBytes;

            if (totalCap <= 0)
            {
                usedSpace = stats.TotalSizeBytes;
                totalCap = Math.Max(usedSpace, 1);
                freeSpace = 0;
                StorageCapacityText.Text = SizeFormatter.FormatBytes(usedSpace);
                LegendFreeText.Text = "";
            }
            else
            {
                if (usedSpace <= 0 && stats.TotalSizeBytes > 0)
                {
                    usedSpace = stats.TotalSizeBytes;
                    freeSpace = Math.Max(0, totalCap - usedSpace);
                }

                StorageCapacityText.Text = string.Format("{0} / {1}",
                    SizeFormatter.FormatBytes(usedSpace),
                    SizeFormatter.FormatBytes(totalCap));
                LegendFreeText.Text = string.Format("• {0} free", SizeFormatter.FormatBytes(freeSpace));
            }

            // Proportional bar: zero width for empty categories (no fake rainbow slivers), hover tooltip shows exact size
            double denom = Math.Max(totalCap, stats.TotalSizeBytes + freeSpace);
            if (denom <= 0) denom = 1.0;

            SetSegment(ColPhotos, SegPhotos, "Photos", stats.PhotosSizeBytes, denom);
            SetSegment(ColVideos, SegVideos, "Videos", stats.VideosSizeBytes, denom);
            SetSegment(ColAudio, SegAudio, "Audio", stats.AudioSizeBytes, denom);
            SetSegment(ColDocs, SegDocs, "Docs", stats.DocumentsSizeBytes, denom);
            SetSegment(ColApks, SegApks, "APKs", stats.ApksSizeBytes, denom);
            SetSegment(ColArchives, SegArchives, "Archives", stats.ArchivesSizeBytes, denom);
            SetSegment(ColOther, SegOther, "Other", stats.OtherSizeBytes, denom);
            SetSegment(ColFree, SegFree, "Free", freeSpace, denom);

            DashMediaSize.Text = SizeFormatter.FormatBytes(stats.PhotosSizeBytes + stats.VideosSizeBytes);
            DashMediaCount.Text = (stats.PhotosCount + stats.VideosCount).ToString();

            DashApksSize.Text = SizeFormatter.FormatBytes(stats.ApksSizeBytes);
            DashApksCount.Text = stats.ApksCount.ToString();

            DashLargeSize.Text = SizeFormatter.FormatBytes(stats.LargeFilesSizeBytes);
            DashLargeCount.Text = stats.LargeFilesCount.ToString();

            DashDownloadsSize.Text = SizeFormatter.FormatBytes(stats.DownloadsSizeBytes);
            DashDownloadsCount.Text = stats.DownloadsCount.ToString();

            var top10 = _allDiscoveredFiles
                .Where(f => !f.IsFolder)
                .OrderByDescending(f => f.SizeBytes)
                .Take(10)
                .ToList();
            TopFilesGrid.ItemsSource = top10;
            TopFilesEmptyText.Visibility = top10.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void SetSegment(ColumnDefinition col, FrameworkElement rect, string label, long bytes, double denom)
        {
            if (bytes <= 0)
            {
                col.Width = new GridLength(0, GridUnitType.Star);
                rect.ToolTip = null;
            }
            else
            {
                double pct = (bytes / denom) * 100.0;
                col.Width = new GridLength(Math.Max(0.6, pct), GridUnitType.Star);
                rect.ToolTip = string.Format("{0} • {1}", label, SizeFormatter.FormatBytes(bytes));
            }
        }

        private void SelectCategoryByTag(string tagName)
        {
            foreach (var item in CategoryListBox.Items)
            {
                var lbi = item as ListBoxItem;
                if (lbi != null && lbi.Tag != null && lbi.Tag.ToString() == tagName)
                {
                    CategoryListBox.SelectedItem = lbi;
                    break;
                }
            }
        }

        private void CardMedia_Click(object sender, RoutedEventArgs e)
        {
            SelectCategoryByTag("Photos");
        }

        private void CardApks_Click(object sender, RoutedEventArgs e)
        {
            SelectCategoryByTag("Apks");
        }

        private void CardLarge_Click(object sender, RoutedEventArgs e)
        {
            SelectCategoryByTag("LargeFiles");
        }

        private void CardDownloads_Click(object sender, RoutedEventArgs e)
        {
            SelectCategoryByTag("Downloads");
        }

        private void CategoryListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            var selectedItem = CategoryListBox.SelectedItem as ListBoxItem;
            if (selectedItem == null || selectedItem.Tag == null) return;

            CategoryType cat;
            _currentCategory = Enum.TryParse(selectedItem.Tag.ToString(), out cat) ? cat : CategoryType.Overview;

            ApplyCategoryFilter();
        }

        private void ApplyCategoryFilter()
        {
            if (!_isInitialized || DashboardView == null || CategoryFileListView == null) return;
            if (_selectedDevice == null || _selectedDevice.IsLocked) return;

            if (_currentCategory == CategoryType.Overview)
            {
                DashboardView.Visibility = Visibility.Visible;
                CategoryFileListView.Visibility = Visibility.Collapsed;
                StatusBarSelectionText.Text = "";
                return;
            }

            DashboardView.Visibility = Visibility.Collapsed;
            CategoryFileListView.Visibility = Visibility.Visible;

            IEnumerable<AndroidFileItem> filtered = _allDiscoveredFiles;
            string iconKey = "IconFolder";
            string brushKey = "TextSecondaryBrush";

            switch (_currentCategory)
            {
                case CategoryType.Photos:
                    filtered = filtered.Where(f => f.Category == CategoryType.Photos);
                    iconKey = "IconPhoto"; brushKey = "PhotosBrush";
                    CategoryViewTitle.Text = "Photos";
                    break;
                case CategoryType.Videos:
                    filtered = filtered.Where(f => f.Category == CategoryType.Videos);
                    iconKey = "IconVideo"; brushKey = "VideosBrush";
                    CategoryViewTitle.Text = "Videos";
                    break;
                case CategoryType.Audio:
                    filtered = filtered.Where(f => f.Category == CategoryType.Audio);
                    iconKey = "IconAudio"; brushKey = "AudioBrush";
                    CategoryViewTitle.Text = "Audio";
                    break;
                case CategoryType.Documents:
                    filtered = filtered.Where(f => f.Category == CategoryType.Documents);
                    iconKey = "IconDoc"; brushKey = "DocsBrush";
                    CategoryViewTitle.Text = "Docs";
                    break;
                case CategoryType.Apks:
                    filtered = filtered.Where(f => f.Category == CategoryType.Apks);
                    iconKey = "IconApk"; brushKey = "ApksBrush";
                    CategoryViewTitle.Text = "APKs";
                    break;
                case CategoryType.Downloads:
                    filtered = filtered.Where(f => f.Category == CategoryType.Downloads || FileFormatHelper.IsInDownloadsFolder(f.DirectoryPath));
                    iconKey = "IconDownload"; brushKey = "DownloadsBrush";
                    CategoryViewTitle.Text = "Downloads";
                    break;
                case CategoryType.Archives:
                    filtered = filtered.Where(f => f.Category == CategoryType.Archives);
                    iconKey = "IconArchive"; brushKey = "ArchivesBrush";
                    CategoryViewTitle.Text = "Archives";
                    break;
                case CategoryType.LargeFiles:
                    filtered = filtered.Where(f => f.IsLargeFile);
                    iconKey = "IconLarge"; brushKey = "DangerBrush";
                    CategoryViewTitle.Text = "Large";
                    break;
                case CategoryType.AllFiles:
                default:
                    iconKey = "IconFolder"; brushKey = "TextSecondaryBrush";
                    CategoryViewTitle.Text = "All";
                    break;
            }

            CategoryViewIconPath.Data = (Geometry)FindResource(iconKey);
            CategoryViewIconPath.Fill = (Brush)FindResource(brushKey);

            bool hasSearch = SearchBox != null && !string.IsNullOrWhiteSpace(SearchBox.Text);
            if (hasSearch)
            {
                string query = SearchBox.Text.Trim();
                filtered = filtered.Where(f =>
                    (f.Name != null && f.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (f.DirectoryPath != null && f.DirectoryPath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            int sortIndex = SortComboBox != null ? SortComboBox.SelectedIndex : 0;
            switch (sortIndex)
            {
                case 1:
                    filtered = filtered.OrderByDescending(f => f.SizeBytes);
                    break;
                case 2:
                    filtered = filtered.OrderBy(f => f.SizeBytes);
                    break;
                case 3:
                    filtered = filtered.OrderByDescending(f => f.DateModified ?? DateTime.MinValue);
                    break;
                case 4:
                    filtered = filtered.OrderBy(f => f.DateModified ?? DateTime.MinValue);
                    break;
                default:
                    filtered = filtered.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
                    break;
            }

            _currentCategoryFiles = filtered.ToList();
            FilesDataGrid.ItemsSource = _currentCategoryFiles;

            long totalBytes = _currentCategoryFiles.Sum(f => f.SizeBytes);
            CategoryViewCountSize.Text = string.Format("{0} • {1}", _currentCategoryFiles.Count, SizeFormatter.FormatBytes(totalBytes));

            if (_currentCategoryFiles.Count == 0)
            {
                EmptyListText.Text = hasSearch ? "No matches" : "Empty";
                EmptyListText.Visibility = Visibility.Visible;
            }
            else
            {
                EmptyListText.Visibility = Visibility.Collapsed;
            }

            UpdateSelectionStatus();
        }

        private List<AndroidFileItem> GetEffectiveSelectedFiles()
        {
            var checkedFiles = _currentCategoryFiles.Where(f => f.IsSelected).ToList();
            if (checkedFiles.Count > 0) return checkedFiles;

            if (FilesDataGrid != null && FilesDataGrid.SelectedItems.Count > 0)
            {
                return FilesDataGrid.SelectedItems.OfType<AndroidFileItem>().ToList();
            }

            return checkedFiles;
        }

        private void UpdateSelectionStatus()
        {
            int total = _currentCategoryFiles.Count;
            var checkedItems = _currentCategoryFiles.Where(f => f.IsSelected).ToList();

            if (total == 0 || checkedItems.Count == 0)
            {
                SelectAllState = false;
            }
            else if (checkedItems.Count == total)
            {
                SelectAllState = true;
            }
            else
            {
                SelectAllState = null;
            }

            var effective = GetEffectiveSelectedFiles();
            if (effective.Count > 0)
            {
                long selectedBytes = effective.Sum(f => f.SizeBytes);
                StatusBarSelectionText.Text = string.Format("{0} • {1}", effective.Count, SizeFormatter.FormatBytes(selectedBytes));
            }
            else
            {
                StatusBarSelectionText.Text = "";
            }

            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            if (DeleteButton == null || ExportButton == null) return;
            var effective = GetEffectiveSelectedFiles();
            DeleteButton.IsEnabled = !_isBusy && effective.Count > 0;
            ExportButton.IsEnabled = !_isBusy && _currentCategoryFiles.Count > 0;
            ImportButton.IsEnabled = !_isBusy && _selectedDevice != null && !_selectedDevice.IsLocked;
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized) return;
            ApplyCategoryFilter();
        }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            ApplyCategoryFilter();
        }

        private void FilesDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            UpdateSelectionStatus();
        }

        private void FileCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectionStatus();
        }

        private void HeaderCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool targetState = SelectAllState != true;
            foreach (var item in _currentCategoryFiles)
            {
                item.IsSelected = targetState;
            }
            UpdateSelectionStatus();
        }

        private async void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_isBusy) return;

            if (e.Key == Key.F5)
            {
                e.Handled = true;
                await RefreshDevicesAsync();
                return;
            }

            if (_selectedDevice == null || _selectedDevice.IsLocked) return;

            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (_currentCategory == CategoryType.Overview)
                {
                    SelectCategoryByTag("AllFiles");
                }
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                return;
            }

            if (_currentCategory != CategoryType.Overview)
            {
                if (e.Key == Key.Escape)
                {
                    if (!string.IsNullOrEmpty(SearchBox.Text))
                    {
                        SearchBox.Text = "";
                    }
                    else
                    {
                        foreach (var item in _currentCategoryFiles) item.IsSelected = false;
                        FilesDataGrid.UnselectAll();
                        UpdateSelectionStatus();
                    }
                    e.Handled = true;
                    return;
                }

                if (SearchBox.IsFocused) return;

                if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    foreach (var item in _currentCategoryFiles) item.IsSelected = true;
                    UpdateSelectionStatus();
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.Delete)
                {
                    var selected = GetEffectiveSelectedFiles();
                    if (selected.Count > 0)
                    {
                        e.Handled = true;
                        await DeleteFileListAsync(selected);
                    }
                }
            }
        }

        private async void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var selectedFiles = GetEffectiveSelectedFiles();
            if (selectedFiles.Count == 0)
            {
                if (_currentCategoryFiles.Count == 0) return;

                var dlg = new ConfirmDialog(
                    "Export All",
                    string.Format("{0} files ({1})",
                        _currentCategoryFiles.Count,
                        SizeFormatter.FormatBytes(_currentCategoryFiles.Sum(f => f.SizeBytes))),
                    "Export",
                    false);
                dlg.Owner = this;
                if (dlg.ShowDialog() == true && dlg.Confirmed)
                {
                    selectedFiles = _currentCategoryFiles;
                }
                else
                {
                    return;
                }
            }

            await ExportFileListAsync(selectedFiles);
        }

        private async Task ExportFileListAsync(List<AndroidFileItem> filesToExport)
        {
            if (_isBusy || filesToExport == null || filesToExport.Count == 0) return;

            var folderDlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select folder",
                ShowNewFolderButton = true
            };

            if (folderDlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(folderDlg.SelectedPath))
            {
                return;
            }

            string destFolder = folderDlg.SelectedPath;
            SetBusy(true);
            RootLayoutGrid.IsEnabled = false;
            var progressDlg = new ProgressDialog("Exporting");
            progressDlg.Owner = this;

            try
            {
                var exportTask = _mtpService.ExportFilesAsync(
                    filesToExport,
                    destFolder,
                    (curr, tot, item) => progressDlg.UpdateProgress(curr, tot, item),
                    () => progressDlg.IsCancelled);

                progressDlg.Show();
                var res = await exportTask;

                StatusBarStatusText.Text = res.Cancelled
                    ? string.Format("Stopped • {0} exported", res.SucceededCount)
                    : string.Format("Exported {0} • {1}", res.SucceededCount, SizeFormatter.FormatBytes(res.TotalBytes));
            }
            catch (Exception ex)
            {
                StatusBarStatusText.Text = ex.Message;
            }
            finally
            {
                try { progressDlg.Close(); } catch { }
                RootLayoutGrid.IsEnabled = true;
                SetBusy(false);
                UpdateActionButtons();
            }
        }

        private async void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || _selectedDevice == null || _selectedDevice.IsLocked) return;

            var openDlg = new OpenFileDialog
            {
                Title = "Import",
                Multiselect = true,
                Filter = "All Files (*.*)|*.*|Photos|*.jpg;*.jpeg;*.png;*.webp;*.heic|Videos|*.mp4;*.mkv;*.mov|Audio|*.mp3;*.m4a;*.wav;*.flac|Docs|*.pdf;*.docx;*.xlsx;*.txt|APKs|*.apk;*.xapk"
            };

            if (openDlg.ShowDialog(this) != true || openDlg.FileNames.Length == 0)
            {
                return;
            }

            await ImportFileListAsync(openDlg.FileNames.ToList());
        }

        private async Task ImportFileListAsync(List<string> filePaths)
        {
            if (_isBusy || _selectedDevice == null || _selectedDevice.IsLocked || filePaths == null || filePaths.Count == 0) return;

            string defaultTarget = "Download";
            switch (_currentCategory)
            {
                case CategoryType.Photos: defaultTarget = "DCIM"; break;
                case CategoryType.Videos: defaultTarget = "Movies"; break;
                case CategoryType.Audio: defaultTarget = "Music"; break;
                case CategoryType.Documents: defaultTarget = "Documents"; break;
            }

            var importDlg = new ImportDialog(filePaths.Count, defaultTarget);
            importDlg.Owner = this;
            if (importDlg.ShowDialog() != true || !importDlg.IsConfirmed)
            {
                return;
            }

            string targetFolder = importDlg.SelectedTargetFolder;

            SetBusy(true);
            RootLayoutGrid.IsEnabled = false;
            var progressDlg = new ProgressDialog("Importing");
            progressDlg.Owner = this;

            try
            {
                var importTask = _mtpService.ImportFilesAsync(
                    _selectedDevice,
                    filePaths,
                    targetFolder,
                    (curr, tot, item) => progressDlg.UpdateProgress(curr, tot, item),
                    () => progressDlg.IsCancelled);

                progressDlg.Show();
                var res = await importTask;
                try { progressDlg.Close(); } catch { }

                await ScanSelectedDeviceInternalAsync();
                StatusBarStatusText.Text = res.Cancelled
                    ? string.Format("Stopped • {0} imported", res.SucceededCount)
                    : string.Format("Imported {0} → {1}", res.SucceededCount, targetFolder);
            }
            catch (Exception ex)
            {
                StatusBarStatusText.Text = ex.Message;
            }
            finally
            {
                try { progressDlg.Close(); } catch { }
                RootLayoutGrid.IsEnabled = true;
                SetBusy(false);
                UpdateActionButtons();
            }
        }

        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selectedFiles = GetEffectiveSelectedFiles();
            if (selectedFiles.Count == 0) return;

            await DeleteFileListAsync(selectedFiles);
        }

        private async Task DeleteFileListAsync(List<AndroidFileItem> filesToDelete)
        {
            if (_isBusy || filesToDelete == null || filesToDelete.Count == 0) return;

            var safeFiles = filesToDelete.Where(f => PathSanitizer.IsSafeDeletionTarget(f)).ToList();
            if (safeFiles.Count == 0)
            {
                StatusBarStatusText.Text = "Protected item";
                return;
            }

            long totalBytes = safeFiles.Sum(f => f.SizeBytes);
            string msg = string.Format("Delete {0} file{1} ({2})?",
                safeFiles.Count, safeFiles.Count == 1 ? "" : "s", SizeFormatter.FormatBytes(totalBytes));

            var confirmDlg = new ConfirmDialog("Delete", msg, "Delete", true);
            confirmDlg.Owner = this;
            if (confirmDlg.ShowDialog() != true || !confirmDlg.Confirmed)
            {
                return;
            }

            SetBusy(true);
            RootLayoutGrid.IsEnabled = false;
            var progressDlg = new ProgressDialog("Deleting");
            progressDlg.Owner = this;

            try
            {
                var deleteTask = _mtpService.DeleteFilesAsync(
                    safeFiles,
                    (curr, tot, item) => progressDlg.UpdateProgress(curr, tot, item),
                    () => progressDlg.IsCancelled);

                progressDlg.Show();
                var res = await deleteTask;
                try { progressDlg.Close(); } catch { }

                await ScanSelectedDeviceInternalAsync();
                StatusBarStatusText.Text = res.Cancelled
                    ? string.Format("Stopped • {0} deleted ({1})", res.SucceededCount, SizeFormatter.FormatBytes(res.TotalBytes))
                    : string.Format("Deleted {0} • {1} freed", res.SucceededCount, SizeFormatter.FormatBytes(res.TotalBytes));
            }
            catch (Exception ex)
            {
                StatusBarStatusText.Text = ex.Message;
            }
            finally
            {
                try { progressDlg.Close(); } catch { }
                RootLayoutGrid.IsEnabled = true;
                SetBusy(false);
                UpdateActionButtons();
            }
        }

        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            bool allow = !_isBusy && _selectedDevice != null && !_selectedDevice.IsLocked && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = allow ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private async void Window_Drop(object sender, DragEventArgs e)
        {
            if (_isBusy || _selectedDevice == null || _selectedDevice.IsLocked || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;

            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            var validFiles = files.Where(f => File.Exists(f)).ToList();
            if (validFiles.Count == 0) return;

            await ImportFileListAsync(validFiles);
        }

        private async void TopFileExport_Click(object sender, RoutedEventArgs e)
        {
            var selected = TopFilesGrid.SelectedItems.OfType<AndroidFileItem>().ToList();
            if (selected.Count > 0)
            {
                await ExportFileListAsync(selected);
            }
        }

        private async void TopFileDelete_Click(object sender, RoutedEventArgs e)
        {
            var selected = TopFilesGrid.SelectedItems.OfType<AndroidFileItem>().ToList();
            if (selected.Count > 0)
            {
                await DeleteFileListAsync(selected);
            }
        }

        private void TopFileCopyName_Click(object sender, RoutedEventArgs e)
        {
            var item = TopFilesGrid.SelectedItem as AndroidFileItem;
            if (item != null && !string.IsNullOrEmpty(item.Name))
            {
                Clipboard.SetText(item.Name);
                StatusBarStatusText.Text = "Copied";
            }
        }

        private void TopFileCopyPath_Click(object sender, RoutedEventArgs e)
        {
            var item = TopFilesGrid.SelectedItem as AndroidFileItem;
            if (item != null)
            {
                Clipboard.SetText(string.Format("{0}\\{1}", item.DirectoryPath, item.Name));
                StatusBarStatusText.Text = "Copied";
            }
        }

        private async void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
        {
            await RefreshDevicesAsync();
        }

        private async void DeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _isPopulatingCombo || _isBusy) return;
            var selectedItem = DeviceComboBox.SelectedItem as ComboBoxItem;
            if (selectedItem != null && selectedItem.Tag != null)
            {
                var dev = selectedItem.Tag as AndroidDevice;
                if (dev != null && dev != _selectedDevice)
                {
                    _selectedDevice = dev;
                    if (SearchBox != null) SearchBox.Text = "";

                    if (_selectedDevice.IsLocked)
                    {
                        _allDiscoveredFiles.Clear();
                        _currentCategoryFiles.Clear();
                        UpdateConnectionUI(false, _selectedDevice.Name);
                        StatusBarStatusText.Text = "Unlock phone • File Transfer";
                    }
                    else
                    {
                        SetBusy(true);
                        try
                        {
                            UpdateConnectionUI(true, null);
                            await ScanSelectedDeviceInternalAsync();
                        }
                        finally
                        {
                            SetBusy(false);
                        }
                    }
                }
            }
        }

        private void CopyFileName_Click(object sender, RoutedEventArgs e)
        {
            var item = FilesDataGrid.SelectedItem as AndroidFileItem;
            if (item != null && !string.IsNullOrEmpty(item.Name))
            {
                Clipboard.SetText(item.Name);
                StatusBarStatusText.Text = "Copied";
            }
        }

        private void CopyFilePath_Click(object sender, RoutedEventArgs e)
        {
            var item = FilesDataGrid.SelectedItem as AndroidFileItem;
            if (item != null)
            {
                Clipboard.SetText(string.Format("{0}\\{1}", item.DirectoryPath, item.Name));
                StatusBarStatusText.Text = "Copied";
            }
        }

        private void AboutButton_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                this,
                "Pigsty v1.0.4\nAndroid MTP Storage Manager\n\nhttps://github.com/graythalon/pigsty",
                "Pigsty",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
