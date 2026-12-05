@echo off
echo This removes registered accounts and their personal records from local MathHub.
echo A database backup is created first. The bootstrap administrator is preserved.
set /p "mathhubResetAnswer=Type RESET to continue: "
if not "%mathhubResetAnswer%"=="RESET" exit /b 0
powershell.exe -NoProfile -File "%~dp0scripts\Reset-Accounts.ps1" -Apply
pause
