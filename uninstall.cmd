@echo off
rem Undoes install.cmd.
setlocal
set "ID=01fb368c-2249-4083-bd0e-c14d450a3702"
set "KEY=HKCU\Software\Microsoft\Office\16.0\WEF\Developer"
set "FOLDER=%LOCALAPPDATA%\RDKit for Excel"

"%SystemRoot%\System32\reg.exe" query "%KEY%" /v "%ID%" >nul 2>&1 || goto files
"%SystemRoot%\System32\reg.exe" delete "%KEY%" /v "%ID%" /f >nul || goto failed

:files
if exist "%FOLDER%\manifest.xml" del "%FOLDER%\manifest.xml"
if exist "%FOLDER%\manifest.xml" goto failed
if exist "%FOLDER%\" rmdir "%FOLDER%"

echo RDKit for Excel is not installed any more. Close Excel if it is open, and start it again.
echo.
pause
exit /b 0

:failed
echo RDKit for Excel could not be uninstalled.
echo.
pause
exit /b 1
