@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /optimize+ /out:Chime.exe Chime.cs
if errorlevel 1 exit /b 1
Chime.exe
if errorlevel 1 exit /b 1
set "NETSTANDARD=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\netstandard.dll"
if not exist "%NETSTANDARD%" set "NETSTANDARD=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\Facades\netstandard.dll"
if not exist "%NETSTANDARD%" set "NETSTANDARD=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades\netstandard.dll"
if not exist "%NETSTANDARD%" (
    echo Install the .NET Framework 4.8 Developer Pack.
    exit /b 1
)
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; New-Item -Path .build -ItemType Directory -Force | Out-Null; Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/nlayer/1.16.0/nlayer.1.16.0.nupkg' -OutFile .build\nlayer.zip; if ([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes('.build\nlayer.zip'))).Replace('-','') -ne 'e0e112c3bfc3b4f49e87cc4855b0f3dc6ac28d257a58b6a4f22098f8d0d4a9b9') { throw 'NLayer checksum mismatch' }; Add-Type -AssemblyName System.IO.Compression.FileSystem; $zip=[IO.Compression.ZipFile]::OpenRead('.build\nlayer.zip'); try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('lib/netstandard2.0/NLayer.dll'), '.build\NLayer.dll', $true) } finally { $zip.Dispose() }"
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:"%NETSTANDARD%" /reference:".build\NLayer.dll" /resource:".build\NLayer.dll",NLayer.dll /resource:MUSIC.md,MUSIC.md /resource:Chime.wav,Chime.wav /win32icon:Pause.ico /out:Pause.exe Pause.cs Updates.cs Audio.cs SoundDialog.cs
exit /b %errorlevel%
