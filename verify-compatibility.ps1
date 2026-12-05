param(
    [Parameter(Mandatory)][string]$StableDir,
    [Parameter(Mandatory)][string]$BetaDir,
    [string]$GodotPath = (Join-Path $PSScriptRoot '../tools/megadot/MegaDot_v4.5.1-stable_mono_win64_console.exe'),
    [string]$DotnetRoot = 'C:/Program Files/dotnet'
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$StableDir = [IO.Path]::GetFullPath($StableDir)
$BetaDir = [IO.Path]::GetFullPath($BetaDir)
$GodotPath = [IO.Path]::GetFullPath($GodotPath)
$variables = @('APPDATA','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_ROOT','DOTNET_ROOT_X64','DOTNET_ROLL_FORWARD')
$saved = @{}
foreach($key in $variables) { $saved[$key] = [Environment]::GetEnvironmentVariable($key) }
Push-Location $PSScriptRoot
try {
    $output = Join-Path $PSScriptRoot '.build/compatibility'
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    $env:APPDATA = Join-Path $PSScriptRoot '.build/appdata'
    $env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.build'
    $env:NUGET_PACKAGES = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages'
    $targets = @(@{ Name='public'; Directory=$StableDir }, @{ Name='public-beta'; Directory=$BetaDir })
    foreach($target in $targets) {
        $gameDll = Join-Path $target.Directory 'data_sts2_windows_x86_64/sts2.dll'
        $target.Hash = (Get-FileHash -LiteralPath $gameDll -Algorithm SHA256).Hash
        dotnet build AstralEmotes.csproj -c Release -t:Rebuild "-p:GameDir=$($target.Directory)" --ignore-failed-sources
        if($LASTEXITCODE -ne 0) { throw "Build failed: $($target.Name)" }
        Copy-Item -LiteralPath '.godot/mono/temp/bin/Release/AstralEmotes.dll' -Destination (Join-Path $output "$($target.Name).dll") -Force
    }
    if($targets[0].Hash -eq $targets[1].Hash) { throw 'Both targets contain the same game DLL; cannot verify two versions.' }
    dotnet build tests/compat/CompatibilityProbe.csproj -c Debug --ignore-failed-sources
    if($LASTEXITCODE -ne 0) { throw 'Probe build failed' }
    # Isolate the already-installed .NET 9 runtime: older Harmony cannot run under .NET 10.
    $runtime = Get-ChildItem -LiteralPath (Join-Path $DotnetRoot 'shared/Microsoft.NETCore.App') -Directory | Where-Object Name -Like '9.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    $hostFxr = Get-ChildItem -LiteralPath (Join-Path $DotnetRoot 'host/fxr') -Directory | Where-Object Name -Like '9.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if(!$runtime -or !$hostFxr) { throw 'An installed .NET 9 runtime/hostfxr is required.' }
    $isolated = Join-Path $PSScriptRoot '.build/compat-runtime'
    New-Item -ItemType Directory -Path "$isolated/shared/Microsoft.NETCore.App","$isolated/host/fxr" -Force | Out-Null
    foreach($pair in @(@{ Path="$isolated/shared/Microsoft.NETCore.App/$($runtime.Name)"; Target=$runtime.FullName },@{ Path="$isolated/host/fxr/$($hostFxr.Name)"; Target=$hostFxr.FullName })) {
        if(!(Test-Path -LiteralPath $pair.Path)) { New-Item -ItemType Junction -Path $pair.Path -Target $pair.Target | Out-Null }
    }
    $env:DOTNET_ROOT = $isolated; $env:DOTNET_ROOT_X64 = $isolated; $env:DOTNET_ROLL_FORWARD = 'Major'
    $results = @()
    foreach($build in $targets) {
        foreach($runtimeTarget in $targets) {
            $mod = Join-Path $output "$($build.Name).dll"
            $gameData = Join-Path $runtimeTarget.Directory 'data_sts2_windows_x86_64'
            $log = & $GodotPath --headless --path (Join-Path $PSScriptRoot 'tests/compat') -- $gameData $mod 2>&1 | ForEach-Object { $_.ToString() }
            $code = $LASTEXITCODE
            $log | Set-Content -Encoding utf8NoBOM (Join-Path $output "$($build.Name)-on-$($runtimeTarget.Name).log")
            $log | Write-Output
            if($code -ne 0 -or !($log -match 'COMPAT PASS:') -or !($log -match 'LOBBY PASS:')) { throw "Probe failed: $($build.Name) on $($runtimeTarget.Name)" }
            $results += @{ Build=$build.Name; Runtime=$runtimeTarget.Name; GameSha256=$runtimeTarget.Hash; ModSha256=(Get-FileHash -LiteralPath $mod).Hash; Passed=$true }
        }
    }
    $results | ConvertTo-Json | Set-Content -Encoding utf8NoBOM (Join-Path $output 'verification.json')
} finally {
    foreach($key in $variables) { [Environment]::SetEnvironmentVariable($key,$saved[$key]) }
    Pop-Location
}
