@echo off
setlocal
title Insanity Toolbox
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -STA -ExecutionPolicy RemoteSigned -File "%~dp0Insanity Console.ps1"
if errorlevel 1 pause
