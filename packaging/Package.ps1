param(
 [Parameter(Mandatory)][string]$Release,
 [Parameter(Mandatory)][string]$Destination,
 [Parameter(Mandatory)][string]$Tools,
 [string]$CertificateThumbprint
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path $Release).Path
$bin=(Resolve-Path $Tools).Path
if(!(Test-Path "$src/OpenNotch.runtimeconfig.json")){throw 'Supply a complete published folder'}
$out=(New-Item -ItemType Directory -Force $Destination).FullName
$id="OpenNotch-$((Get-Item "$src/OpenNotch.exe").VersionInfo.ProductVersion.Split('+')[0])-win-x64"
$zip=Join-Path $out "$id.zip"
$msix=Join-Path $out "$id.msix"
if((Test-Path $zip) -or (Test-Path $msix)){throw 'Choose an empty destination'}
$stage=Join-Path $out ("build-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory "$stage/payload/Assets"|Out-Null
if(Get-ChildItem $src -File -Recurse -Filter *.pdb){throw "Use a clean Release publish without .pdb files"}
Get-ChildItem $src|Copy-Item -Destination "$stage/payload" -Recurse
[xml]$manifest=Get-Content "$PSScriptRoot/AppxManifest.xml" -Raw
if($manifest.Package.Identity.Version -ne (Get-Item "$src/OpenNotch.exe").VersionInfo.FileVersion){throw 'App and manifest versions differ'}
if($CertificateThumbprint){
 if($CertificateThumbprint -notmatch '^[a-fA-F0-9]{40}$'){throw 'Invalid certificate identifier'}
 $cert=Get-Item "Cert:/CurrentUser/My/$CertificateThumbprint"
 if(!$cert.HasPrivateKey){throw 'The signing key is unavailable'}
 $manifest.Package.Identity.Publisher=$cert.Subject
 $manifest.Package.Identity.Name='OpenNotch.Desktop'
}
$manifest.Save("$stage/payload/AppxManifest.xml")
Add-Type -AssemblyName System.Drawing
foreach($item in @{Store=50;Tile=150;Icon=44}.GetEnumerator()){
 $n=$item.Value
 $img=[Drawing.Bitmap]::new($n,$n)
 $g=[Drawing.Graphics]::FromImage($img)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform($n/64.0,$n/64.0)
 $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#10151C'))
 $g.FillEllipse($brush,1,1,62,62)
 $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#74F1C4'),6)
 $pen.StartCap='Round';$pen.EndCap='Round'
 for($k=0;$k -lt 4;$k++){$x=17+10*$k;$h=@(6,16,10,4)[$k];$g.DrawLine($pen,$x,(32-$h),$x,(32+$h))}
 $img.Save("$stage/payload/Assets/$($item.Key).png",[Drawing.Imaging.ImageFormat]::Png)
 $g.Dispose();$img.Dispose();$pen.Dispose();$brush.Dispose()
}
& "$bin/makeappx.exe" pack /d "$stage/payload" /p $msix /o | Tee-Object -FilePath "$stage/pack.log" |Select-Object -Last 6
if($LASTEXITCODE){throw 'MSIX pack failed'}
if($CertificateThumbprint){
 & "$bin/signtool.exe" sign /sha1 $CertificateThumbprint /fd SHA256 $msix
 if($LASTEXITCODE){throw 'Signing failed'}
 & "$bin/signtool.exe" verify /pa $msix
 if($LASTEXITCODE){throw 'Signature verification failed'}
}
& "$bin/makeappx.exe" unpack /p $msix /d "$stage/unpacked" /o |Select-Object -Last 2
if($LASTEXITCODE){throw 'MSIX validation failed'}
[IO.Compression.ZipFile]::CreateFromDirectory($src,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
[IO.Compression.ZipFile]::ExtractToDirectory($zip,"$stage/portable")
foreach($file in Get-ChildItem $src -File -Recurse){
 $name=[IO.Path]::GetRelativePath($src,$file.FullName)
 $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
 foreach($format in 'unpacked','portable'){
  if((Get-FileHash -LiteralPath "$stage/$format/$name").Hash -ne $hash){throw "Mismatch for $format $name"}
 }
}
Get-FileHash $msix,$zip|ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"}|Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
Get-Content "$out/SHA256SUMS.txt"


