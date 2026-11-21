param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
Push-Location $PSScriptRoot
$savedEnvironment = @{}
foreach ($key in @('APPDATA', 'DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'DOTNET_CLI_TELEMETRY_OPTOUT')) {
    $savedEnvironment[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    $env:APPDATA = Join-Path $PSScriptRoot '.build/appdata'
    $env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.build'
    $env:NUGET_PACKAGES = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    dotnet build AstralEmotes.csproj -c Release "-p:GameDir=$GameDir" --ignore-failed-sources
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    $destination = Join-Path $PSScriptRoot 'dist/AstralEmotes'
    New-Item -ItemType Directory -Path "$destination/assets" -Force | Out-Null
    Copy-Item -LiteralPath '.godot/mono/temp/bin/Release/AstralEmotes.dll' -Destination $destination
    Copy-Item -LiteralPath 'AstralEmotes.json' -Destination $destination
    Copy-Item -LiteralPath 'release/README.md' -Destination $destination -Force
    # Older builds staged developer docs here; the staging directory is reused.
    $legacyDesign = Join-Path $destination 'design'
    if (Test-Path -LiteralPath $legacyDesign) {
        $resolvedDesign = (Resolve-Path -LiteralPath $legacyDesign).ProviderPath
        $expectedDesign = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'dist/AstralEmotes/design'))
        if ($resolvedDesign -ne $expectedDesign) { throw "Unexpected staging path: $resolvedDesign" }
        Remove-Item -LiteralPath $resolvedDesign -Recurse -Force
    }
    # Remove obsolete generated assets from the staging directory when upgrading the catalog.
    $assetDestination = [IO.Path]::GetFullPath((Join-Path $destination 'assets'))
    $expectedDestination = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'dist/AstralEmotes/assets'))
    if ($assetDestination -ne $expectedDestination) { throw 'Unexpected asset destination' }
    $legacyNames = Join-Path $assetDestination 'character_names.json'
    if (Test-Path -LiteralPath $legacyNames) { Remove-Item -LiteralPath $legacyNames }
    Get-ChildItem -LiteralPath $assetDestination -File | Where-Object { $_.Name -match '^emote_\d+\.(png|json)$' -and !(Test-Path -LiteralPath (Join-Path $PSScriptRoot ('assets/' + $_.Name))) } | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    if (Test-Path 'assets') { Copy-Item 'assets/*' -Destination "$destination/assets" -Force }
    $version = (Get-Content -LiteralPath 'AstralEmotes.json' -Encoding UTF8 | ConvertFrom-Json).version
    Compress-Archive -Path $destination -DestinationPath "dist/AstralEmotes-$version.zip" -Force

    $workshopDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'ModUploader-win-x64/AstralEmotes'
    if (Test-Path -LiteralPath $workshopDir -PathType Container) {
        $contentDir = Join-Path $workshopDir 'content'
        New-Item -ItemType Directory -Path $contentDir -Force | Out-Null
        $contentAssets = Join-Path $contentDir 'assets'
        & robocopy (Join-Path $PSScriptRoot 'assets') $contentAssets /MIR /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
        if ($LASTEXITCODE -ge 8) { throw "Workshop asset copy failed (robocopy $LASTEXITCODE)" }
        foreach ($name in @('AstralEmotes.dll', 'AstralEmotes.json')) {
            Copy-Item -LiteralPath (Join-Path $destination $name) -Destination $contentDir -Force
        }
    }
} finally {
    foreach ($key in $savedEnvironment.Keys) { [Environment]::SetEnvironmentVariable($key, $savedEnvironment[$key]) }
    Pop-Location
}
