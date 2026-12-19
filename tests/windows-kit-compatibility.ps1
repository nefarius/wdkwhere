param(
    [Parameter(Mandatory)]
    [string] $ExpectedArchitecture,
    [string] $OlderBuild,
    [switch] $RequireWdk,
    [string] $ToolDll = (Join-Path $PSScriptRoot '../bin/net10.0/wdkwhere.dll')
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$ToolDll = (Resolve-Path -LiteralPath $ToolDll).Path

$defaultPath = & dotnet $ToolDll query
$architecture = Split-Path -Leaf $defaultPath
if ($architecture -ne $ExpectedArchitecture) {
    throw "Expected the default architecture to be $ExpectedArchitecture. Resolved path was $defaultPath"
}

$selectedBuild = Split-Path -Leaf (Split-Path -Parent $defaultPath)
$binRoot = Split-Path -Parent (Split-Path -Parent $defaultPath)
$installedBuilds = Get-ChildItem -LiteralPath $binRoot -Directory | ForEach-Object {
    $version = $null
    if ([version]::TryParse($_.Name, [ref] $version) -and
        (Test-Path -LiteralPath (Join-Path $_.FullName $ExpectedArchitecture) -PathType Container)) {
        $version
    }
}
$newestBuild = $installedBuilds | Sort-Object -Descending | Select-Object -First 1
if ($selectedBuild -ne $newestBuild.ToString()) {
    throw "Expected newest usable build $newestBuild. Resolved path was $defaultPath"
}
Write-Host "Default query selected SDK $selectedBuild ($architecture)."

if ($OlderBuild) {
    if ([version] $OlderBuild -ge $newestBuild) {
        throw "The requested older build $OlderBuild must precede $newestBuild."
    }
    $expectedPath = Join-Path $binRoot "$OlderBuild/$ExpectedArchitecture"
    $olderPath = & dotnet $ToolDll query --build $OlderBuild
    if ($olderPath -ne $expectedPath -or !(Test-Path -LiteralPath $olderPath -PathType Container)) {
        throw "Expected $expectedPath for the older SDK. Resolved path was $olderPath"
    }
    Write-Host "Exact query selected older SDK $OlderBuild."
}

if ($RequireWdk) {
    $includePath = & dotnet $ToolDll query --build $selectedBuild --subdir Include
    $libPath = & dotnet $ToolDll query --build $selectedBuild --subdir Lib
    foreach ($wdkFile in @((Join-Path $includePath 'km/ntddk.h'), (Join-Path $libPath "km/$architecture/ntoskrnl.lib"))) {
        if (!(Test-Path -LiteralPath $wdkFile -PathType Leaf)) {
            throw "Expected WDK file at $wdkFile"
        }
    }
    Write-Host "WDK headers and libraries found for $selectedBuild ($architecture)."
}

$PSNativeCommandUseErrorActionPreference = $false
$missingBuildResult = & dotnet $ToolDll query --build 0.0.0.0 2>&1 | Out-String
if ($LASTEXITCODE -ne 1 -or $missingBuildResult -notmatch 'No installed SDK path found') {
    throw "Expected a missing exact build error. $missingBuildResult"
}
exit 0
