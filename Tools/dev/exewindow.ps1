# Screenshot of the running Windows build, optionally after a click or key at a point inside its window.
# Coordinates are pixels from the top-left of the window's client area.
param([Parameter(Mandatory)][string]$Out, [int]$X = -1, [int]$Y = -1, [string]$Keys = "", [int]$WaitSeconds = 3)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr e);
}
'@
[void][Win]::SetProcessDPIAware()
$game = Get-Process -Name "Last Ember" -ErrorAction Stop | Select-Object -First 1
$h = $game.MainWindowHandle
# An Alt tap lets a background process take the foreground.
[Win]::keybd_event(0x12, 0, 0, [IntPtr]::Zero); [Win]::keybd_event(0x12, 0, 2, [IntPtr]::Zero)
[void][Win]::SetForegroundWindow($h)
Start-Sleep -Milliseconds 700
if ([Win]::GetForegroundWindow() -ne $h) { "game window is not in front, nothing sent"; exit 1 }
$r = New-Object Win+RECT; [void][Win]::GetClientRect($h, [ref]$r)
$p = New-Object Win+POINT; [void][Win]::ClientToScreen($h, [ref]$p)
if ($X -ge 0) {
    [void][Win]::SetCursorPos($p.X + $X, $p.Y + $Y); Start-Sleep -Milliseconds 400
    [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 120
    [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
}
if ($Keys) { [System.Windows.Forms.SendKeys]::SendWait($Keys) }
Start-Sleep -Seconds $WaitSeconds
$bmp = New-Object System.Drawing.Bitmap ($r.R, $r.B)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($p.X, $p.Y, 0, 0, $bmp.Size)
$bmp.Save($Out); $g.Dispose(); $bmp.Dispose()
"saved $Out ($($r.R)x$($r.B)) responding=$($game.Responding)"
