@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
set "PATH=%SystemRoot%\System32;%SystemRoot%"
title idmLite
if not exist "%~dp0Video\runtime\python.exe" goto missing
if not exist "%~dp0Video\desktop.json" goto missing
if not exist "%~dp0idmLite.exe" goto missing
"%~dp0Video\runtime\python.exe" -I -B -X utf8 "%~dp0Video\yerel\kur.py" --guided
if not errorlevel 1 exit /b 0
echo Guvenligi kapatmayin. Normal indirme icin idmLite.exe dosyasini deneyin.
pause
exit /b 1
:missing
echo ZIP dosyasini once Tumunu ayikla ile acin. Video klasorunu silmeyin.
pause
exit /b 1
