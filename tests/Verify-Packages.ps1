param([Parameter(Mandatory)][string]$Packages,[Parameter(Mandatory)][string]$Release)
$ErrorActionPreference='Stop'
$Packages=(Resolve-Path $Packages).Path
$releaseRoot=(Resolve-Path $Release).Path
$paths=Get-ChildItem -LiteralPath $releaseRoot -Recurse -File
foreach($type in 'zip','msix'){
 $file=Join-Path $Packages "OpenNotch-0.10.0-win-x64.$type"
 $name=[IO.Path]::GetFileName($file)
 $digest=(Get-FileHash $file).Hash
 if((Get-Content (Join-Path $Packages 'SHA256SUMS.txt')) -notcontains "$digest  $name"){throw "Mismatched checksum for $name"}
 $archive=[IO.Compression.ZipFile]::OpenRead($file)
 try{
  $map=@{}
  foreach($entry in $archive.Entries){
    $k=$entry.FullName.Replace('\','/')
    if($k.EndsWith('/')){continue}
    if($map.ContainsKey($k) -or $k -match '(^/|(^|/)\.\.(/|$)|:)'){throw 'Unexpected archive entry'}
    $map[$k]=$entry
  }
  foreach($path in $paths){
   $key=[IO.Path]::GetRelativePath($releaseRoot,$path.FullName).Replace('\','/')
   if(!$map.ContainsKey($key)){throw "Missing $key"}
   $stream=$map[$key].Open()
   try{$actual=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
   if((Get-FileHash -LiteralPath $path.FullName).Hash -ne $actual){throw "Different payload $key"}
   $map.Remove($key)
  }
  $allowed=if($type -eq 'msix'){@('[Content_Types].xml','AppxBlockMap.xml','AppxManifest.xml','Assets/Store.png','Assets/Icon.png','Assets/Tile.png','AppxSignature.p7x')}else{@()}
  foreach($key in $map.Keys){if($allowed -notcontains $key){throw "Unexpected extra $key"}}
  if($type -eq 'msix'){
   $reader=[IO.StreamReader]::new($map['AppxManifest.xml'].Open())
   try{[xml]$manifest=$reader.ReadToEnd()}finally{$reader.Dispose()}
   if($manifest.Package.Applications.Application.Extensions.Extension.StartupTask.Enabled -ne 'false'){throw 'Startup must default off'}
   if($manifest.Package.Identity.Version -ne '0.10.0.0'){throw 'Incorrect version'}
  }
  "Verified $name, $($paths.Count) files and archive SHA-256"
 }finally{$archive.Dispose()}
}
