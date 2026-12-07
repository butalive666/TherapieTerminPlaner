@echo off
rem Erstellt den Windows-Installer (Setup .exe) und eine portable .zip im Ordner dist
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0packaging\windows\build-windows.ps1"
pause
