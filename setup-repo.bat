@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup-repo.ps1" %*
pause
