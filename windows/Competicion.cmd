@echo off
setlocal
call "%~dp0Servidor.cmd" competicion
if errorlevel 1 pause
