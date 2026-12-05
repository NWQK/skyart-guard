@echo off
powershell.exe -NoProfile -Command "Start-Process -FilePath powershell.exe -Verb RunAs -ArgumentList '-NoProfile -STA -ExecutionPolicy Bypass -File ""%~dp0Setup.ps1""'"
