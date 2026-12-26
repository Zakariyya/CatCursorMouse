$ErrorActionPreference='Stop'
$keyDir=Join-Path $env:LOCALAPPDATA 'CatCursorSigning'
$private=Join-Path $keyDir 'release-v1.dpapi'
$public=Join-Path $PSScriptRoot 'UpdateKey.cs'
if((Test-Path $private) -or (Test-Path $public)){throw 'Key already initialized'}
[IO.Directory]::CreateDirectory($keyDir)|Out-Null
$rsa=[Security.Cryptography.RSA]::Create(3072)
try{
 $cipher=[Security.Cryptography.ProtectedData]::Protect($rsa.ExportPkcs8PrivateKey(),$null,'CurrentUser')
 [IO.File]::WriteAllBytes($private,$cipher)
 $xml=$rsa.ToXmlString($false)
 [IO.File]::WriteAllText($public,'namespace CatCursorDesktop { static class UpdateKey { internal const string Xml="'+$xml+'"; } }')
}finally{$rsa.Dispose()}
