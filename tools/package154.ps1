# Run in PowerShell 7. The normal project and the previous EXE remain unchanged.
param([string]$Work = (Join-Path ([IO.Path]::GetTempPath()) ('cat154-'+[guid]::NewGuid().ToString('N'))))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location $root
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$node="$env:ProgramFiles\nodejs\node.exe"
if((& $node -v) -ne 'v22.14.0'){throw 'Please use Node v22.14.0 matching the included license.'}
New-Item $Work -ItemType Directory -Force | Out-Null
$Work=(Resolve-Path $Work).Path
$sources=@('CatCursor.cs','CatRig.cs','MotionBank.cs','WebEngine.cs','Sound.cs','Play.cs','Dashboard.cs','ShellSpots.cs','CursorGuard.cs')
foreach($file in $sources){
 $s=(Get-Content $file -Raw).Replace('1.5.3','1.5.4').Replace('AppDomain.CurrentDomain.BaseDirectory','Bundle154.Root')
 if($file -eq 'CatCursor.cs'){
  $s=$s.Replace('bool created;', 'if(args.Length==1&&args[0]=="--verify-package"){Bundle154.Init(true);return;} bool created;')
  $s=$s.Replace('try { SetProcessDPIAware(); }','if(!Bundle154.Init(false))return; try { SetProcessDPIAware(); }')
 }
 if($file -eq 'WebEngine.cs'){
  $s=$s.Replace('string node=Path.Combine(Environment.GetFolderPath','string node=Path.Combine(root,"runtime","node.exe"); if(!File.Exists(node))node=Path.Combine(Environment.GetFolderPath')
  $s=$s.Replace('child=Process.Start(info);','info.EnvironmentVariables.Remove("NAPI_RS_FORCE_WASI"); child=Process.Start(info);')
 }
 Set-Content (Join-Path $Work $file) $s -Encoding utf8BOM
}
$files=[ordered]@{}
foreach($name in 'blank_arrow.cur','blank_ibeam.cur','sprites/motion-v1.bin','sprites/black.ico','sprites/orange.ico'){
 $files[$name]=(Resolve-Path $name).Path
}
Get-ChildItem sounds,web -Recurse -File | Sort-Object FullName | ForEach-Object {
 $rel=$_.FullName.Substring($root.Length+1).Replace('\','/')
 $files[$rel]=$_.FullName
}
foreach($flavor in 'LocalNode','Standalone'){
 if($flavor -eq 'Standalone'){
  $files['runtime/node.exe']=$node
  $files['runtime/LICENSE.txt']=(Resolve-Path tools/node-v22.14.0-LICENSE.txt).Path
 }
 $zipPath=Join-Path $Work "$flavor.zip"
 $manifest=Join-Path $Work "$flavor.txt"
 $dest=Join-Path $root "versions\CatCursor-v1.5.4-$flavor.exe"
 if(Test-Path -LiteralPath $dest){throw "Existing version preserved: $dest"}
 $lines=[System.Collections.Generic.List[string]]::new()
 $zip=[IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($name in $files.Keys){
   $source=$files[$name]
   $lines.Add((Get-FileHash -LiteralPath $source).Hash+' '+$name)
   [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$source,$name,[IO.Compression.CompressionLevel]::SmallestSize) | Out-Null
  }
 }finally{$zip.Dispose()}
 $lines | Set-Content $manifest -Encoding ascii
 $code=$sources|ForEach-Object {Join-Path $Work $_}
 & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:sprites\black.ico "/out:$dest" "/resource:$zipPath,runtime" "/resource:$manifest,contents" /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,System.IO.Compression.dll /r:System.Runtime.WindowsRuntime.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll "/r:$env:WINDIR\System32\WinMetadata\Windows.Media.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd" /r:Accessibility.dll "/lib:$fx\WPF" /r:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll @code tools\Bundle154.cs
 if($LASTEXITCODE){throw "Compilation failed $flavor"}
 $alone=Join-Path $Work $flavor
 New-Item $alone -ItemType Directory | Out-Null
 Copy-Item $dest "$alone\CatCursor.exe"
 $p=Start-Process "$alone\CatCursor.exe" -ArgumentList '--verify-package' -WorkingDirectory $alone -PassThru -WindowStyle Hidden
 if(!$p.WaitForExit(30000) -or $p.ExitCode -ne 0){throw "Runtime test failed: $flavor $($p.ExitCode)"}
 Get-Item $dest | Select-Object Name,Length,@{Name='MiB';Expression={[Math]::Round($_.Length/1MB,2)}}
}
