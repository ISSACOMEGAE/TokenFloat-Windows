@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
set "OPT=/nologo /langversion:5 /codepage:65001 /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:lib\Newtonsoft.Json.dll /r:lib\ZstdSharp.dll"
set "OPT=%OPT% /resource:lib\Microsoft.Bcl.AsyncInterfaces.dll,lib.Microsoft.Bcl.AsyncInterfaces.dll"
set "OPT=%OPT% /resource:lib\Newtonsoft.Json.dll,lib.Newtonsoft.Json.dll"
set "OPT=%OPT% /resource:lib\System.Buffers.dll,lib.System.Buffers.dll"
set "OPT=%OPT% /resource:lib\System.Memory.dll,lib.System.Memory.dll"
set "OPT=%OPT% /resource:lib\System.Numerics.Vectors.dll,lib.System.Numerics.Vectors.dll"
set "OPT=%OPT% /resource:lib\System.Runtime.CompilerServices.Unsafe.dll,lib.System.Runtime.CompilerServices.Unsafe.dll"
set "OPT=%OPT% /resource:lib\System.Threading.Tasks.Extensions.dll,lib.System.Threading.Tasks.Extensions.dll"
set "OPT=%OPT% /resource:lib\ZstdSharp.dll,lib.ZstdSharp.dll"
set "OPT=%OPT% /resource:assets\KittenRest.png,KittenRest.png"
set "OPT=%OPT% /resource:assets\KittenRun60.png,KittenRun60.png"
set "OPT=%OPT% /resource:assets\KittenStart60.png,KittenStart60.png"
set "OPT=%OPT% /resource:assets\Meter.ico,Meter.ico"
set "OPT=%OPT% /resource:LICENSE,LICENSE"
set "OPT=%OPT% /resource:THIRD-PARTY.txt,THIRD-PARTY.txt"
if /i "%~1"=="test" goto test
"%CSC%" %OPT% /target:winexe /win32icon:assets\Meter.ico /out:TokenFloat.exe *.cs
exit /b %ERRORLEVEL%
:test
"%CSC%" %OPT% /target:exe /define:CHECKS /out:Checks.exe *.cs tests\Checks.cs tests\Visual.cs
if errorlevel 1 exit /b 1
Checks.exe
exit /b %ERRORLEVEL%
