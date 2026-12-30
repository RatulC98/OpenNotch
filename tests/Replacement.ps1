param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference="Stop"
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class TaskbarCheck {
    [DllImport("user32.dll")] public static extern IntPtr FindWindowW([MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr title);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
}
"@
$bar=[TaskbarCheck]::FindWindowW("Shell_TrayWnd",0)
if(![TaskbarCheck]::IsWindowVisible($bar)){throw "Requires a visible Windows taskbar"}
try {
    $p=Start-Process -FilePath $Executable -WindowStyle Hidden -ArgumentList '--test-replacement' -PassThru
    if(!$p.WaitForExit(50000)){throw 'Replacement test timed out'}
    if($p.ExitCode){throw "Replacement test failed ($($p.ExitCode))"}
    for($i=0;$i -lt 40 -and ![TaskbarCheck]::IsWindowVisible($bar);$i++){Start-Sleep -Milliseconds 100}
    if(![TaskbarCheck]::IsWindowVisible($bar)){throw 'Guard did not restore Windows taskbar'}
    'PASS Guard termination, heartbeat loss, restore command, trial timeout, Windows taskbar hidden, edge reclaimed, restored on disable and unexpected exit'
} finally {
    if(![TaskbarCheck]::IsWindowVisible($bar)){[void][TaskbarCheck]::ShowWindowAsync($bar,8)}
}
