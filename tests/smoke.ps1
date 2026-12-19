param(
    [string] $ToolDll = (Join-Path $PSScriptRoot '../bin/net10.0/wdkwhere.dll'),
    [string] $ToolExe,
    [switch] $RequireSdk
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if ($ToolExe) {
    $toolCommand = (Resolve-Path -LiteralPath $ToolExe).Path
    $toolArguments = @()
} else {
    $toolCommand = 'dotnet'
    $toolArguments = @((Resolve-Path -LiteralPath $ToolDll).Path)
}

function Invoke-Tool {
    $output = & $toolCommand @toolArguments @args 2>&1 | Out-String
    [pscustomobject] @{ Output = $output.Trim(); ExitCode = $LASTEXITCODE }
}

$result = Invoke-Tool run --help
if ($result.ExitCode -ne 0 -or $result.Output -notmatch 'filename') {
    throw "Run help failed ($($result.ExitCode)). $($result.Output)"
}

foreach ($arguments in @(@('query', '--unknown'), @('query', '--arch', 'invalid'), @('run'))) {
    $result = Invoke-Tool @arguments
    if ($result.ExitCode -eq 0 -or $result.Output -notmatch 'ERROR\(S\)') {
        throw "Expected a parse error for '$arguments'. $($result.Output)"
    }
}

$result = Invoke-Tool
if (!$RequireSdk) {
    $expectedError = if ($IsWindows) { 'KitsRoot10 registry value not found' } else { 'only useful on Windows' }
    if ($result.ExitCode -ne 1 -or $result.Output -notmatch $expectedError) {
        throw "Expected SDK discovery to fail. $($result.Output)"
    }
    Write-Host 'CLI smoke tests passed without a Windows SDK.'
    exit 0
}

$sdkBin = $result.Output
if ($result.ExitCode -ne 0 -or !(Test-Path -LiteralPath $sdkBin -PathType Container)) {
    throw "Default SDK query failed. $sdkBin"
}

$architecture = (Split-Path -Leaf $sdkBin).ToLowerInvariant()
$build = Split-Path -Leaf (Split-Path -Parent $sdkBin)
$result = Invoke-Tool query --build $build --arch $architecture
if ($result.ExitCode -ne 0 -or $result.Output -ne $sdkBin) {
    throw "Exact SDK query failed. $($result.Output)"
}

foreach ($subdir in @('Include', 'Lib')) {
    $result = Invoke-Tool query --build $build --subdir $subdir
    if ($result.ExitCode -ne 0 -or (Split-Path -Leaf $result.Output) -ne $build -or
        !(Test-Path -LiteralPath $result.Output -PathType Container)) {
        throw "Expected a version directory for $subdir. $($result.Output)"
    }
}

$result = Invoke-Tool run --arch $architecture wdkwhere-missing-test-command
if ($result.ExitCode -ne 1 -or $result.Output -notmatch 'for command not found') {
    throw "Expected a missing command error. $($result.Output)"
}

$signtool = Join-Path $sdkBin 'signtool.exe'
$childArguments = @('verify', '--build=not-a-wdkwhere-build', 'file with spaces.exe')
$expected = (& $signtool @childArguments 2>&1 | Out-String).Trim()
$expectedExitCode = $LASTEXITCODE
$result = Invoke-Tool run --arch $architecture signtool @childArguments
if ($result.ExitCode -ne $expectedExitCode -or $result.Output -ne $expected) {
    throw "SignTool output or exit code changed when invoked through wdkwhere. $($result.Output)"
}

Write-Host "Windows SDK smoke tests passed for build $build ($architecture)."
exit 0
