@echo off
setlocal DisableDelayedExpansion
for %%I in ("%~dp0..\runtime\python.exe") do set "RUNTIME=%%~fI"
if not exist "%RUNTIME%" exit /b 1
set "PATH=%SystemRoot%\System32;%SystemRoot%"
"%RUNTIME%" -I -B -X utf8 "%~dp0dosya.py" "%~1"
exit /b %errorlevel%
