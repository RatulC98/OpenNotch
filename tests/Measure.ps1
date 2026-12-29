param([Parameter(Mandatory)][int]$ProcessId,[int]$WarmupSeconds=300,[int]$DurationSeconds=600,[int]$IntervalSeconds=10,[string]$Output='OpenNotch-samples.csv')
$ErrorActionPreference='Stop'
if($IntervalSeconds -lt 1 -or $DurationSeconds -lt 1 -or $WarmupSeconds -lt 0){throw 'Invalid duration'}
$p=Get-Process -Id $ProcessId
if($p.ProcessName -ne 'OpenNotch'){throw 'Choose the OpenNotch process'}
if(Test-Path $Output){throw 'Choose a new output filename'}
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiCounts {
 [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr p, uint kind);
}
'@
$clock=[Diagnostics.Stopwatch]::StartNew()
$before=$p.CPU
$time=0
$limit=$WarmupSeconds+$DurationSeconds
for($next=0;$next -le $limit;$next+=$IntervalSeconds){
    $sleep=$next-$clock.Elapsed.TotalSeconds
    if($sleep -gt 0){Start-Sleep -Milliseconds ([int]($sleep*1000))}
    $p.Refresh()
    if($p.HasExited){throw 'OpenNotch stopped during the sample'}
    $now=$clock.Elapsed.TotalSeconds
    $cpu=$p.CPU
    $pct=if($time -gt 0){100*($cpu-$before)/(($now-$time)*[Environment]::ProcessorCount)}else{0}
    [PSCustomObject]@{
      Seconds=[math]::Round($now,2)
      Phase=if($next -le $WarmupSeconds){'Warmup'}else{'Measure'}
      WorkingMiB=[math]::Round($p.WorkingSet64/1MB,2)
      PrivateMiB=[math]::Round($p.PrivateMemorySize64/1MB,2)
      MachineCPU=[math]::Round($pct,4)
      Handles=$p.HandleCount
      GDI=[UiCounts]::GetGuiResources($p.Handle,0)
      USER=[UiCounts]::GetGuiResources($p.Handle,1)
    } | Export-Csv -Path $Output -Append
    $before=$cpu
    $time=$now
}
$measured=Import-Csv $Output|Where-Object Phase -eq Measure
foreach($prop in 'WorkingMiB','PrivateMiB','MachineCPU','Handles','GDI','USER'){
 $measured|Measure-Object -Property $prop -Average -Minimum -Maximum|Select-Object Property,Average,Minimum,Maximum
}

