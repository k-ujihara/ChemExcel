@echo off
rem Downloads the manifest of one version and tells Excel about it, for the current user only.
rem It replaces the version that is installed. uninstall.cmd undoes it.
setlocal
set "ID=01fb368c-2249-4083-bd0e-c14d450a3702"
set "URL=https://k-ujihara.github.io/ChemExcel/1.0.0/manifest.xml"
set "KEY=HKCU\Software\Microsoft\Office\16.0\WEF\Developer"
set "FOLDER=%LOCALAPPDATA%\RDKit for Excel"

if not exist "%FOLDER%\" mkdir "%FOLDER%"
"%SystemRoot%\System32\curl.exe" -fsSL -o "%FOLDER%\manifest.new" "%URL%" || goto failed
move /y "%FOLDER%\manifest.new" "%FOLDER%\manifest.xml" >nul || goto failed
"%SystemRoot%\System32\reg.exe" add "%KEY%" /v "%ID%" /t REG_SZ /d "%FOLDER%\manifest.xml" /f >nul || goto failed

echo RDKit for Excel is installed.
echo.
echo 1. Close Excel if it is open, and start it again.
echo 2. Choose Home ^> Add-ins ^> RDKit for Excel. This is needed only once.
echo 3. Try =RDKIT.STRUCTURE("c1ccccc1C")
echo.
pause
exit /b 0

:failed
if exist "%FOLDER%\manifest.new" del "%FOLDER%\manifest.new"
echo RDKit for Excel could not be installed. Check the Internet connection and try again.
echo.
pause
exit /b 1
