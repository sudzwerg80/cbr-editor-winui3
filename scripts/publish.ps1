param(
    [string]$Runtime = "win-x64",
    [string]$Configuration = "Release",
    [string]$Project = "CbrEditor.csproj",
    [string]$OutputDir = "publish\$Runtime"
)

$base = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $base\..\

Write-Host "Publishing project: $Project"
Write-Host "Runtime: $Runtime  Configuration: $Configuration"
Write-Host "Output: $OutputDir"

if (-Not (Test-Path -Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir | Out-Null
}

$publishArgs = @(
    'publish', $Project,
    '-c', $Configuration,
    '-r', $Runtime,
    '/p:SelfContained=true',
    '/p:WindowsAppSDKSelfContained=true',
    '/p:PublishTrimmed=false',
    '/p:CopyOutputSymbolsToPublishDirectory=false',
    '-o', $OutputDir
)

Write-Host "Running: dotnet $($publishArgs -join ' ')"
$rc = dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed with exit code $LASTEXITCODE"
    Pop-Location
    exit $LASTEXITCODE
}

Write-Host "Publish completed. Output folder: $(Resolve-Path $OutputDir)"
Pop-Location
