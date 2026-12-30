@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
set "PATH=%SystemRoot%\System32;%SystemRoot%"
if not exist "%~dp0Video\runtime\python.exe" goto missing
"%~dp0Video\runtime\python.exe" -I -B -X utf8 "%~dp0Video\yerel\kur.py" --remove
set "RC=%errorlevel%"
if /i not "%~1"=="--no-open" pause
exit /b %RC%
:missing
echo ZIP dosyasini once Tumunu ayikla ile acin. Video klasorunu silmeyin.
if /i not "%~1"=="--no-open" pause
exit /b 1
