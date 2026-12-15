using System;
using System.Runtime.InteropServices;

namespace Pigsty.Services
{
    internal static class NativeShellHelper
    {
        private static readonly Guid ClsidFileOperation = new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");
        private static readonly Guid IidIShellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");

        private const uint FOF_SILENT = 0x0004;
        private const uint FOF_NOCONFIRMATION = 0x0010;
        private const uint FOF_NOERRORUI = 0x0400;
        private const uint FOFX_EARLYFAILURE = 0x00100000;

        [ComImport]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [ComImport]
        [Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperation
        {
            void Advise(IntPtr pfops, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOperationFlags(uint dwOperationFlags);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string pszMessage);
            void SetProgressDialog(IntPtr popd);
            void SetProperties(IntPtr pproparray);
            void SetOwnerWindow(IntPtr hwndOwner);
            void ApplyPropertiesToItem(IShellItem psiItem);
            void ApplyPropertiesToItems([MarshalAs(UnmanagedType.IUnknown)] object punkItems);
            void RenameItem(IShellItem psiItem, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName, IntPtr pfopsItem);
            void RenameItems([MarshalAs(UnmanagedType.IUnknown)] object pUnkItems, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName);
            void MoveItem(IShellItem psiItem, IShellItem psiDestinationFolder, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName, IntPtr pfopsItem);
            void MoveItems([MarshalAs(UnmanagedType.IUnknown)] object punkItems, IShellItem psiDestinationFolder);
            void CopyItem(IShellItem psiItem, IShellItem psiDestinationFolder, [MarshalAs(UnmanagedType.LPWStr)] string pszCopyName, IntPtr pfopsItem);
            void CopyItems([MarshalAs(UnmanagedType.IUnknown)] object punkItems, IShellItem psiDestinationFolder);
            void DeleteItem(IShellItem psiItem, IntPtr pfopsItem);
            void DeleteItems([MarshalAs(UnmanagedType.IUnknown)] object punkItems);
            void NewItem(IShellItem psiDestinationFolder, uint dwFileAttributes, [MarshalAs(UnmanagedType.LPWStr)] string pszName, [MarshalAs(UnmanagedType.LPWStr)] string pszTemplateName, IntPtr pfopsItem);
            void PerformOperations();
            void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool pfAnyOperationsAborted);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            out IShellItem ppv);

        /// <summary>
        /// Silently deletes a Shell item (including MTP/WPD parsing paths) via IFileOperation
        /// with no confirmation popup spam. Returns true if deletion completed cleanly.
        /// </summary>
        public static bool TrySilentDeleteByParsingPath(string parsingPath)
        {
            if (string.IsNullOrWhiteSpace(parsingPath)) return false;

            IShellItem shellItem = null;
            IFileOperation fileOp = null;

            try
            {
                int hr = SHCreateItemFromParsingName(parsingPath, IntPtr.Zero, IidIShellItem, out shellItem);
                if (hr != 0 || shellItem == null) return false;

                Type opType = Type.GetTypeFromCLSID(ClsidFileOperation);
                if (opType == null) return false;

                fileOp = (IFileOperation)Activator.CreateInstance(opType);
                fileOp.SetOperationFlags(FOF_SILENT | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOFX_EARLYFAILURE);
                fileOp.DeleteItem(shellItem, IntPtr.Zero);
                fileOp.PerformOperations();

                bool aborted;
                fileOp.GetAnyOperationsAborted(out aborted);
                return !aborted;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (fileOp != null)
                {
                    try { Marshal.FinalReleaseComObject(fileOp); } catch { }
                }
                if (shellItem != null)
                {
                    try { Marshal.FinalReleaseComObject(shellItem); } catch { }
                }
            }
        }
    }
}
