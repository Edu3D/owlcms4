@echo off
setlocal
rem Run from a checkout with a JDK and an existing OWLCMS distribution jar.
rem OWLCMS_JAR can point to an installed jar outside this checkout.
if defined OWLCMS_JAR goto run
for %%J in ("%~dp0..\target\owlcms-*.jar") do (
    if exist "%%~fJ" call :candidate "%%~fJ"
)
if defined ambiguous goto missing
if not defined OWLCMS_JAR goto missing
:run
if not exist "%OWLCMS_JAR%" goto missing
java --enable-native-access=ALL-UNNAMED -cp "%OWLCMS_JAR%" "%~dp0..\src\main\java\app\owlcms\monitors\WindowsRefereeKeypad.java" %*
exit /b %errorlevel%

:candidate
set "name=%~n1"
if /i "%name:~-7%"=="-shaded" exit /b
if defined OWLCMS_JAR set "ambiguous=1"
set "OWLCMS_JAR=%~1"
exit /b

:missing
echo OWLCMS_JAR=^<path-to-owlcms.jar^> 1>&2
exit /b 2
