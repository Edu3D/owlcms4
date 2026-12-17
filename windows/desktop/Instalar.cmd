@echo off
setlocal
set "dest=%LOCALAPPDATA%\OWLCMS-Edu3D-Escritorio\app"
set "check="
if /i "%~1"=="--check" set "check=1"
if not exist "%~dp0OWLCMS.exe" goto error
if not exist "%~dp0programa\runtime\bin\java.exe" goto error
if not exist "%~dp0programa\owlcms.jar" goto error
if exist "%dest%\OWLCMS.exe" (
  powershell.exe -NoProfile -NonInteractive -Command "if(Get-Process -Name OWLCMS -ErrorAction SilentlyContinue | Where-Object Path -eq (Join-Path $env:dest 'OWLCMS.exe')){exit 1}"
  if errorlevel 1 goto error
)
robocopy "%~dp0." "%dest%" /E /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /XF Instalar.cmd
if errorlevel 8 goto error
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $s=New-Object -ComObject WScript.Shell; $f=if($env:check){Split-Path $env:dest}else{[Environment]::GetFolderPath('DesktopDirectory')}; $l=$s.CreateShortcut((Join-Path $f 'OWLCMS Edu3D - Escritorio.lnk')); $l.TargetPath=Join-Path $env:dest 'OWLCMS.exe'; $l.WorkingDirectory=$env:dest; $l.IconLocation=$l.TargetPath; $l.Save()"
if errorlevel 1 goto error
echo OWLCMS Edu3D - Escritorio - "%dest%\OWLCMS.exe"
if not defined check pause
exit /b 0
:error
echo ERROR - "%dest%" - LEEME.txt 1>&2
if not defined check pause
exit /b 1
