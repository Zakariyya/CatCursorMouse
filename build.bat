@echo off
chcp 65001 >nul
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo 未找到 .NET Framework csc.exe
    pause
    exit /b 1
)
rem Exit the tray app before replacing the running executable.
"%CSC%" /nologo /target:winexe /win32icon:"%~dp0sprites\black.ico" /optimize+ /out:"%~dp0CatCursor.exe" /r:System.Net.Http.dll,System.Web.Extensions.dll /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll "%~dp0Update.cs" "%~dp0tools\slim180\UpdateKey.cs" "%~dp0CatCursor.cs" "%~dp0CatRig.cs" "%~dp0MotionBank.cs" "%~dp0WebEngine.cs" "%~dp0Play.cs" "%~dp0Sound.cs" "%~dp0Dashboard.cs" "%~dp0ShellSpots.cs" "%~dp0CursorGuard.cs" /r:Accessibility.dll /lib:"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll /r:System.Runtime.WindowsRuntime.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll /r:"%SystemRoot%\System32\WinMetadata\Windows.Media.winmd" /r:"%SystemRoot%\System32\WinMetadata\Windows.Foundation.winmd"
if %errorlevel% neq 0 (
    echo 编译失败！
    pause
    exit /b %errorlevel%
)
echo 编译成功：%~dp0CatCursor.exe
start "" "%~dp0CatCursor.exe"
