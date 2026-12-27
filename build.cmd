@echo off
setlocal
cd /d "%~dp0"
if not exist dist mkdir dist
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /unsafe /win32manifest:src\app.manifest /win32icon:assets\LumaBeat.ico /optimize+ /target:winexe /platform:x64 /out:"dist\DeskPulse.exe" /resource:src\aurora.hlsl,aurora /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
exit /b %errorlevel%
