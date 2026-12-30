# Add the add-in to the site it is published on.
#
#   .\publish.ps1 -Site <folder>
#
#   index.html, ja.html, assets\              the front page, always made anew
#   install.cmd, uninstall.cmd, manifest.xml  what people download for the newest version
#   1.1.0\, 1.2.0\, ...                       the files of each version, with its own
#                                             install.cmd and manifest.xml
#
# <folder> holds what the site has now, which is the gh-pages branch. This only changes the
# folder; .github\workflows\web-addin.yml is what publishes it.
#
# A manifest points to the folder of its own version, and that folder never changes once it
# is there. So nobody's add-in changes until they install another version. To publish
# changes, raise the version in Shared\Versions.props.

param(
    [Parameter(Mandatory)][string]$Site,
    [string]$BaseUrl = 'https://k-ujihara.github.io/ChemExcel'
)

$ErrorActionPreference = 'Stop'

# Not the ID in manifest.xml, so Excel takes the published add-in and the one under
# development for two. Never change it: to Excel that would be yet another add-in.
$PublishedId = '01fb368c-2249-4083-bd0e-c14d450a3702'

$utf8 = New-Object Text.UTF8Encoding $false
$BaseUrl = $BaseUrl.TrimEnd('/')
$uri = $BaseUrl -as [Uri]
if (-not $uri -or $uri.Scheme -ne 'https' -or $uri.IsLoopback -or $uri.Query -or $uri.Fragment) {
    throw "BaseUrl has to be an https address other people can reach, not '$BaseUrl'."
}
$Site = (New-Item -ItemType Directory -Force $Site).FullName

$Version = ([xml][IO.File]::ReadAllText("$PSScriptRoot\..\Shared\Versions.props")).SelectSingleNode('//ChemExcelVersion').InnerText
if ($Version -notmatch '^[1-9]\d*\.\d+\.\d+$') { throw "The version has to look like 1.0.0, not '$Version'." }

if (-not (Test-Path "$PSScriptRoot\lib\RDKit_minimal.wasm")) {
    & "$PSScriptRoot\setup.ps1"
}

$rdkit = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\setup.ps1"), 'rdkit-([\d.]+)\.tgz').Groups[1].Value
if (-not $rdkit -or -not [IO.File]::ReadAllText("$PSScriptRoot\licenses\THIRD-PARTY.txt").Contains("RDKit.js $rdkit ")) {
    throw "licenses\THIRD-PARTY.txt is not about RDKit.js $rdkit. See Licences in README.md."
}

function Write-Script([string]$Name, [string]$Path, [string]$ManifestUrl) {
    $text = [IO.File]::ReadAllText("$PSScriptRoot\handout\$Name").Replace('@ID@', $PublishedId).Replace('@URL@', $ManifestUrl)
    # cmd.exe can lose its way in a file without CRLF.
    [IO.File]::WriteAllText($Path, ($text -replace '\r?\n', "`r`n"), $utf8)
}

# Everything one version consists of.
function New-AddIn([string]$Folder) {
    New-Item -ItemType Directory $Folder | Out-Null
    foreach ($item in 'taskpane.html', 'functions.json', 'src', 'assets', 'licenses') {
        Copy-Item -Recurse "$PSScriptRoot\$item" $Folder
    }
    Copy-Item "$PSScriptRoot\..\LICENSE" "$Folder\LICENSE"

    # RDKit.js is not on the site. It comes from the official package on npm, which jsDelivr
    # serves: always this version, and only if it is the same as what setup.ps1 has checked.
    $integrity = ('RDKit_minimal.js', 'RDKit_minimal.wasm' | ForEach-Object {
        $sha = [Security.Cryptography.SHA256]::Create()
        $hash = [Convert]::ToBase64String($sha.ComputeHash([IO.File]::ReadAllBytes("$PSScriptRoot\lib\$_")))
        "`"$_`": `"sha256-$hash`""
    }) -join ', '
    $local = 'const source = { address: "../lib/", integrity: {} };'
    $worker = [IO.File]::ReadAllText("$Folder\src\worker.js", $utf8)
    if (-not $worker.Contains($local)) { throw 'src\worker.js does not say where RDKit.js is in the way expected here.' }
    $worker = $worker.Replace($local, "const source = { address: `"https://cdn.jsdelivr.net/npm/@rdkit/rdkit@$rdkit/dist/`", integrity: { $integrity } };")
    [IO.File]::WriteAllText("$Folder\src\worker.js", $worker, $utf8)

    $source = [IO.File]::ReadAllText("$PSScriptRoot\manifest.xml", $utf8)
    $developmentId = ([xml]$source).OfficeApp.Id
    $text = $source.Replace('https://localhost:3443', "$BaseUrl/$Version").Replace($developmentId, $PublishedId)
    $text = $text.Replace('RDKit for Excel (prototype)', 'RDKit for Excel')
    $text = $text -replace '<Version>[^<]*</Version>', "<Version>$Version.0</Version>"
    if ($text -match 'localhost|prototype') { throw 'The manifest still speaks of the development add-in.' }
    [void][xml]$text
    [IO.File]::WriteAllText("$Folder\manifest.xml", $text, $utf8)
    Write-Script 'install.cmd' "$Folder\install.cmd" "$BaseUrl/$Version/manifest.xml"
}

function Get-Hashes([string]$Folder) {
    $hashes = @{}
    Get-ChildItem -Recurse -File $Folder | ForEach-Object {
        $hashes[$_.FullName.Substring($Folder.Length + 1)] = (Get-FileHash $_.FullName).Hash
    }
    $hashes
}

# Version 1.0.0 came before the folders. Its files are at the top of the site, where the
# manifests people have point to, and stay there. Its folder only holds its manifest, taken
# out of the zip file it was handed out in, and a script to install it.
$oldZip = "$Site\RDKit-for-Excel.zip"
if (Test-Path $oldZip) {
    $temp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
    Expand-Archive $oldZip $temp
    New-Item -ItemType Directory -Force "$Site\1.0.0" | Out-Null
    Move-Item "$temp\manifest.xml" "$Site\1.0.0\manifest.xml"
    Write-Script 'install.cmd' "$Site\1.0.0\install.cmd" "$BaseUrl/1.0.0/manifest.xml"
    Remove-Item -Recurse $temp
    Remove-Item $oldZip
}

$build = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
New-AddIn $build
if (Test-Path "$Site\$Version") {
    $new = Get-Hashes $build
    $old = Get-Hashes "$Site\$Version"
    $changed = @(@($new.Keys) + @($old.Keys) | Sort-Object -Unique | Where-Object { $new[$_] -ne $old[$_] })
    Remove-Item -Recurse $build
    Write-Host "$Version is already published. Only the front page is updated."
    if ($changed) {
        # GitHub Actions shows this on the page of the run.
        Write-Host "::warning::$Version is already published, so the changes to $($changed -join ', ') are not. Raise the version in Shared/Versions.props to publish them."
    }
}
else {
    Move-Item $build "$Site\$Version"
    Write-Host "Added $Version."
}

$versions = @(Get-ChildItem -Directory $Site | Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Name } -Descending | ForEach-Object { $_.Name })
$latest = $versions[0]

# The front page. taskpane.html, functions.json, src, lib and licenses beside it belong to
# 1.0.0, so nothing by those names may be put here.
Copy-Item "$Site\$latest\manifest.xml", "$Site\$latest\install.cmd" $Site
Write-Script 'uninstall.cmd' "$Site\uninstall.cmd" ''
New-Item -ItemType Directory -Force "$Site\assets" | Out-Null
Copy-Item "$PSScriptRoot\assets\page.css", "$PSScriptRoot\assets\icon-32.png" "$Site\assets"
Copy-Item "$PSScriptRoot\..\LICENSE" "$Site\LICENSE"
$items = ($versions | ForEach-Object {
    "  <li>${_}: <a href=`"$_/install.cmd`" download=`"install-$_.cmd`">install.cmd</a>, <a href=`"$_/manifest.xml`" download=`"manifest-$_.xml`">manifest.xml</a></li>"
}) -join "`n"
foreach ($name in 'index.html', 'ja.html') {
    $page = [IO.File]::ReadAllText("$PSScriptRoot\$name", $utf8)
    $page = $page.Replace('href="licenses/', "href=`"$latest/licenses/").Replace('{{VERSION}}', $latest).Replace('{{VERSIONS}}', $items)
    if ($page.Contains('{{')) { throw "$name still holds a placeholder." }
    [IO.File]::WriteAllText("$Site\$name", $page, $utf8)
}
