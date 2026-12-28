# Prepare the Python worker of RDKit-Excel in RDKit-Worker\dist.
#
#   dist\python\             embeddable Python with RDKit
#   dist\rdkit_worker.py     the worker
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
$installed = "$python\requirements.txt"

$upToDate = (Test-Path $installed) -and ((Get-FileHash $installed).Hash -eq (Get-FileHash $requirements).Hash)
if (-not $upToDate) {
    Get-VerifiedFile $PythonUrl "$tools\python.zip" SHA256 $PythonSha256
    Get-VerifiedFile $PipUrl "$tools\pip-26.3.1-py3-none-any.whl" SHA256 $PipSha256

    if (Test-Path $python) { Remove-Item -Recurse -Force $python }
    Expand-Zip "$tools\python.zip" $python
    # The ._pth file isolates this Python from PYTHONPATH and other installations.
    Add-Content -Encoding Ascii (Get-ChildItem "$python\python*._pth").FullName "Lib\site-packages"

    Invoke-Native "$python\python.exe" @("$tools\pip-26.3.1-py3-none-any.whl/pip", 'install', '--no-cache-dir', '--disable-pip-version-check', '--only-binary', ':all:', '--target', "$python\Lib\site-packages", '-r', $requirements)
    Copy-Item $requirements $installed
}

Copy-Item "$PSScriptRoot\rdkit_worker.py" "$dist\rdkit_worker.py"

# The worker is the only place a worksheet function is declared. Ask it what it offers,
# and keep the answer beside it: the add-in embeds this and registers exactly that list.
$manifest = & "$python\python.exe" "$dist\rdkit_worker.py" --manifest
if ($LASTEXITCODE -ne 0 -or -not $manifest) { throw 'The RDKit worker could not list its functions.' }
[IO.File]::WriteAllText("$dist\functions.json", ($manifest -join [Environment]::NewLine), (New-Object Text.UTF8Encoding $false))

# Written last: its timestamp tells MSBuild that dist is up to date.
(Get-Item "$dist\functions.json").LastWriteTime = Get-Date
Write-Host "RDKit worker is ready in $dist"
