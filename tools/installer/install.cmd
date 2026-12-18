@echo off
rem Horango installer step: unpack game.zip into the user's Programs folder and add a desktop shortcut.
setlocal
set "DEST=%LOCALAPPDATA%\Programs\Horango"
if not "%HORANGO_DEST%"=="" set "DEST=%HORANGO_DEST%"
echo Installing Horango to "%DEST%" ...
if exist "%DEST%\Horango.exe" rmdir /s /q "%DEST%"
if not exist "%DEST%" mkdir "%DEST%"
tar -xf "%~dp0game.zip" -C "%DEST%"
if errorlevel 1 (
  echo Install failed. Free disk space and try again.
  pause
  exit /b 1
)
copy /y "%~dp0uninstall.cmd" "%DEST%\uninstall.cmd" >nul
if "%HORANGO_NOSHORTCUT%"=="" powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\Horango.lnk');$s.TargetPath=$env:DEST+'\Horango.exe';$s.WorkingDirectory=$env:DEST;$s.Save()"
if "%HORANGO_NOLAUNCH%"=="" start "" "%DEST%\Horango.exe"
exit /b 0
