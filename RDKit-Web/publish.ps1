# Put together what to upload, for people who do not run the add-in from this folder.
#
#   .\publish.ps1 -BaseUrl https://k-ujihara.github.io/ChemExcel
#
#   publish\site\           what goes to that address, as it is
#   publish\manifest.xml    what goes to the people, or to whoever deploys it to them
#   publish\*.cmd           what goes with it when each person registers it on their own PC
#   publish\site\RDKit-for-Excel.zip    those three, for people to download
#
# Uploads nothing. Everything in publish\ is made anew each time.

param(
    [Parameter(Mandatory)][string]$BaseUrl,
    # Raise it when the manifest changes: Excel keeps the one it has for the same version.
    [string]$Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'

# Not the ID in manifest.xml, so Excel takes the published add-in and the one under
# development for two. Never change it: to Excel that would be yet another add-in.
$PublishedId = '01fb368c-2249-4083-bd0e-c14d450a3702'

$BaseUrl = $BaseUrl.TrimEnd('/')
$uri = $BaseUrl -as [Uri]
if (-not $uri -or $uri.Scheme -ne 'https' -or $uri.IsLoopback -or $uri.Query -or $uri.Fragment) {
    throw "BaseUrl has to be an https address other people can reach, not '$BaseUrl'."
}
if ($Version -notmatch '^[1-9]\d*(\.\d+){3}$') { throw "Version has to look like 1.0.0.0, not '$Version'." }

if (-not (Test-Path "$PSScriptRoot\lib\RDKit_minimal.wasm")) {
    & "$PSScriptRoot\setup.ps1"
}

$rdkit = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\setup.ps1"), 'rdkit-([\d.]+)\.tgz').Groups[1].Value
if (-not $rdkit -or -not [IO.File]::ReadAllText("$PSScriptRoot\licenses\THIRD-PARTY.txt").Contains("RDKit.js $rdkit ")) {
    throw "licenses\THIRD-PARTY.txt is not about RDKit.js $rdkit. See Licences in README.md."
}

$publish = "$PSScriptRoot\publish"
$site = "$publish\site"
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
New-Item -ItemType Directory -Force $site | Out-Null

foreach ($item in 'index.html', 'ja.html', 'taskpane.html', 'functions.json', 'src', 'lib', 'assets') {
    Copy-Item -Recurse "$PSScriptRoot\$item" $site
}
# RDKit.js may be passed on as long as the licences of its parts go with it, and its package
# has none. The task pane links to them.
Copy-Item "$PSScriptRoot\licenses\RDKit.txt" "$site\lib\LICENSE"
Copy-Item -Recurse "$PSScriptRoot\licenses" $site
Copy-Item "$PSScriptRoot\..\LICENSE" "$site\LICENSE"
# Tells GitHub Pages to serve the files as they are rather than build a site from them.
New-Item -ItemType File "$site\.nojekyll" | Out-Null

$utf8 = New-Object Text.UTF8Encoding $false
$source = [IO.File]::ReadAllText("$PSScriptRoot\manifest.xml", $utf8)
$developmentId = ([xml]$source).OfficeApp.Id
$text = $source.Replace('https://localhost:3443', $BaseUrl).Replace($developmentId, $PublishedId)
$text = $text.Replace('RDKit for Excel (prototype)', 'RDKit for Excel')
$text = $text -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
if ($text -match 'localhost|prototype') { throw 'The manifest still speaks of the development add-in.' }
[void][xml]$text
[IO.File]::WriteAllText("$publish\manifest.xml", $text, $utf8)

foreach ($name in 'register.cmd', 'unregister.cmd') {
    # cmd.exe can lose its way in a file without CRLF.
    $script = [IO.File]::ReadAllText("$PSScriptRoot\handout\$name").Replace('@ID@', $PublishedId)
    [IO.File]::WriteAllText("$publish\$name", ($script -replace '\r?\n', "`r`n"), $utf8)
}

Compress-Archive "$publish\manifest.xml", "$publish\register.cmd", "$publish\unregister.cmd" "$site\RDKit-for-Excel.zip"

$size = (Get-ChildItem -Recurse -File $site | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Upload what is in {0} ({1:N1} MB) to {2}" -f $site, $size, $BaseUrl)
Write-Host "Once $BaseUrl/taskpane.html opens in a browser, people can start from $BaseUrl/RDKit-for-Excel.zip"
