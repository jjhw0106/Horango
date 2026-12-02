@echo off
rem Horango asset board - double-click to open (no console window stays open)
cd /d "%~dp0"
set "PYW=%LOCALAPPDATA%\Programs\Python\Python312\pythonw.exe"
if not exist "%PYW%" set "PYW=pythonw.exe"
start "" "%PYW%" "%~dp0server.py" --open
exit /b 0
