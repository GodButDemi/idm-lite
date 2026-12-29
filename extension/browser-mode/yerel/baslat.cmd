@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0..\runtime\python.exe" goto developer
set "PATH=%~dp0..\tools;%SystemRoot%\System32;%SystemRoot%"
"%~dp0..\runtime\python.exe" -I -B -X utf8 "%~dp0native.py" "%~1"
exit /b %errorlevel%
:developer
"%~dp0..\.venv\Scripts\python.exe" -I -B -X utf8 "%~dp0native.py" "%~1"
