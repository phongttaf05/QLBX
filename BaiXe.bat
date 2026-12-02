@echo off
setlocal
set "action="
if "%~1"=="" goto menu
for %%a in (start stop restart) do if /i "%~1"=="%%a" set "action=%%a"
if defined action goto run
echo BaiXe.bat [start^|stop^|restart]
exit /b 2

:menu
echo 1. Mo web va Python AI
echo 2. Dong web va Python AI
echo 3. Khoi dong lai ca hai
echo 4. Thoat menu
choice /c 1234 /n /m "Chon [1-4]: "
if errorlevel 4 exit /b 0
if errorlevel 3 (set "action=restart") else if errorlevel 2 (set "action=stop") else (set "action=start")

:run
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\BaiXe.ps1" %action%
set "result=%errorlevel%"
if "%~1"=="" goto menu
exit /b %result%
