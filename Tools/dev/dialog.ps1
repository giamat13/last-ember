# Answers a modal Unity dialog that blocks the CLI, e.g. -Title "modified externally" -Button Reload.
param([Parameter(Mandatory)][string]$Title, [Parameter(Mandatory)][string]$Button)
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public class UnityDialog {
    delegate bool P(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, P p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    static string Text(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
    public static string Click(string title, string button) {
        string result = "no dialog found";
        EnumWindows((h, l) => {
            if (!Text(h).Contains(title)) return true;
            result = "dialog found, buttons:";
            EnumChildWindows(h, (c, x) => {
                var t = Text(c).Replace("&", "");
                if (t.Length > 0) result += " [" + t + "]";
                if (t == button) { PostMessage(c, 0x00F5, IntPtr.Zero, IntPtr.Zero); result += " -> clicked"; }
                return true;
            }, IntPtr.Zero);
            return false;
        }, IntPtr.Zero);
        return result;
    }
}
'@
[UnityDialog]::Click($Title, $Button)
