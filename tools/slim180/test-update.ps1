$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$work=Join-Path $env:TEMP ('cat-update-v1.8.0-'+[guid]::NewGuid().ToString('N'))
New-Item $work -ItemType Directory|Out-Null
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /define:CHILD /r:System.Net.Http.dll "/out:$work\child.exe" "$PSScriptRoot\UpdateTest.cs"
if($LASTEXITCODE){throw 'child build'}
$code=Get-Content "$root\Update.cs" -Raw
$code=$code.Substring(0,$code.IndexOf(' partial class CatAppContext'))+"}"
$code=$code.Replace('new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}','new Mock()')
$code=$code.Replace('Registry.GetValue(Key,name,"")','(File.Exists(name)?File.ReadAllText(name):"")').Replace('Registry.SetValue(Key,name,value)','File.WriteAllText(name,value)')
$code=$code.Replace('Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)','(RegistryKey)null')
if($code.Substring($code.IndexOf('internal static class Handoff')).Contains('Registry.') -or $code.Contains('new HttpClientHandler')){throw 'mock missing'}
$code|Set-Content "$work\Update.cs" -Encoding utf8BOM
& $csc /nologo /target:exe "/out:$work\test.exe" /r:System.Net.Http.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll "$work\Update.cs" "$PSScriptRoot\UpdateTest.cs"
if($LASTEXITCODE){throw 'test build'}
Push-Location $work
try{& "$work\test.exe";if($LASTEXITCODE){throw 'update test failed'}}finally{Pop-Location}
