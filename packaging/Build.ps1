# PowerShell 7 and .NET SDK 10, Windows x64
param([Parameter(Mandatory)][string]$Tools,
      [Parameter(Mandatory)][string]$Destination,
      [string]$CertificateThumbprint)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$project=Join-Path $root 'src/OpenNotch.csproj'
foreach($name in 'makeappx.exe','signtool.exe'){
    if(!(Test-Path (Join-Path $Tools $name))){throw "Missing $name in SDK tools"}
}
$build=(New-Item -Type Directory -Path (Join-Path $root ("src/bin/package-"+[guid]::NewGuid().ToString('N'))) -Force).FullName
dotnet restore $project --locked-mode --configfile "$root/NuGet.Config"
if($LASTEXITCODE){throw 'Locked restore failed'}
dotnet publish $project --no-restore -c Release -p:Smoke=false -o $build
if($LASTEXITCODE){throw 'Release build failed'}
Copy-Item -LiteralPath "$PSScriptRoot/Notices" -Destination $build -Recurse
& "$PSScriptRoot/Package.ps1" -Release $build -Destination $Destination -Tools $Tools -CertificateThumbprint $CertificateThumbprint
