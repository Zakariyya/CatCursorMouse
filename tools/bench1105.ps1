param([string]$Screenshot)
$ErrorActionPreference='Stop'
$work=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("cat1105-"+[guid]::NewGuid()))
Push-Location "$PSScriptRoot/.."
try {
$code="using System;using System.Drawing;using System.Diagnostics;using System.Collections.Generic;using System.Runtime.InteropServices;"
foreach($name in 'Before','After'){
 $s=if($name -eq 'Before'){(git show 39edc7f:ShellSpots.cs) -join "`n"}else{Get-Content ShellSpots.cs -Raw}
 $code+="class $name {"+$s.Substring($s.IndexOf('  internal sealed class Detector'),$s.IndexOf(' // Read geometry')-$s.IndexOf('  internal sealed class Detector'))
}
$code+=Get-Content tools/bench1105.cs -Raw
Set-Content "$work/test.cs" $code -Encoding UTF8
Set-Location $work.FullName
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /r:System.Drawing.dll /out:test.exe test.cs
if($LASTEXITCODE){throw 'Compile failed'}
if($Screenshot){.\test.exe $Screenshot}else{.\test.exe}
if($LASTEXITCODE){throw 'Benchmark failed'}
}finally{Pop-Location}
