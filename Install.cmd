@echo off
setlocal
set "LOCK20_SOURCE=%~dp0"
set "LOCK20_DEST=%LOCALAPPDATA%\Lock20"
set "LOCK20_CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%LOCK20_CSC%" set "LOCK20_CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%LOCK20_CSC%" (
  echo ERROR: .NET Framework 4.x compiler was not found.
  pause
  exit /b 1
)
powershell.exe -NoProfile -Command "if(Get-Process -Name Lock20,Pause -ErrorAction SilentlyContinue | Where-Object { $_.Path -and (Split-Path $_.Path) -eq $env:LOCK20_DEST }){exit 1}; exit 0"
if errorlevel 1 goto failed
if not exist "%LOCK20_DEST%" mkdir "%LOCK20_DEST%"
if not exist "%LOCK20_DEST%" goto failed
if exist "%LOCK20_SOURCE%Pause.exe" (
  copy /y "%LOCK20_SOURCE%Pause.exe" "%LOCK20_DEST%\Pause.exe" >nul
  if errorlevel 1 goto failed
) else (
  pushd "%LOCK20_SOURCE%" || goto failed
  call Build.cmd
  popd
  if not exist "%LOCK20_SOURCE%Pause.exe" goto failed
  copy /y "%LOCK20_SOURCE%Pause.exe" "%LOCK20_DEST%\Pause.exe" >nul
  if errorlevel 1 goto failed
)
copy /y "%LOCK20_SOURCE%Readme.txt" "%LOCK20_DEST%\Readme.txt" >nul
powershell.exe -NoLogo -NoProfile -Command "$ErrorActionPreference='Stop'; $w=New-Object -ComObject WScript.Shell; $desktop=[Environment]::GetFolderPath('Desktop'); $s=$w.CreateShortcut((Join-Path $desktop 'Pause.lnk')); $s.TargetPath=Join-Path $env:LOCK20_DEST 'Pause.exe'; $s.WorkingDirectory=$env:LOCK20_DEST; $s.IconLocation=$s.TargetPath+',0'; $s.Save(); $t=$w.CreateShortcut((Join-Path $desktop 'Pause - 5 second test.lnk')); $t.TargetPath=$s.TargetPath; $t.Arguments='--test'; $t.WorkingDirectory=$env:LOCK20_DEST; $t.IconLocation=$s.IconLocation; $t.Save(); foreach($name in @('Lock20 - Set duration.lnk','Lock20 - 5 second test.lnk','Lock20 - 20 minutes.lnk','Lock20 - 10 second test.lnk')){ $old=Join-Path $desktop $name; if((Test-Path -LiteralPath $old) -and ($w.CreateShortcut($old).TargetPath -eq (Join-Path $env:LOCK20_DEST 'Lock20.exe'))){Remove-Item -LiteralPath $old -Force} }"
if errorlevel 1 goto failed
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%LOCK20_SOURCE%RegisterResume.ps1"
if errorlevel 1 goto failed
powershell.exe -NoLogo -NoProfile -Command "$p=Join-Path ([Environment]::GetFolderPath('Startup')) 'Lock20 Resume.lnk'; if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p}"
if errorlevel 1 goto failed
echo.
echo Installed. Two desktop shortcuts were created.
echo First try: Pause - 5 second test
echo Normal use: Pause
echo Resume via a Windows logon scheduled task is enabled.
echo No lock has started yet.
pause
exit /b 0
:failed
echo.
echo Installation failed. Check the error above.
echo If Pause or Lock20 is running, wait until it finishes before reinstalling.
pause
exit /b 1
