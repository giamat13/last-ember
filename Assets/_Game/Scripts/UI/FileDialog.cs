using System;
using System.IO;
using System.Runtime.InteropServices;

namespace LastEmber.UI
{
    /// <summary>The Windows "Open" and "Save as" windows. Return null when the player cancels.</summary>
    public static class FileDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int structSize;
            public IntPtr owner;
            public IntPtr instance;
            public string filter;
            public string customFilter;
            public int maxCustomFilter;
            public int filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public string initialDir;
            public string title;
            public int flags;
            public short fileOffset;
            public short fileExtension;
            public string defaultExtension;
            public IntPtr customData;
            public IntPtr hook;
            public IntPtr templateName;
            public IntPtr reserved;
            public int reservedValue;
            public int flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
        private static extern bool GetOpenFileName(ref OpenFileName ofn);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetSaveFileNameW")]
        private static extern bool GetSaveFileName(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private const int OverwritePrompt = 0x2, NoChangeDir = 0x8, PathMustExist = 0x800, FileMustExist = 0x1000, Explorer = 0x80000;
        private const int MaxPath = 1024;

        public static string Open(string title, string extension) =>
            Show(title, extension, "", Explorer | NoChangeDir | PathMustExist | FileMustExist, false);

        public static string Save(string title, string extension, string suggestedName) =>
            Show(title, extension, suggestedName, Explorer | NoChangeDir | PathMustExist | OverwritePrompt, true);

        private static string Show(string title, string extension, string suggestedName, int flags, bool saving)
        {
            var buffer = Marshal.AllocHGlobal(MaxPath * sizeof(char));
            try
            {
                var chars = new char[MaxPath];
                suggestedName.CopyTo(0, chars, 0, Math.Min(suggestedName.Length, MaxPath - 1));
                Marshal.Copy(chars, 0, buffer, MaxPath);

                var ofn = new OpenFileName
                {
                    owner = GetActiveWindow(),
                    filter = $"Last Ember save (*.{extension})\0*.{extension}\0All files\0*.*\0\0",
                    filterIndex = 1,
                    file = buffer,
                    maxFile = MaxPath,
                    initialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    title = title,
                    flags = flags,
                    defaultExtension = extension,
                };
                ofn.structSize = Marshal.SizeOf(ofn);
                bool chosen = saving ? GetSaveFileName(ref ofn) : GetOpenFileName(ref ofn);
                return chosen ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
#else
        public static string Open(string title, string extension) => null;
        public static string Save(string title, string extension, string suggestedName) => null;
#endif
    }
}
