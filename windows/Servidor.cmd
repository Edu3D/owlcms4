@echo off
setlocal
set "app=%~dp0"
set "base=%LOCALAPPDATA%\OWLCMS-Edu3D"
set "desktop="
if /i "%~2"=="desktop" (
  set "base=%LOCALAPPDATA%\OWLCMS-Edu3D-Escritorio"
  set "desktop=-Dowlcms.desktop=true"
)
set "OWLCMS_LOCALONLY=true"
set "OWLCMS_LOCALDIR=%app%local"
if not defined desktop set "OWLCMS_LOCALE=es"
if not defined OWLCMS_LOCALE set "OWLCMS_LOCALE=es_ES"
set "OWLCMS_ENABLEEMBEDDEDMQTT=true"
set "OWLCMS_ENABLEEVENTFORWARDING=false"
set "OWLCMS_MQTTSERVER="
set "OWLCMS_MQTTWSTARGET="
set "OWLCMS_LOADJSON="
set "OWLCMS_RESETMODE=false"
set "OWLCMS_MEMORYMODE=false"
set "OWLCMS_INITIALDATA="
set "OWLCMS_DEMOMODE=false"
set "DATABASE_URL="
set "POSTGRES_HOST="
set "JDBC_DATABASE_URL="
set "JDBC_DATABASE_USERNAME="
set "JDBC_DATABASE_PASSWORD="
set "OWLCMS_PORT=8080"
set "OWLCMS_MQTTPORT=8081"
set "OWLCMS_MQTTWSPORT=9090"
if defined EDU3D_HTTP set "OWLCMS_PORT=%EDU3D_HTTP%"
if defined EDU3D_MQTT set "OWLCMS_MQTTPORT=%EDU3D_MQTT%"
if defined EDU3D_WS set "OWLCMS_MQTTWSPORT=%EDU3D_WS%"
set "data=%base%\datos"
rem A JSON import asks the production wrapper to restart OWLCMS on the same database.
set "launcher=app.owlcms.MainWrapper"
if /i "%~1"=="ensayo" (
  rem Starting another JVM would discard the in-memory rehearsal.
  set "launcher=app.owlcms.Main"
  set "data=%base%\ensayo"
  set "OWLCMS_PORT=18080"
  set "OWLCMS_MQTTPORT=18081"
  set "OWLCMS_MQTTWSPORT=19090"
  set "OWLCMS_MEMORYMODE=true"
  set "OWLCMS_LOADJSON=%app%ejemplo.json"
)
if not exist "%data%" mkdir "%data%"
cd /d "%data%" || exit /b 1
echo OWLCMS Edu3D - %~1 - http://127.0.0.1:%OWLCMS_PORT%/ - MQTT %OWLCMS_MQTTPORT%
echo %data%
powershell.exe -NoProfile -NonInteractive -Command "$used=[Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port; foreach($p in $env:OWLCMS_PORT,$env:OWLCMS_MQTTPORT,$env:OWLCMS_MQTTWSPORT){if($used -contains [int]$p){ Write-Error ('TCP '+$p+' - puerto ocupado'); exit 1 }}"
if errorlevel 1 exit /b 1
"%app%runtime\bin\java.exe" %desktop% --enable-native-access=ALL-UNNAMED --add-opens=jdk.unsupported/sun.misc=ALL-UNNAMED --add-opens=java.base/jdk.internal.misc=ALL-UNNAMED -XX:MaxRAMPercentage=60 -cp "%app%classes;%app%owlcms.jar" %launcher%
exit /b %errorlevel%
