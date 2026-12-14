# Combines images side by side into one file. pack.ps1 -Out x.png -In a.png,b.png [-Height 900]
param([string]$Out,[string[]]$In,[int]$Height=0,[int]$Wrap=0)
Add-Type -AssemblyName System.Drawing
$ims=@($In|%{[Drawing.Image]::FromFile((Resolve-Path $_).Path)});$pos=@();$x=12;$y=12;$row=0;$mw=0
foreach($i in $ims){$k=1.0;if($Height){$k=[Math]::Min(1.0,$Height/$i.Height)};$w=[int]($i.Width*$k);$h=[int]($i.Height*$k)
 if($Wrap -and $x -gt 12 -and $x+$w -gt $Wrap){$x=12;$y+=$row+12;$row=0};$pos+=,@($x,$y,$w,$h);$x+=$w+12;$mw=[Math]::Max($mw,$x);$row=[Math]::Max($row,$h)}
$b=New-Object Drawing.Bitmap $mw,($y+$row+12);$g=[Drawing.Graphics]::FromImage($b);$g.Clear([Drawing.Color]::Gray);$g.InterpolationMode='HighQualityBicubic'
for($n=0;$n -lt $ims.Count;$n++){$p=$pos[$n];$g.DrawImage($ims[$n],(New-Object Drawing.Rectangle $p[0],$p[1],$p[2],$p[3]))}
$g.Dispose();$b.Save([IO.Path]::GetFullPath((Join-Path (Get-Location) $Out)));$b.Dispose();$ims|%{$_.Dispose()}
