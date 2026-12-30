@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
set "MODE="
if /i "%~1"=="--no-open" set "MODE=--no-open"
set "PATH=%SystemRoot%\System32;%SystemRoot%"
if not exist "%~dp0Video\runtime\python.exe" goto missing
if not exist "%~dp0Video\desktop.json" goto missing
if not exist "%~dp0idmLite.exe" goto missing
echo idmLite - Chrome baglantisi, kurulum ve onarim
if not defined MODE echo Guncellemelerde ilk kullanimdan once 00-BASLA dosyasindan 3'u secin.
"%~dp0Video\runtime\python.exe" -I -B -X utf8 "%~dp0Video\yerel\kur.py" %MODE%
set "RC=%errorlevel%"
if not "%RC%"=="0" echo Manuel indirme icin idmLite.exe dosyasini acin. Guvenligi kapatmayin.
if not defined MODE pause
exit /b %RC%
:missing
echo ZIP dosyasini once Tumunu ayikla ile acin. Video klasorunu silmeyin.
if not defined MODE pause
exit /b 1
