Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode='AntiAlias'
$g.FillEllipse([Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#10151C')),1,1,62,62)
$pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#74F1C4'),6)
$pen.StartCap='Round'
$pen.EndCap='Round'
for($i=0;$i -lt 4;$i++){ $x=17+10*$i;$h=@(6,16,10,4)[$i]; $g.DrawLine($pen,$x,(32-$h),$x,(32+$h)) }
$stream=[IO.MemoryStream]::new()
$bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot/src/OpenNotch.ico"))
$writer.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
$writer.Write([int]$stream.Length)
$writer.Write([int]22)
$writer.Write($stream.ToArray())
$writer.Dispose()
$stream.Dispose()
$pen.Dispose()
$g.Dispose()
$bitmap.Dispose()
