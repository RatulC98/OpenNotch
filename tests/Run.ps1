$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$out=Join-Path $root 'src/bin/smoke'
dotnet build (Join-Path $root 'src/OpenNotch.csproj') -p:Smoke=true -c Release -o $out
if($LASTEXITCODE){throw 'Smoke test build failed.'}
$p=Start-Process -FilePath (Join-Path $out 'OpenNotch.exe') -WindowStyle Hidden -WorkingDirectory $out -ArgumentList '--probe','--motion' -PassThru
if(!$p.WaitForExit(240000)){throw 'Smoke test timed out.'}
Get-Content (Join-Path $out 'checks.txt')
if($p.ExitCode){throw "OpenNotch test failed ($($p.ExitCode))."}
