# Builds the solution, runs the offline test suite and publishes the portable app.
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..')
try {
    foreach ($script in Get-ChildItem -LiteralPath 'src/Winimize/Scripts' -Filter '*.ps1' -File) {
        $tokens = $null
        $parseErrors = $null
        $null = [System.Management.Automation.Language.Parser]::ParseFile($script.FullName, [ref]$tokens, [ref]$parseErrors)
        if ($parseErrors.Count) {
            throw "Script invalido em $($script.Name). $($parseErrors[0].Message)"
        }
    }
    dotnet build Winimize.slnx -c Release
    if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }

    dotnet run --project tests/Testes.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Os testes falharam. Publicacao cancelada.' }

    dotnet publish src/Winimize/Winimize.csproj -c Release --no-build -o dist
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar. Confira se o Winimize esta fechado.' }

    $exe = Get-Item -LiteralPath 'dist/Winimize.exe'
    if ($exe.Length -eq 0 -or $exe.VersionInfo.ProductName -ne 'Winimize') {
        throw 'Executavel invalido.'
    }
    Write-Output $exe.FullName
}
finally {
    Pop-Location
}
