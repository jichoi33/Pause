@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /optimize+ /out:Fanfare.exe Fanfare.cs
if errorlevel 1 exit /b 1
Fanfare.exe
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /resource:Aida.wav,Aida.wav /win32icon:Pause.ico /out:Pause.exe Pause.cs Updates.cs
exit /b %errorlevel%
