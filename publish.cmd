@echo off
rem Erstellt die Programmordner im Ordner publish (wird bei Bedarf angelegt)
if not exist "%~dp0publish" mkdir "%~dp0publish"
if not exist "%~dp0dist" mkdir "%~dp0dist"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0publish.ps1" %*
pause
