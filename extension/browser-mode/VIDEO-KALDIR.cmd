@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
set "PATH=%SystemRoot%\System32;%SystemRoot%"
"%~dp0Video\runtime\python.exe" -I -B -X utf8 "%~dp0Video\yerel\kur.py" --remove
pause
