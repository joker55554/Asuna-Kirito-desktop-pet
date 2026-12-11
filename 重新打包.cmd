@echo off
setlocal
"%~dp0runtime\python.exe" -B "%~dp0src\package.py"
set "result=%errorlevel%"
pause
exit /b %result%
