# Run the tests of checks\index.html in Microsoft Edge without a window, and fail if one fails.
#
#   .\checks\run.ps1               the add-in in this folder
#   .\checks\run.ps1 -Published    the add-in as publish.ps1 makes it, with RDKit.js from the
#                                  address it has there
#
# Needs PowerShell 7, and Python to serve the files.

param(
    [switch]$Published,
    [string]$Python = "$PSScriptRoot\..\..\RDKit-Worker\dist\python\python.exe"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not (Test-Path "$root\lib\RDKit_minimal.wasm")) { & "$root\setup.ps1" }
$temp = Join-Path ([IO.Path]::GetTempPath()) "rdkit-web-$([Guid]::NewGuid())"
if ($Published) {
    & "$root\publish.ps1" -Site "$temp\site"
    $root = (Get-ChildItem -Directory "$temp\site" | Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' }).FullName
    Copy-Item -Recurse $PSScriptRoot "$root\checks"
}

$port = 38517
$debugPort = 38518
$page = "http://127.0.0.1:$port/checks/index.html"
$server = Start-Process $Python -PassThru -WindowStyle Hidden -ArgumentList '-m', 'http.server', $port, '--bind', '127.0.0.1', '--directory', "`"$root`""
try {
    $edge = Start-Process "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe" -PassThru -ArgumentList '--headless=new', '--disable-gpu', '--no-first-run', "--user-data-dir=`"$temp\edge`"", "--remote-debugging-port=$debugPort", 'about:blank'
    $deadline = (Get-Date).AddSeconds(120)
    $tab = $null
    while (-not $tab) {
        if ((Get-Date) -gt $deadline) { throw 'Microsoft Edge did not start.' }
        Start-Sleep -Milliseconds 500
        try {
            Invoke-WebRequest -Method Head $page | Out-Null
            $tab = Invoke-RestMethod -Method Put "http://127.0.0.1:$debugPort/json/new?$page"
        } catch { }
    }

    $none = [Threading.CancellationToken]::None
    $socket = [Net.WebSockets.ClientWebSocket]::new()
    [void]$socket.ConnectAsync([Uri]$tab.webSocketDebuggerUrl, $none).GetAwaiter().GetResult()
    $expression = 'document.title === "Done" ? [summary, compared, ...document.querySelectorAll("#results li")].map(e => e.textContent).join("\n") : ""'
    $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = $expression } } | ConvertTo-Json -Compress
    $buffer = [byte[]]::new(1MB)
    $result = ''
    while (-not $result) {
        if ((Get-Date) -gt $deadline) { throw 'The tests did not finish.' }
        Start-Sleep -Milliseconds 500
        [void]$socket.SendAsync([ArraySegment[byte]]::new([Text.Encoding]::UTF8.GetBytes($request)), 'Text', $true, $none).GetAwaiter().GetResult()
        $length = 0
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer, $length, $buffer.Length - $length), $none).GetAwaiter().GetResult()
            $length += $received.Count
        } until ($received.EndOfMessage)
        $result = ([Text.Encoding]::UTF8.GetString($buffer, 0, $length) | ConvertFrom-Json).result.result.value
    }
    $socket.Dispose()
}
finally {
    if ($edge) { $edge.Kill($true); $edge.WaitForExit() }
    $server.Kill()
    $server.WaitForExit()
    Remove-Item -Recurse -Force $temp -ErrorAction Ignore
}

Write-Host $result
if ($result -notmatch '^[1-9]\d* passed, 0 failed') { throw 'Some tests failed.' }
