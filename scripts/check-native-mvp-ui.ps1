param([ValidateSet('Safety','Inspect','Screenshot','Invoke','Value','Focus')][string]$Mode='Safety',[int]$AppProcessId=0,[string]$WindowName='',[string]$ControlName='',[string]$Text='',[string]$Output='',[string]$ExpectedExecutablePath='')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class MvpNativeUI {
 public delegate bool E(IntPtr h,IntPtr p);
 [StructLayout(LayoutKind.Sequential)] struct L {public uint n,t;}
 [StructLayout(LayoutKind.Sequential)] public struct R {public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref L i);
 public static uint Idle(){var i=new L{n=8};GetLastInputInfo(ref i);return unchecked((uint)Environment.TickCount-i.t);}
 [DllImport("user32.dll")] static extern bool EnumWindows(E f,IntPtr p);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out R r);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 public static string[] Windows(){var a=new List<string>();EnumWindows((h,p)=>{var t=new StringBuilder(1024);var c=new StringBuilder(256);GetWindowText(h,t,t.Capacity);GetClassName(h,c,c.Capacity);uint id;GetWindowThreadProcessId(h,out id);a.Add(h.ToInt64()+"\t"+id+"\t"+IsWindowVisible(h)+"\t"+c+"\t"+t);return true;},IntPtr.Zero);return a.ToArray();}
}
'@
[MvpNativeUI]::SetProcessDpiAwarenessContext([IntPtr](-4))|Out-Null
$zoom=@(Get-Process -Name Zoom -ErrorAction SilentlyContinue|Select-Object -ExpandProperty Id)
$windows=@([MvpNativeUI]::Windows()|ForEach-Object{$v=$_ -split "`t",5;[pscustomobject]@{Handle=[long]$v[0];ProcessId=[int]$v[1];Visible=($v[2] -eq 'True');Class=$v[3];Title=$v[4]}})
$meetings=@($windows|Where-Object{$_.Visible -and (($zoom -contains $_.ProcessId -and $_.Class -match 'ZPActiveSpeakerWndClass|ZPFloatVideoWndClass|ZPContentViewWndClass') -or $_.Title -match '^(Meet - |Zoom Meeting|Meeting Controls|Microsoft Teams Meeting|Webex Meeting)')})
$idle=[MvpNativeUI]::Idle()
if($Mode -eq 'Safety'){[pscustomobject]@{ObservedAt=[DateTimeOffset]::Now.ToString('o');PhysicalIdleMs=$idle;ActiveMeetingIndicators=$meetings.Count;OwnWindows=@($windows|Where-Object{$_.ProcessId -eq $AppProcessId})}|ConvertTo-Json -Depth 5;exit}
if($AppProcessId -le 0){throw 'Own app process required'}
$process=Get-Process -Id $AppProcessId
if($process.ProcessName -ne 'OpenClicky.App'){throw 'Not the expected app'}
if(!$ExpectedExecutablePath -or ![string]::Equals([IO.Path]::GetFullPath($process.Path),[IO.Path]::GetFullPath($ExpectedExecutablePath),[StringComparison]::OrdinalIgnoreCase)){throw 'Process is not the exact staged executable'}
$wins=@($windows|Where-Object{$_.ProcessId -eq $AppProcessId -and $_.Visible -and (!$WindowName -or $_.Title -eq $WindowName)})
if(!$wins.Count){throw 'Requested own window not found'}
if($Mode -ne 'Inspect' -and ($idle -lt 60000 -or $meetings.Count)){throw 'Desktop active or meeting indicators detected; no interaction'}
if($Mode -eq 'Inspect'){
 $rows=@();foreach($win in $wins){$root=[System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$win.Handle);$all=$root.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition);$items=@();foreach($e in $all){try{$c=$e.Current;if($c.Name -or $c.ControlType.ProgrammaticName -match 'Edit|ComboBox|CheckBox'){$value=$null;if(!$c.IsPassword){$p=$null;if($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)){$value=$p.Current.Value}};$items+=@{Name=$c.Name;Type=$c.ControlType.ProgrammaticName;Enabled=$c.IsEnabled;Offscreen=$c.IsOffscreen;Value=$value;Bounds=$c.BoundingRectangle.ToString()}}}catch{}};$rows+=@{Window=$win.Title;Handle=$win.Handle;Elements=$items}};$rows|ConvertTo-Json -Depth 6;exit
}
if($wins.Count -ne 1){throw 'Ambiguous own window'}
$win=$wins[0];$hwnd=[IntPtr]$win.Handle
if($Mode -eq 'Focus'){[MvpNativeUI]::SetForegroundWindow($hwnd)|Out-Null;[pscustomobject]@{ForegroundHandle=[MvpNativeUI]::GetForegroundWindow().ToInt64();Expected=$win.Handle}|ConvertTo-Json;exit}
if($Mode -eq 'Screenshot'){if([MvpNativeUI]::GetForegroundWindow() -ne $hwnd){throw 'Own window is not foreground; not capturing other content'};$r=New-Object MvpNativeUI+R;[MvpNativeUI]::GetWindowRect($hwnd,[ref]$r)|Out-Null;$bmp=New-Object System.Drawing.Bitmap(($r.Right-$r.Left),($r.Bottom-$r.Top));$g=[System.Drawing.Graphics]::FromImage($bmp);try{$g.CopyFromScreen($r.Left,$r.Top,0,0,$bmp.Size);$bmp.Save($Output,[System.Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$bmp.Dispose()};Write-Output $Output;exit}
$allowed=@('New workspace','Create','Cancel','New tab','Go','Back','Forward','Reload','Refresh sources','Refresh library')
if($Mode -eq 'Invoke' -and $ControlName -notin $allowed){throw 'Action outside non-recording UI checks'}
if($Mode -eq 'Value' -and $ControlName -notin @('Workspace name','Address')){throw 'Field outside browser fixture checks'}
$root=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd);$condition=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$ControlName);$matches=$root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)
$targets=@($matches|Where-Object{$_.Current.IsEnabled -and !$_.Current.IsOffscreen -and (($Mode -eq 'Invoke' -and $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button) -or ($Mode -eq 'Value' -and $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Edit))})
if($targets.Count -ne 1){throw 'Control missing or ambiguous'}
$target=$targets[0]
if($Mode -eq 'Invoke'){([System.Windows.Automation.InvokePattern]$target.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()}elseif($Mode -eq 'Value'){if($target.Current.IsPassword){throw 'Secret entry prohibited'};([System.Windows.Automation.ValuePattern]$target.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).SetValue($Text)}
Write-Output 'Action dispatched; inspect a fresh native snapshot to confirm.'
