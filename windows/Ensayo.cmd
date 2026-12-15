@echo off
setlocal
call "%~dp0Servidor.cmd" ensayo
if errorlevel 1 pause
