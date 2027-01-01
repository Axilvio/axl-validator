$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish .\axl_validator.csproj -c Release -r win-arm64 --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false /p:IncludeNativeLibrariesForSelfExtract=true
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    $exe = '.\bin\Release\net8.0-windows\win-arm64\publish\axl_validator.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Expected executable not found.' }
    Get-FileHash -LiteralPath $exe -Algorithm SHA256
    Write-Host 'Unsigned build. Sign separately only with an authorized code-signing certificate.'
} finally { Pop-Location }
