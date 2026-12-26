param([string]$Version="v1.8.0",[string]$Directory=(Join-Path $PSScriptRoot '..\..\versions'))
$ErrorActionPreference='Stop'
$dir=(Resolve-Path (Join-Path $Directory "CatCursor-$Version-Release")).Path
$json=[IO.File]::ReadAllBytes((Join-Path $dir 'update.json'))
$sig=[IO.File]::ReadAllBytes((Join-Path $dir 'update.json.sig'))
$meta=[Text.Encoding]::UTF8.GetString($json)|ConvertFrom-Json
if($meta.version -cne $Version){throw 'tag mismatch'}
foreach($flavor in 'System','Standalone'){
 $file=Get-Item (Join-Path $dir "CatCursor-$Version-$flavor.exe")
 if((Get-FileHash $file.FullName).Hash -ne $meta.$flavor.sha256 -or $file.Length -ne $meta.$flavor.size){throw 'file mismatch'}
 $asm=[Reflection.Assembly]::LoadFile($file.FullName)
 if($asm.GetName().Version.ToString(3) -ne $Version.Substring(1)){throw 'wrong assembly'}
 $key=$asm.GetType('CatCursorDesktop.UpdateKey').GetField('Xml','NonPublic,Static').GetRawConstantValue()
 $rsa=[Security.Cryptography.RSA]::Create()
 try{
  $rsa.FromXmlString($key)
  if(!$rsa.VerifyData($json,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){throw "signature mismatch $flavor"}
  $repo=$asm.GetType('CatCursorDesktop.Release').GetField('Repo','NonPublic,Static').GetRawConstantValue()
  if($repo -cne 'Zakariyya/CatCursorMouse'){throw 'wrong repository'}
  "PASS $Version $flavor signature / hash / version / $repo"
 }finally{$rsa.Dispose()}
}
