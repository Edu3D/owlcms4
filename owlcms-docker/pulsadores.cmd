@echo off
setlocal
rem Usage: pulsadores.cmd CONTAINER FOP EVENT1 EVENT2 EVENT3
rem Or:    pulsadores.cmd CONTAINER FOP EVENT0 (one combined device)
if "%~1"=="" goto usage
if "%~2"=="" goto usage
if "%~3"=="" goto usage
if not "%~6"=="" goto usage
set "OWLCMS_KEYPAD_FOP=%~2"
set "server=%~1"
set "event1=%~3"
set "event2=%~4"
set "event3=%~5"
setlocal EnableDelayedExpansion
set "check=!event1!!event2!!event3!"
for %%N in (0 1 2 3 4 5 6 7 8 9) do set "check=!check:%%N=!"
if defined check goto usage
endlocal
if "%event2%%event3%"=="" (
    set "devices=--device=/dev/input/event%event1%:/dev/referee0:r"
    goto run
)
if "%event2%"=="" goto usage
if "%event3%"=="" goto usage
if "%event1%"=="%event2%" goto usage
if "%event1%"=="%event3%" goto usage
if "%event2%"=="%event3%" goto usage
set "devices=--device=/dev/input/event%event1%:/dev/referee1:r --device=/dev/input/event%event2%:/dev/referee2:r --device=/dev/input/event%event3%:/dev/referee3:r"
:run
docker run --rm --name "%server%-pulsadores" --network "container:%server%" %devices% --cap-drop=ALL --security-opt=no-new-privileges -e OWLCMS_KEYPAD_FOP -e OWLCMS_MQTTUSERNAME -e OWLCMS_MQTTPASSWORD -e OWLCMS_MQTTPORT --entrypoint java owlcms-pulsadores:asm-fix -cp /maven/classes:/maven/owlcms.jar app.owlcms.monitors.LinuxRefereeKeypad
exit /b %errorlevel%
:usage
echo pulsadores.cmd CONTAINER FOP EVENT1 EVENT2 EVENT3 1>&2
echo pulsadores.cmd CONTAINER FOP EVENT0 1>&2
exit /b 2
