@echo off
setlocal
set "app=%~dp0"
set "OWLCMS_MQTTPORT=8081"
if defined EDU3D_MQTT set "OWLCMS_MQTTPORT=%EDU3D_MQTT%"
if /i "%~1"=="ensayo" set "OWLCMS_MQTTPORT=18081"
set "OWLCMS_KEYPAD_FOP=A"
if not "%~2"=="" set "OWLCMS_KEYPAD_FOP=%~2"
if not exist "%LOCALAPPDATA%\OWLCMS-Edu3D\lector" mkdir "%LOCALAPPDATA%\OWLCMS-Edu3D\lector"
cd /d "%LOCALAPPDATA%\OWLCMS-Edu3D\lector" || exit /b 1
if /i not "%~1"=="competicion" if /i not "%~1"=="ensayo" goto usage
if /i "%~3"=="F13" goto hotkeys
if "%~3"=="" goto usage
if not "%~6"=="" goto usage
if "%~4%~5"=="" (
  "%app%runtime\bin\java.exe" -cp "%app%classes;%app%owlcms.jar" app.owlcms.monitors.LinuxRefereeKeypad "%~3"
) else (
  "%app%runtime\bin\java.exe" -cp "%app%classes;%app%owlcms.jar" app.owlcms.monitors.LinuxRefereeKeypad "%~3" "%~4" "%~5"
)
goto done
:hotkeys
"%app%runtime\bin\java.exe" --enable-native-access=ALL-UNNAMED -cp "%app%classes;%app%owlcms.jar" app.owlcms.monitors.WindowsRefereeKeypad "%OWLCMS_KEYPAD_FOP%" %OWLCMS_MQTTPORT%
:done
if errorlevel 1 pause
exit /b
:usage
start "" "%app%LEEME.txt"
exit /b 0
