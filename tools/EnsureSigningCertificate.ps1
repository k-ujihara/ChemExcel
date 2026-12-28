# Makes the certificate that signs an add-in's Office manifests, if it is not there,
# and prints its thumbprint, which the build needs.
#
# Office refuses to build a VSTO add-in whose manifests are unsigned, so a certificate
# has to exist before the build. The one made here is self-signed and is not evidence
# of who published the add-in: the installer registers the add-in for the whole
# machine, which is what Office trusts. To ship a real code-signing certificate, put
# its .pfx at the path below before building.
#
# The certificate is not kept in version control: it is made on the machine that
# builds, and .gitignore keeps it out.

[CmdletBinding()]
param(
    # Where the .pfx goes, for example CDK-ExcelAddIn\CDK-ExcelAddIn_TemporaryKey.pfx.
    [Parameter(Mandatory = $true)][string] $Path,

    # The name the certificate is issued to.
    [Parameter(Mandatory = $true)][string] $Subject
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$folder = Split-Path -Parent $Path
if ($folder -and -not (Test-Path -LiteralPath $folder)) {
    New-Item -ItemType Directory -Path $folder | Out-Null
}

if (-not (Test-Path -LiteralPath $Path)) {
    # Twenty years: a build certificate that expires turns into a build that fails one
    # morning for no reason anybody remembers.
    $made = New-SelfSignedCertificate `
        -Subject "CN=$Subject" `
        -Type CodeSigningCert `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -NotAfter (Get-Date).AddYears(20)

    try {
        # No password: MSBuild reads the file unattended, and a password written beside
        # it in the project file would protect nothing.
        $bytes = $made.Export(
            [Security.Cryptography.X509Certificates.X509ContentType]::Pfx, '')
        [IO.File]::WriteAllBytes($Path, $bytes)
    }
    finally {
        Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($made.Thumbprint)" -Force
    }
}

# Signing looks the certificate up in the personal store by thumbprint, so it has to be
# there, and the private key has to come with it.
$certificate = New-Object Security.Cryptography.X509Certificates.X509Certificate2 `
    -ArgumentList $Path, '', ('PersistKeySet', 'UserKeySet')

if (-not (Test-Path -LiteralPath "Cert:\CurrentUser\My\$($certificate.Thumbprint)")) {
    $store = New-Object Security.Cryptography.X509Certificates.X509Store 'My', 'CurrentUser'
    $store.Open('ReadWrite')
    try {
        $store.Add($certificate)
    }
    finally {
        $store.Close()
    }
}

# The only thing written to the output: the build reads it as a property.
Write-Output $certificate.Thumbprint
