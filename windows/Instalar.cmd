@echo off
setlocal
set "dest=%LOCALAPPDATA%\OWLCMS-Edu3D\programa"
set "shortcutDir="
if "%~1"=="--check" set "shortcutDir=%LOCALAPPDATA%\OWLCMS-Edu3D"
if not exist "%~dp0programa\runtime\bin\java.exe" goto error
if not exist "%~dp0programa\owlcms.jar" goto error
robocopy "%~dp0programa" "%dest%" /E /R:1 /W:1 /NFL /NDL /NJH /NJS
if errorlevel 8 goto error
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $shell=New-Object -ComObject WScript.Shell; $folder=$env:shortcutDir; if(!$folder){$folder=[Environment]::GetFolderPath('DesktopDirectory')}; foreach($name in 'Competicion','Ensayo','Archivos'){ $link=$shell.CreateShortcut([IO.Path]::Combine($folder,('OWLCMS Edu3D - '+$name+'.lnk'))); if($name -eq 'Archivos'){$link.TargetPath=$env:dest}else{$link.TargetPath=[IO.Path]::Combine($env:dest,($name+'.cmd'))}; $link.WorkingDirectory=$env:dest; $link.IconLocation=[IO.Path]::Combine($env:dest,'owlcms.ico'); $link.Save() }"
if errorlevel 1 goto error
echo OWLCMS Edu3D: "%dest%"
if not "%~1"=="--check" pause
exit /b 0
:error
echo ERROR: "%~dp0programa" -^> "%dest%" 1>&2
if not "%~1"=="--check" pause
exit /b 1
