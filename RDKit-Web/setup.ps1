# Prepare what the web add-in needs to run from this machine.
#
#   lib\     RDKit.js
#   .dev\    a certificate for https://localhost, made here and good for nothing else
#
# Changes nothing outside this folder. dev.ps1 -Register is what makes Excel see it.

. "$PSScriptRoot\..\tools\Download.ps1"

$RDKitUrl = 'https://registry.npmjs.org/@rdkit/rdkit/-/rdkit-2026.9.3.tgz'
$RDKitSha512 = 'f79b5140ebffa2e55d8b5df6bee2c91a24c58415a47c23376d300d1d677a97b701ae88a56e435fadfa5a2a248cba210bcb68bdf131758119e505369e75b5d7ab'

$tools = "$PSScriptRoot\.tools"
$lib = "$PSScriptRoot\lib"
$dev = "$PSScriptRoot\.dev"

$package = "$tools\" + (Split-Path -Leaf $RDKitUrl)
Get-VerifiedFile $RDKitUrl $package SHA512 $RDKitSha512
if (Test-Path "$tools\rdkit") { Remove-Item -Recurse -Force "$tools\rdkit" }
Expand-Zip $package "$tools\rdkit"
New-Item -ItemType Directory -Force $lib | Out-Null
Copy-Item "$tools\rdkit\package\dist\RDKit_minimal.js", "$tools\rdkit\package\dist\RDKit_minimal.wasm" $lib

if (-not (Test-Path "$dev\cert.pem")) {
    if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Making the certificate needs PowerShell 7 (pwsh).' }
    New-Item -ItemType Directory -Force $dev | Out-Null
    $key = [Security.Cryptography.RSA]::Create(2048)
    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
        'CN=localhost, O=ChemExcel development', $key,
        [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $names = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
    $names.AddDnsName('localhost')
    $request.CertificateExtensions.Add($names.Build())
    # Not a certificate authority: trusting it lets it vouch for localhost and nothing more.
    $request.CertificateExtensions.Add(
        [Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
    $usage = [Security.Cryptography.OidCollection]::new()
    [void]$usage.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
    $request.CertificateExtensions.Add(
        [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage, $false))
    $certificate = $request.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-1), [DateTimeOffset]::Now.AddYears(1))
    [IO.File]::WriteAllText("$dev\key.pem", $key.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllText("$dev\cert.pem", $certificate.ExportCertificatePem())
}

Write-Host "RDKit-Web is ready."
