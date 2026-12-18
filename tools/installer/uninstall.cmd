@echo off
rem Removes the Horango game folder and desktop shortcut. Save files (LocalLow\Horango) are kept.
setlocal
set "DEST=%~dp0"
if not exist "%DEST%Horango.exe" exit /b 1
del "%USERPROFILE%\Desktop\Horango.lnk" 2>nul
powershell -NoProfile -Command "$d=[Environment]::GetFolderPath('Desktop')+'\Horango.lnk'; if(Test-Path $d){Remove-Item $d}"
cd /d "%TEMP%"
start "" /b cmd /c "timeout /t 1 >nul & rmdir /s /q "%DEST%""
