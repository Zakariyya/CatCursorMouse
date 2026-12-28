param([Parameter(Mandatory)] [string]$Work,[Parameter(Mandatory)] [string]$Source,[Parameter(Mandatory)] [string]$Sdk,[ValidateSet('System','Standalone')] [string]$Flavor='System')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
Set-Location $root
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$stage=Join-Path $Work $Flavor
New-Item $stage -ItemType Directory -Force | Out-Null
$stage=(Resolve-Path $stage).Path
& node tools/slim1105/prepare.cjs $stage $Flavor $Source
if($LASTEXITCODE){throw 'source preparation failed'}
$data="$stage\data"
$extra=@()
if($Flavor -eq 'System'){
 $core="$Sdk\lib\net462\Microsoft.Web.WebView2.Core.dll"
 if(!(Test-Path $core)){
  $core="$Sdk\Microsoft.Web.WebView2.Core.dll"
  Copy-Item $core,"$Sdk\WebView2Loader.dll","$Sdk\LICENSE.txt","$Sdk\NOTICE.txt" $data -Force
 }else{
 Copy-Item $core,"$Sdk\runtimes\win-x64\native\WebView2Loader.dll","$Sdk\LICENSE.txt","$Sdk\NOTICE.txt" $data -Force
 }
 $extra=@("/r:$core")
}else{
 $node="$env:ProgramFiles\nodejs\node.exe"
 if((& $node -v) -ne 'v22.14.0'){throw 'Use Node 22.14.0 matching bundled license'}
 New-Item "$data\runtime" -ItemType Directory -Force|Out-Null
 Copy-Item $node "$data\runtime" -Force
 Copy-Item tools\node-v22.14.0-LICENSE.txt "$data\runtime\LICENSE.txt" -Force
 Copy-Item sounds $data -Recurse -Force
 Copy-Item web\* "$data\web" -Recurse -Force
}
$zipPath="$stage\runtime.zip"
$manifest="$stage\contents.txt"
Add-Type -Path "$PSScriptRoot\..\slim1104\PackLzms.cs"
$lines=[System.Collections.Generic.List[string]]::new()
$stream=[IO.File]::Create($zipPath)
$zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
try{
 Get-ChildItem $data -File -Recurse|Sort-Object FullName|ForEach-Object{
  $source=$_.FullName
  $name=$source.Substring($data.Length+1).Replace('\','/')
  $lines.Add((Get-FileHash -LiteralPath $source).Hash+' '+$name)
  if($_.Extension -in '.dll','.node','.exe','.dat' -or $_.Name -eq 'curves.bin'){
   $destStream=$zip.CreateEntry($name+'.lzms',[IO.Compression.CompressionLevel]::NoCompression).Open()
   try{[PackLzms]::Write($source,$destStream)}finally{$destStream.Dispose()}
  }else{
   [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$source,$name,[IO.Compression.CompressionLevel]::SmallestSize)|Out-Null
  }
 }
}finally{$zip.Dispose();$stream.Dispose()}
$lines|Set-Content $manifest -Encoding ascii
$dest="$stage\CatCursor-v1.10.5-$Flavor.exe"
$code=(Get-ChildItem $stage -Filter *.cs).FullName
& "$fx\csc.exe" /nologo /target:winexe /main:CatCursorDesktop.Bundle1105 /platform:x64 /optimize+ "/win32icon:$data\sprites\black.ico" "/out:$dest" "/resource:$zipPath,runtime" "/resource:$manifest,contents" /r:System.Net.Http.dll,System.Web.Extensions.dll /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,System.IO.Compression.dll /r:System.Runtime.WindowsRuntime.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll "/r:$env:WINDIR\System32\WinMetadata\Windows.Media.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd" /r:Accessibility.dll "/lib:$fx\WPF" /r:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll @extra @code
if($LASTEXITCODE){throw 'Compilation failed'}
Get-Item $dest|Select-Object Name,Length
$alone=Join-Path $stage 'alone'
New-Item $alone -ItemType Directory -Force|Out-Null
Copy-Item $dest "$alone\CatCursor.exe" -Force
$p=Start-Process "$alone\CatCursor.exe" -ArgumentList '--verify-package' -WorkingDirectory $alone -PassThru -WindowStyle Hidden -RedirectStandardOutput "$stage\check.txt" -RedirectStandardError "$stage\err.txt"
if(!$p.WaitForExit(36000)){throw 'test timeout'}
Get-Content "$stage\check.txt","$stage\err.txt"
if($p.ExitCode){throw "test exit $($p.ExitCode)"}
