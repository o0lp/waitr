$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    foreach ($tfm in @('net8.0', 'net9.0', 'net10.0', 'net11.0')) {
        $path = "src\Waitr.Tests\coverage.$tfm.cobertura.xml"
        if (-not (Test-Path $path)) { throw "Missing $path" }
        [xml]$report = Get-Content -Raw $path
        $names = @($report.coverage.packages.package | ForEach-Object { $_.name })
        foreach ($package in @('Waitr', 'Waitr.Selenium', 'Waitr.Playwright')) {
            if ($package -notin $names) { throw "$package missing from $path" }
        }
        $covered = [long]$report.coverage.'lines-covered'
        $valid = [long]$report.coverage.'lines-valid'
        if ($valid -le 0 -or 100 * $covered -le 91 * $valid) { throw "$path is not above 91%" }
        Write-Output "$tfm line coverage: $covered / $valid"
    }
} finally {
    Pop-Location
}
