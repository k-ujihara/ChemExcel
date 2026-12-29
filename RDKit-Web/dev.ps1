# Run the add-in from this folder.
#
#   .\dev.ps1 -Register      once: trust the certificate and tell Excel about manifest.xml
#   .\dev.ps1                serve the add-in; leave it running while Excel is open
#   .\dev.ps1 -Unregister    undo -Register
#
# -Register changes two things, both for the current user only: it adds the certificate in
# .dev to Trusted Root Certification Authorities, which Windows asks about, and adds a value
# under HKCU\Software\Microsoft\Office\16.0\WEF\Developer.
# Windows asks again when -Unregister takes the certificate away.

param([switch]$Register, [switch]$Unregister)

$ErrorActionPreference = 'Stop'

$developer = 'HKCU:\Software\Microsoft\Office\16.0\WEF\Developer'
$manifest = "$PSScriptRoot\manifest.xml"
$id = ([xml](Get-Content -Raw $manifest)).OfficeApp.Id
$certificatePath = "$PSScriptRoot\.dev\cert.pem"
$python = "$PSScriptRoot\..\RDKit-Worker\dist\python\python.exe"

if ($Unregister) {
    if (Test-Path $developer) { Remove-ItemProperty $developer -Name $id -ErrorAction Ignore }
    # Excel remembers whose the functions are, and would refuse the published add-in the same names.
    $remembered = "$env:LOCALAPPDATA\Microsoft\Office\16.0\Wef\CustomFunctions\*\Registry\*\$id"
    if (Test-Path $remembered) { Remove-Item -Recurse -Force $remembered }
    if (Test-Path $certificatePath) {
        $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($certificatePath)
        if (Test-Path "Cert:\CurrentUser\Root\$($certificate.Thumbprint)") {
            # Not Remove-Item, which fails here: it does not let Windows ask about it.
            $store = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'CurrentUser')
            $store.Open('ReadWrite')
            $store.Remove($certificate)
            $store.Close()
        }
    }
    Write-Host 'Unregistered. Restart Excel.'
    return
}

if (-not (Test-Path $certificatePath) -or -not (Test-Path "$PSScriptRoot\lib\RDKit_minimal.wasm")) {
    & "$PSScriptRoot\setup.ps1"
}

if ($Register) {
    $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($certificatePath)
    if (-not (Test-Path "Cert:\CurrentUser\Root\$($certificate.Thumbprint)")) {
        $store = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'CurrentUser')
        $store.Open('ReadWrite')
        $store.Add($certificate)
        $store.Close()
    }
    if (-not (Test-Path $developer)) { New-Item -Force $developer | Out-Null }
    Set-ItemProperty $developer -Name $id -Value $manifest
    Write-Host 'Registered. Run .\dev.ps1, start Excel, and add it from Home > Add-ins.'
    return
}

if (-not (Test-Path $python)) { throw 'The server uses the Python of RDKit-Worker. Run RDKit-Worker\setup.ps1 first.' }
& $python -u "$PSScriptRoot\serve.py"
