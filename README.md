# Pigsty - Android Storage Manager for Windows

[![License: MIT](https://img.shields.io/badge/License-MIT%20Freeware-blue.svg)](LICENSE)
[![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6.svg)]()
[![Developer Options](https://img.shields.io/badge/Developer%20Options-Not%20Required-10B981.svg)]()
[![Latest Release](https://img.shields.io/github/v/release/graythalon/pigsty?color=3B82F6)](https://github.com/graythalon/pigsty/releases/latest)

**Pigsty** is a lightweight, portable Windows freeware app for organizing, inspecting, exporting, importing, and cleaning up Android device storage over USB - with zero Developer Options, zero ADB, and zero installation required.

It talks directly to Android phones and tablets over Windows' built-in **MTP / WPD (Windows Portable Devices)** protocol, automatically categorizes files by type, and gives you a calm, restrained dark interface without flashy colors or clutter.

---

## Download

Get the latest standalone single executable from the **[GitHub Releases](https://github.com/graythalon/pigsty/releases/latest)** page:

- **`Pigsty.exe`** - Single portable Windows executable (~220 KB). No installer, no admin rights, no external dependencies. Double-click to run.
- **`Pigsty-v1.0.4-Windows.zip`** - Portable executable bundled with optional `install.bat` / `uninstall.bat` scripts for Start Menu and Desktop shortcuts.
- **`SHA256SUMS.txt`** - SHA-256 verification hashes for all release binaries.

### Requirements
- Windows 10 or Windows 11 (64-bit or 32-bit)
- .NET Framework 4.7.2 or later (included with Windows 10/11)
- Standard USB data cable (no Android SDK, ADB, or Developer Options needed)

---

## How to Use

### Step 1 - Connect your Android phone via USB

1. Download and open `Pigsty.exe`.
2. Plug your Android device into your PC using a USB data cable.
3. Unlock your phone screen, swipe down the USB notification, and select **File Transfer (MTP)**.
4. Click **Scan** (or press `F5`). If your phone is plugged in while still locked, Pigsty will prompt you to unlock it and enable File Transfer.

![Step 1 - Connect Android via USB and select File Transfer (MTP)](docs/images/01-connect.png)

---

### Step 2 - Review categorized storage on the Overview dashboard

Once connected, Pigsty indexes your device storage and presents a clear overview:

- **Proportional Storage Bar (1):** Displays used vs. free space across file categories. Hover over any colored segment to view its exact size.
- **Category Sidebar (2):** Quickly switch between Overview, Photos, Videos, Audio, Docs, APKs, Downloads, Archives, Large (> 50 MB), and All files.
- **Summary Cards (3):** Click **Media**, **APKs**, **Large**, or **Downloads** to jump directly to that category.
- **Largest Files (4):** Lists the top 10 largest files taking up space on your phone. Right-click any row to export, delete, or copy its path.

![Step 2 - Inspect categorized storage usage and biggest files on the Overview dashboard](docs/images/02-overview.png)

---

### Step 3 - Browse, filter, export, import, and delete files

Open any category from the sidebar to manage individual or batched files:

- **Multi-Select (1):** Check rows individually, use the tri-state header checkbox, or press `Ctrl+A` to select all visible items.
- **Export & Import (2):** Click **Export** to copy selected files to a PC folder, or click **Import** (or drag and drop files anywhere onto the Pigsty window) to send files from your PC to your phone.
- **Safe Delete (3):** Click **Delete** (or press `Delete`) to permanently free up space on the phone after explicit confirmation.
- **Filter & Sort (4):** Press `Ctrl+F` to filter instantly by file name or folder path, or sort by Name, Size, or Date (either from the dropdown or by clicking any column header).

![Step 3 - Filter, select, export to PC, import from PC, or safely delete files](docs/images/03-manage-files.png)

---

### Step 4 - Choose folders, monitor progress, and delete safely

Every transfer and deletion is handled through clean, focused dialogs:

- **Import Destination Picker (1):** Choose whether imported files go into `Download`, `DCIM`, `Pictures`, `Movies`, `Music`, or `Documents` (defaults automatically based on your active category).
- **Cancellable Progress (2):** Watch real-time file-by-file progress and click **Cancel** at any time to stop cleanly.
- **Safe Delete Guard (3):** Displays the exact file count and total size before removing anything, and strictly blocks protected Android system paths.

![Step 4 - Import destination picker, cancellable progress, and safe delete confirmation](docs/images/04-transfers-safety.png)

---

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `F5` | Scan connected USB devices |
| `Ctrl + F` | Focus file filter box |
| `Ctrl + A` | Select all files in current view |
| `Delete` | Delete selected files (with confirmation) |
| `Esc` | Clear filter text or clear selection |

---

## Key Features & Safety

- **Zero Developer Options:** Uses native Windows Portable Devices (MTP / WPD) over USB - no USB Debugging, no ADB drivers, no phone rooting.
- **Smart Storage Categorization:** Groups storage into Photos, Videos, Audio, Docs, APKs, Downloads, Archives, and Large Files (> 50 MB).
- **Protected System Folder Guard:** Refuses to delete folders or files inside `\Android\data`, `\Android\obb`, `\system`, `\vendor`, `\boot`, `\recovery`, and similar protected paths.
- **No Silent Overwrites:** Exports and imports use Windows Shell collision renaming (`FOF_RENAMEONCOLLISION`) and filename sanitization so duplicate or invalid Android filenames never silently overwrite existing PC files.
- **Silent Batch Deletion:** Uses native Windows `IFileOperation` COM interop so deleting multiple confirmed files does not trigger per-file Explorer popups.
- **Standard User Permissions (`asInvoker`):** Runs completely unprivileged with High-DPI (`PerMonitorV2`) support and a native Windows 10/11 dark title bar.

---

## Building from Source

Pigsty has zero external NuGet dependencies and compiles directly with the MSBuild included in Windows .NET Framework:

```powershell
.\build.ps1
```

Or using Command Prompt:

```cmd
build.bat
```

Output artifacts are written to `release/`:
- `release/Pigsty.exe` - Single portable executable
- `release/Pigsty-v1.0.4-Windows.zip` - Bundled release archive
- `release/SHA256SUMS.txt` - SHA-256 checksums

---

## Git Branches

- **`main`** - Stable, tagged production releases.
- **`dev`** - Active development branch merged into `main` for each release.

---

## Project Structure

```text
Pigsty/
├── LICENSE
├── README.md
├── build.bat
├── build.ps1
├── install.bat
├── uninstall.bat
├── docs/
│   └── images/
│       ├── 01-connect.png
│       ├── 02-overview.png
│       ├── 03-manage-files.png
│       └── 04-transfers-safety.png
├── release/
│   ├── Pigsty.exe
│   ├── Pigsty-v1.0.4-Windows.zip
│   └── SHA256SUMS.txt
└── src/
    ├── Pigsty.csproj
    ├── app.ico
    ├── app.manifest
    ├── App.xaml / App.xaml.cs
    ├── MainWindow.xaml / MainWindow.xaml.cs
    ├── Models/
    │   ├── AndroidDevice.cs
    │   ├── AndroidFileItem.cs
    │   ├── StorageCategory.cs
    │   └── StorageStats.cs
    ├── Services/
    │   ├── IMtpDeviceService.cs
    │   ├── NativeShellHelper.cs
    │   └── ShellMtpDeviceService.cs
    ├── Helpers/
    │   ├── FileFormatHelper.cs
    │   ├── PathSanitizer.cs
    │   ├── ResourceLookupConverter.cs
    │   ├── SizeFormatter.cs
    │   └── WindowChromeHelper.cs
    └── UI/
        ├── Icons.xaml
        ├── Styles.xaml
        ├── ConfirmDialog.xaml / .cs
        ├── ImportDialog.xaml / .cs
        └── ProgressDialog.xaml / .cs
```

---

## License

Licensed under the **MIT License**. See [LICENSE](LICENSE) for details.
