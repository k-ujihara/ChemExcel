@echo off
rem Tells Excel about the manifest.xml next to this file, for the current user only.
rem Keeps a copy of it, so this folder may be deleted afterwards. unregister.cmd undoes it.
setlocal
set "ID=@ID@"
set "KEY=HKCU\Software\Microsoft\Office\16.0\WEF\Developer"
set "FOLDER=%LOCALAPPDATA%\RDKit for Excel"

if not exist "%~dp0manifest.xml" goto alone
if not exist "%FOLDER%\" mkdir "%FOLDER%"
copy /y "%~dp0manifest.xml" "%FOLDER%\manifest.xml" >nul || goto failed
"%SystemRoot%\System32\reg.exe" add "%KEY%" /v "%ID%" /t REG_SZ /d "%FOLDER%\manifest.xml" /f >nul || goto failed

echo RDKit for Excel is registered.
echo.
echo 1. Close Excel if it is open, and start it again.
echo 2. Choose Home ^> Add-ins ^> RDKit for Excel. This is needed only once.
echo 3. Try =RDKIT.STRUCTURE("c1ccccc1C")
echo.
pause
exit /b 0

:alone
echo manifest.xml is not next to this file. If they came in a zip file, extract all of it first.
echo.
pause
exit /b 1

:failed
echo RDKit for Excel could not be registered.
echo.
pause
exit /b 1
