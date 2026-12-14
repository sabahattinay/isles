# Compares versions under the same conditions. Fake taskbar, temporary data folder. Example: measure.ps1 -Versions 0.2.0,0.2.1 -Idle 40
param([string[]]$Versions,[int]$Idle=40,[int]$Rounds=2,[string]$Settings='')
$root=Split-Path $PSScriptRoot;$tmp=Join-Path $env:TEMP 'isles-measure';$env:ISLES_TEST='MEAS'
$bars=Start-Process "$root\tests\out\IslesTests.exe" -ArgumentList 'bars 3 0' -PassThru -WindowStyle Hidden;Start-Sleep 2
foreach($r in 1..$Rounds){foreach($v in $Versions){
 $d="$tmp\$v-$r";Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue;New-Item -ItemType Directory $d|Out-Null;$env:ISLES_DATA=$d
 if($Settings){[IO.File]::WriteAllText("$d\settings.txt",($Settings -replace '\\n',"`n" -replace '\\t',"`t"))}
 $exe="$root\surum-$v\Isles.exe";1..5|%{(Start-Process $exe -ArgumentList 'trial 2' -PassThru).WaitForExit()}
 $m=Start-Process $exe -ArgumentList "trial $($Idle+20)" -PassThru;Start-Sleep 12
 $ids=@(Get-Process Isles,IslesGuard -ErrorAction SilentlyContinue).Id
 $c0=(Get-Process -Id $ids|%{$_.TotalProcessorTime.TotalMilliseconds}|measure -Sum).Sum;$w=[Diagnostics.Stopwatch]::StartNew();Start-Sleep $Idle
 $p=Get-Process -Id $ids;$c1=($p|%{$_.TotalProcessorTime.TotalMilliseconds}|measure -Sum).Sum;$ms=$w.ElapsedMilliseconds
 $priv=($p|%{'{0:0.0}' -f ($_.PrivateMemorySize64/1MB)}) -join ' + ';$sum=($p|measure PrivateMemorySize64 -Sum).Sum/1MB
 $ws=(Get-CimInstance Win32_PerfFormattedData_PerfProc_Process|?{$ids -contains $_.IDProcess}|measure WorkingSetPrivate -Sum).Sum/1MB
 $m.WaitForExit()
 $st=@((Select-String "$d\isles.log" -Pattern 'ready ms=(\d+)').Matches|%{[int]$_.Groups[1].Value}|sort)
 "{0} tur {1} | ozel {2:0.0} MB ({3}) | RAM ozel {4:0.0} MB | bosta CPU {5:0.000}% | acilis medyan {6} ms, en uzun {7} ms (n={8})" -f $v,$r,$sum,$priv,$ws,(($c1-$c0)/$ms/[Environment]::ProcessorCount*100),$st[[int][math]::Floor($st.Count/2)],$st[-1],$st.Count
}}
$bars.Kill()
