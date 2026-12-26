# Run with PowerShell 7 under the Windows account that created the key.
param([ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$Version='v1.8.0',
 [string]$Directory=(Join-Path $PSScriptRoot '..\..\versions'))
$ErrorActionPreference='Stop'
$dir=(Resolve-Path -LiteralPath $Directory).Path
$out=Join-Path $dir "CatCursor-$Version-Release"
if(Test-Path -LiteralPath $out){throw "Existing release preserved $out"}
$manifest=[ordered]@{version=$Version}
$files=@()
foreach($flavor in 'System','Standalone'){
 $file=Get-Item -LiteralPath (Join-Path $dir "CatCursor-$Version-$flavor.exe")
 if([Reflection.AssemblyName]::GetAssemblyName($file.FullName).Version.ToString(3) -ne $Version.Substring(1)){throw "Incorrect version $file"}
 $manifest[$flavor]=[ordered]@{size=$file.Length;sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash}
 $files+=$file.FullName
}
$rsa=[Security.Cryptography.RSA]::Create()
try{
 $encrypted=[IO.File]::ReadAllBytes((Join-Path $env:LOCALAPPDATA 'CatCursorSigning\release-v1.dpapi'))
 $plain=[Security.Cryptography.ProtectedData]::Unprotect($encrypted,$null,'CurrentUser')
 $used=0
 $rsa.ImportPkcs8PrivateKey($plain,[ref]$used)
 $public=Get-Content (Join-Path $PSScriptRoot 'UpdateKey.cs') -Raw
 if(!$public.Contains($rsa.ToXmlString($false))){throw 'Signing key differs from the client trust key'}
 $bytes=[Text.Encoding]::UTF8.GetBytes(($manifest|ConvertTo-Json -Compress))
 $signature=$rsa.SignData($bytes,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
 [IO.Directory]::CreateDirectory($out)|Out-Null
 foreach($file in $files){Copy-Item -LiteralPath $file -Destination $out}
 [IO.File]::WriteAllBytes((Join-Path $out 'update.json'),$bytes)
 [IO.File]::WriteAllBytes((Join-Path $out 'update.json.sig'),$signature)
 Get-ChildItem -LiteralPath $out|Select-Object Name,Length
}finally{
 if($plain){[Array]::Clear($plain,0,$plain.Length)}
 $rsa.Dispose()
}
