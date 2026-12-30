using System;
using System.Runtime.InteropServices;
using System.Text;

namespace TaskbarSearch
{
    internal static class EverythingApi
    {
        public const int ErrorOk = 0;
        public const int ErrorIpc = 2;

        public const uint RequestFileName = 0x00000001;
        public const uint RequestPath = 0x00000002;
        public const uint RequestFullPath = 0x00000004;
        public const uint RequestSize = 0x00000010;
        public const uint RequestDateModified = 0x00000040;
        public const uint RequestAttributes = 0x00000100;

        [DllImport("Everything64.dll", CharSet = CharSet.Unicode)]
        public static extern void Everything_SetSearchW(string lpSearchString);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetMatchPath(bool bEnable);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetMatchCase(bool bEnable);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetMatchWholeWord(bool bEnable);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetRegex(bool bEnable);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetMax(uint dwMax);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetOffset(uint dwOffset);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetSort(uint dwSortType);

        [DllImport("Everything64.dll")]
        public static extern void Everything_SetRequestFlags(uint dwRequestFlags);

        [DllImport("Everything64.dll")]
        public static extern uint Everything_GetLastError();

        [DllImport("Everything64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Everything_QueryW(bool bWait);

        [DllImport("Everything64.dll")]
        public static extern uint Everything_GetNumResults();

        [DllImport("Everything64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Everything_IsFolderResult(uint nIndex);

        [DllImport("Everything64.dll", CharSet = CharSet.Unicode)]
        public static extern uint Everything_GetResultFullPathNameW(uint nIndex, StringBuilder lpString, uint nMaxCount);

        [DllImport("Everything64.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr Everything_GetResultFileName(uint nIndex);

        [DllImport("Everything64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Everything_GetResultSize(uint nIndex, out long lpFileSize);

        [DllImport("Everything64.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Everything_GetResultDateModified(uint nIndex, out long lpFileTime);

        [DllImport("Everything64.dll")]
        public static extern void Everything_Reset();
    }
}
