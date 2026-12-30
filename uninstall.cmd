@echo off
setlocal
call "%~dp0run.cmd" remove
set "RC=%errorlevel%"
pause
exit /b %RC%
