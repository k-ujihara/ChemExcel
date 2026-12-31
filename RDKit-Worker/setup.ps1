# Prepare the Python worker of RDKit-Excel in RDKit-Worker\dist.
#
#   dist\python\             embeddable Python with RDKit
#   dist\rdkit_worker.py     the worker
#   dist\licenses\           the licences of all of these, which the installer passes on
#
# Python is downloaded into RDKit-Worker; nothing is installed on the system.
# Visual Studio runs this script automatically when the worker is missing or out of date.

. "$PSScriptRoot\..\tools\Download.ps1"

$PythonUrl = 'https://www.python.org/ftp/python/3.13.14/python-3.13.14-embed-amd64.zip'
$PythonSha256 = '90b4e5b9898b72d744650524bff92377c367f44bd5fbd09e3148656c080ad907'
$PipUrl = 'https://files.pythonhosted.org/packages/py3/p/pip/pip-26.3.1-py3-none-any.whl'
$PipSha256 = '5a08f47025d7d2502ca1434017098ba9ad26ab253cbfde8065aa4accc0d22afb'

$tools = "$PSScriptRoot\.tools"
$dist = "$PSScriptRoot\dist"
$python = "$dist\python"
$requirements = "$PSScriptRoot\requirements.txt"

# What the Python folder was made from: this script and the list of packages.
$stamp = "$tools\python.stamp"
$wanted = (Get-FileHash $PSCommandPath, $requirements).Hash -join ' '
$upToDate = (Test-Path "$python\python.exe") -and (Test-Path $stamp) -and ((Get-Content $stamp) -eq $wanted)
if (-not $upToDate) {
    Get-VerifiedFile $PythonUrl "$tools\python.zip" SHA256 $PythonSha256
    Get-VerifiedFile $PipUrl "$tools\pip-26.3.1-py3-none-any.whl" SHA256 $PipSha256

    if (Test-Path $python) { Remove-Item -Recurse -Force $python }
    Expand-Zip "$tools\python.zip" $python
    # The ._pth file isolates this Python from PYTHONPATH and other installations.
    Add-Content -Encoding Ascii (Get-ChildItem "$python\python*._pth").FullName "Lib\site-packages"

    Invoke-Native "$python\python.exe" @("$tools\pip-26.3.1-py3-none-any.whl/pip", 'install', '--no-compile', '--no-cache-dir', '--disable-pip-version-check', '--only-binary', ':all:', '--target', "$python\Lib\site-packages", '-r', $requirements)
    # Command line tools, which the worker does not use and which hold this folder's path.
    Remove-Item -Recurse -Force "$python\Lib\site-packages\bin" -ErrorAction SilentlyContinue

    # Compiled here because nobody may write to the folder it is installed in. The paths in
    # the result start at the Python folder, not at the one it was built in, and it does not
    # go by the dates of the sources, which an installer changes.
    Invoke-Native "$python\python.exe" @('-m', 'compileall', '-q', '-f', '-s', $python, '--invalidation-mode', 'unchecked-hash', "$python\Lib\site-packages")
    Set-Content $stamp $wanted
}

# Everything here goes into the installer, so whatever else was left here goes away.
Get-ChildItem $dist | Where-Object { $_.Name -ne 'python' } | Remove-Item -Recurse -Force
Copy-Item "$PSScriptRoot\rdkit_worker.py" "$dist\rdkit_worker.py"

# The installer hands Python and these packages on, so each has to come with its licence. One
# that THIRD-PARTY.txt has no heading for is new, or a new version: look up its licence, and
# those of the libraries inside it, and add them. RDKit writes 2026.09.3 where pip has 2026.9.3.
$notices = Get-Content -Encoding UTF8 "$PSScriptRoot\licenses\THIRD-PARTY.txt" | ForEach-Object { $_.Trim() -replace '\.0+(?=\d)', '.' }
$parts = @(Get-ChildItem "$python\Lib\site-packages" -Filter *.dist-info | ForEach-Object { $_.Name -replace '-([^-]+)\.dist-info$', ' $1' })
if (-not $parts) { throw 'No Python packages were found to look up in THIRD-PARTY.txt.' }
$parts += "Python $((Get-Item "$python\python.exe").VersionInfo.ProductVersion)"
$unnamed = $parts | Where-Object { $notices -notcontains $_ }
if ($unnamed) { throw "RDKit-Worker\licenses\THIRD-PARTY.txt does not name: $($unnamed -join ', ')" }
Copy-Licenses "$PSScriptRoot\licenses" $dist

# The worker is the only place a worksheet function is declared. Ask it what it offers,
# and keep the answer beside it: the add-in embeds this and registers exactly that list.
$manifest = & "$python\python.exe" "$dist\rdkit_worker.py" --manifest
if ($LASTEXITCODE -ne 0 -or -not $manifest) { throw 'The RDKit worker could not list its functions.' }
[IO.File]::WriteAllText("$dist\functions.json", ($manifest -join [Environment]::NewLine), (New-Object Text.UTF8Encoding $false))

# Written last: its timestamp tells MSBuild that dist is up to date.
(Get-Item "$dist\functions.json").LastWriteTime = Get-Date
Write-Host "RDKit worker is ready in $dist"
