# Shared by CDK-Worker\setup.ps1 and RDKit-Worker\setup.ps1.

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# Download $Url to $Path unless it is already there, and verify its checksum.
function Get-VerifiedFile([string]$Url, [string]$Path, [string]$Algorithm, [string]$Hash) {
    if (-not (Test-Path $Path)) {
        New-Item -ItemType Directory -Force (Split-Path $Path) | Out-Null
        Write-Host "Downloading $Url"
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile "$Path.part"
        Move-Item "$Path.part" $Path
    }
    $actual = (Get-FileHash -Algorithm $Algorithm $Path).Hash
    if ($actual -ne $Hash) {
        Remove-Item $Path
        throw "Checksum mismatch for $Url (expected $Hash, got $actual)."
    }
}

# Extract a zip into $Destination. Extraction is done in a temporary directory,
# so that an interrupted run never leaves a half-extracted $Destination.
function Expand-Zip([string]$Zip, [string]$Destination, [switch]$StripTopDirectory) {
    $temp = "$Destination.tmp"
    if (Test-Path $temp) { Remove-Item -Recurse -Force $temp }
    New-Item -ItemType Directory -Force $temp | Out-Null
    & "$env:SystemRoot\System32\tar.exe" -xf $Zip -C $temp
    if ($LASTEXITCODE -ne 0) { throw "Failed to extract $Zip." }
    if ($StripTopDirectory) {
        Move-Item (Get-ChildItem -Directory $temp | Select-Object -First 1).FullName $Destination
        Remove-Item -Recurse -Force $temp
    }
    else {
        Move-Item $temp $Destination
    }
}

function Invoke-Native([string]$File, [string[]]$Arguments) {
    # Windows PowerShell turns stderr output of native commands into errors.
    $ErrorActionPreference = 'Continue'
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File failed with exit code $LASTEXITCODE." }
}

# Lays the licences beside a worker: those of its parts, and that of ChemExcel itself.
function Copy-Licenses([string]$Source, [string]$Dist) {
    New-Item -ItemType Directory -Force "$Dist\licenses" | Out-Null
    Copy-Item "$Source\*" "$Dist\licenses"
    Copy-Item "$PSScriptRoot\..\LICENSE" "$Dist\licenses\LICENSE"
}
