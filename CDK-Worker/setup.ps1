# Build the Java worker of CDK-Excel into CDK-Worker\dist.
#
#   dist\cdk-worker.jar   the worker
#   dist\lib\*.jar        CDK, OPSIN and their dependencies
#   dist\jre\             minimal Java runtime made by jlink
#   dist\licenses\        the licences of all of these, which the installer passes on
#
# JDK and Maven are downloaded into CDK-Worker\.tools; nothing is installed on the system.
# Visual Studio runs this script automatically when the worker is missing or out of date.

. "$PSScriptRoot\..\tools\Download.ps1"

$JdkUrl = 'https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jdk_x64_windows_hotspot_21.0.13.1_2.zip'
$JdkSha256 = 'bbebea1469996b276683c9299c227b294f85c847039c82633218186a4ad4fbf2'
$MavenUrl = 'https://repo1.maven.org/maven2/org/apache/maven/apache-maven/3.9.16/apache-maven-3.9.16-bin.zip'
$MavenSha512 = 'ed41650d42485cfc243fad22158caf9cbb5dc408ce7a09ddb94dd42a019de929ca43065bfa450612cf12bf78b5cafa3884b96c090de326ff590448c933454af3'

# Modules used by CDK, OPSIN and jna-inchi.
$JreModules = 'java.base,java.desktop,java.logging,java.management,java.naming,java.sql,java.xml,jdk.unsupported,jdk.charsets'

$tools = "$PSScriptRoot\.tools"
$dist = "$PSScriptRoot\dist"
$jdk = "$tools\jdk"
$maven = "$tools\maven"

if (-not (Test-Path $jdk)) {
    Get-VerifiedFile $JdkUrl "$tools\jdk.zip" SHA256 $JdkSha256
    Expand-Zip "$tools\jdk.zip" $jdk -StripTopDirectory
}
if (-not (Test-Path $maven)) {
    Get-VerifiedFile $MavenUrl "$tools\maven.zip" SHA512 $MavenSha512
    Expand-Zip "$tools\maven.zip" $maven -StripTopDirectory
}

New-Item -ItemType Directory -Force $dist | Out-Null
if (-not (Test-Path "$dist\jre")) {
    Invoke-Native "$jdk\bin\jlink.exe" @('--add-modules', $JreModules, '--strip-debug', '--no-header-files', '--no-man-pages', '--compress', 'zip-6', '--output', "$dist\jre")
}

$env:JAVA_HOME = $jdk
Invoke-Native "$maven\bin\mvn.cmd" @('-B', '-q', '-f', "$PSScriptRoot\pom.xml", 'clean', 'package')

if (Test-Path "$dist\lib") { Remove-Item -Recurse -Force "$dist\lib" }
Copy-Item -Recurse "$PSScriptRoot\target\lib" "$dist\lib"
Copy-Item "$PSScriptRoot\target\cdk-worker.jar" "$dist\cdk-worker.jar"

# The installer hands these libraries on, so each has to come with its licence. One that
# THIRD-PARTY.txt does not name is new, or a new version: look its licence up and add it.
$notices = Get-Content -Encoding UTF8 "$PSScriptRoot\licenses\THIRD-PARTY.txt" | ForEach-Object { $_.Trim() }
$unnamed = Get-ChildItem "$dist\lib" -Filter *.jar | Where-Object { $notices -notcontains "- $($_.Name)" }
if ($unnamed) { throw "CDK-Worker\licenses\THIRD-PARTY.txt does not name: $($unnamed.Name -join ', ')" }
Copy-Licenses "$PSScriptRoot\licenses" $dist

# The worker is the only place a worksheet function is declared. Ask it what it offers,
# and keep the answer beside it: the add-in embeds this and registers exactly that list.
$manifest = & "$dist\jre\bin\java.exe" -cp "$dist\cdk-worker.jar;$dist\lib\*" chemexcel.worker.Main --manifest
if ($LASTEXITCODE -ne 0 -or -not $manifest) { throw 'The CDK worker could not list its functions.' }
[IO.File]::WriteAllText("$dist\functions.json", ($manifest -join [Environment]::NewLine), (New-Object Text.UTF8Encoding $false))

# Written last: its timestamp tells MSBuild that dist is up to date.
(Get-Item "$dist\functions.json").LastWriteTime = Get-Date
Write-Host "CDK worker is ready in $dist"
