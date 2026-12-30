@echo off
setlocal
call "%~dp0run.cmd" install
set "RC=%errorlevel%"
pause
exit /b %RC%
