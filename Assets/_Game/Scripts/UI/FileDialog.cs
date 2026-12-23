using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>The system's own "Open" and "Save as" windows (Windows, Mac, Android).</summary>
    public static class FileDialog
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // Android gives no path to the chosen file, so FilePicker.java copies it from or to this folder.
        private const int Waiting = 0, Done = 1, Failed = 3; // as in FilePicker.java
        private static string Folder => Path.Combine(UnityEngine.Application.temporaryCachePath, "files");

        /// <summary>Asks for a file and reads it. Null when the player cancels.</summary>
        public static Task<SaveResult?> Open(string title, string extension, Func<string, SaveResult> read) => Pick(async picker =>
        {
            int state = await Run(picker, "open", Folder);
            return state == Done ? read(picker.GetStatic<string>("path")) : state == Failed ? SaveResult.Failed : null;
        });

        /// <summary>Asks where to save and writes the file there. Null when the player cancels.</summary>
        public static Task<SaveResult?> Save(string title, string extension, string suggestedName, Func<string, SaveResult> write) => Pick(async picker =>
        {
            string path = Path.Combine(Folder, suggestedName);
            var written = write(path);
            if (written != SaveResult.Ok) return written;
            int state = await Run(picker, "save", path);
            return state == Done ? SaveResult.Ok : state == Failed ? SaveResult.Failed : null;
        });

        private static async Task<SaveResult?> Pick(Func<UnityEngine.AndroidJavaClass, Task<SaveResult?>> work)
        {
            try
            {
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true); // the copy of the last time
                Directory.CreateDirectory(Folder);
                using var picker = new UnityEngine.AndroidJavaClass("com.giamat13.lastember.FilePicker");
                return await work(picker);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"File picker failed: {e}");
                return SaveResult.Failed;
            }
        }

        private static async Task<int> Run(UnityEngine.AndroidJavaClass picker, string method, string path)
        {
            picker.CallStatic(method, UnityEngine.Android.AndroidApplication.currentActivity, path);
            int state;
            while ((state = picker.GetStatic<int>("state")) == Waiting) await Task.Yield();
            return state;
        }
#else
        /// <summary>Asks for a file and reads it. Null when the player cancels.</summary>
        public static Task<SaveResult?> Open(string title, string extension, Func<string, SaveResult> read) =>
            Task.FromResult(AskOpen(title, extension) is { } path ? read(path) : (SaveResult?)null);

        /// <summary>Asks where to save and writes the file there. Null when the player cancels.</summary>
        public static Task<SaveResult?> Save(string title, string extension, string suggestedName, Func<string, SaveResult> write) =>
            Task.FromResult(AskSave(title, extension, suggestedName) is { } path ? write(path) : (SaveResult?)null);
#endif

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

        private static string AskOpen(string title, string extension) =>
            Show(title, extension, "", Explorer | NoChangeDir | PathMustExist | FileMustExist, false);

        private static string AskSave(string title, string extension, string suggestedName) =>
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
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        // The Mac windows come from osascript; title and name go in as arguments so quotes can't break the script.
        private static string AskOpen(string title, string extension) =>
            Run("on run argv\nPOSIX path of (choose file with prompt item 1 of argv)\nend run", title);

        private static string AskSave(string title, string extension, string suggestedName) =>
            Run("on run argv\nPOSIX path of (choose file name with prompt item 1 of argv default name item 2 of argv)\nend run",
                title, suggestedName);

        private static string Run(string script, params string[] args)
        {
            var start = new System.Diagnostics.ProcessStartInfo("/usr/bin/osascript")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            start.ArgumentList.Add("-e");
            start.ArgumentList.Add(script);
            foreach (string a in args) start.ArgumentList.Add(a);
            using var process = System.Diagnostics.Process.Start(start);
            string path = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 && path.Length > 0 ? path : null;   // cancel = exit code 1
        }
#elif !UNITY_ANDROID
        private static string AskOpen(string title, string extension) => null;
        private static string AskSave(string title, string extension, string suggestedName) => null;
#endif
    }
}
