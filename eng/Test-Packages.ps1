param()

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $args failed ($LASTEXITCODE)" }
}

function Get-VerifiedFile($Url, $Path, $Hash) {
    if (-not (Test-Path $Path)) {
        Invoke-WebRequest $Url -OutFile $Path
    }
    if ((Get-FileHash $Path -Algorithm SHA256).Hash -ne $Hash) {
        throw "Unexpected SHA256 for $Path"
    }
}

Push-Location $root
try {
    New-Item artifacts\baseline -ItemType Directory -Force | Out-Null
    $baselines = @{
        'Waitr' = 'E50CC6F006689B99AFDE7BBB0C21CCDAC20505AD418B9C101B7B084AB79E9845'
        'Waitr.Selenium' = '004A7738D25C45851408C38BF18C3EEDE941AEEDE8446E45EBA75EDA8172AA79'
        'Waitr.Playwright' = 'A35FDC3C0EB47824AC9D8D31712BD8CFF224510C07AC7F9056DAA5DA59F5A4A3'
    }
    foreach ($name in $baselines.Keys) {
        Get-VerifiedFile "https://github.com/o0lp/waitr/releases/download/v0.1.0/$name.0.1.0.nupkg" `
            "artifacts\baseline\$name.0.1.0.nupkg" $baselines[$name]
    }
    Get-VerifiedFile 'https://code.angularjs.org/1.8.2/angular.min.js' 'artifacts\angular-1.8.2.min.js' `
        '24103AF48B9EE0409C9178CD92EBA5DC3CDF0C76827B7C265C4F6F681B4DC176'

    $source = Join-Path $root 'artifacts\packages'
    Invoke-Dotnet pack Waitr.slnx -c Release -o $source
    [xml]$props = Get-Content Directory.Build.props
    $version = $props.Project.PropertyGroup.Version
    $frameworks = @('netstandard2.0', 'netstandard2.1', 'net8.0', 'net9.0', 'net10.0', 'net11.0')
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    foreach ($name in $baselines.Keys) {
        $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $source "$name.$version.nupkg"))
        try {
            foreach ($tfm in $frameworks) {
                foreach ($extension in @('dll', 'xml')) {
                    if (-not $zip.GetEntry("lib/$tfm/$name.$extension")) { throw "Missing $tfm $extension in $name" }
                }
            }
            foreach ($asset in @('README.md', 'icon.png')) {
                $entry = $zip.GetEntry($asset)
                if (-not $entry -or $entry.Length -eq 0) { throw "Missing $asset in $name" }
                $stream = $entry.Open()
                try {
                    $memory = [IO.MemoryStream]::new()
                    $stream.CopyTo($memory)
                    $actual = [Convert]::ToBase64String($memory.ToArray())
                    $expected = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $root $asset)))
                    if ($actual -ne $expected) { throw "Stale $asset in $name" }
                } finally {
                    $stream.Dispose()
                    $memory.Dispose()
                }
            }
            $icon = $zip.GetEntry('icon.png')
            if ($icon.Length -gt 1MB) { throw "NuGet icon exceeds 1 MiB in $name" }
            $reader = [IO.StreamReader]::new($zip.GetEntry("$name.nuspec").Open())
            try { [xml]$nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
            if ($nuspec.package.metadata.version -ne $version -or $nuspec.package.metadata.icon -ne 'icon.png') {
                throw "Incorrect package metadata in $name"
            }
            if (-not (Test-Path (Join-Path $source "$name.$version.snupkg"))) { throw "Missing symbols for $name" }
        } finally {
            $zip.Dispose()
        }
    }
    $png = [IO.File]::ReadAllBytes((Join-Path $root 'icon.png'))
    if ([Convert]::ToHexString($png[0..23]) -ne '89504E470D0A1A0A0000000D494844520000008000000080') {
        throw 'Expected a 128 by 128 PNG icon'
    }

    # A fresh package cache prevents a previously installed same-version build masking the candidate.
    $packages = Join-Path $root ("artifacts\consumer-packages-" + [Guid]::NewGuid().ToString('N'))
    $project = Join-Path $root 'tests\Waitr.PackageTests\Waitr.PackageTests.csproj'
    $restore = @("-p:RestoreAdditionalProjectSources=$source", "-p:RestorePackagesPath=$packages")
    Invoke-Dotnet test $project -c Release @restore
    Invoke-Dotnet build $project -c Release -f net8.0 '-p:WaitrBrowserTests=true' @restore
    & pwsh -NoProfile -File (Join-Path $root 'tests\Waitr.PackageTests\bin\Release\net8.0\playwright.ps1') install --with-deps chromium
    if ($LASTEXITCODE -ne 0) { throw "Playwright install failed ($LASTEXITCODE)" }
    Invoke-Dotnet test $project -c Release -f net8.0 '-p:WaitrBrowserTests=true' @restore
    foreach ($standard in @('netstandard2.0', 'netstandard2.1')) {
        $env:WAITR_EXPECTED_FRAMEWORK = ".NETStandard,Version=v$($standard.Replace('netstandard', ''))"
        try {
            Invoke-Dotnet test $project -c Release -f net8.0 '-p:WaitrForceNetStandard=true' `
                "-p:WaitrAssetTarget=$standard" '-p:WaitrBrowserTests=true' @restore
        } finally {
            Remove-Item Env:\WAITR_EXPECTED_FRAMEWORK
        }
    }
    if ($IsWindows) {
        $framework = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'
        Write-Output "Legacy smoke: net472 consumer on installed Framework $($framework.Version), Release $($framework.Release)."
        Invoke-Dotnet test $project -c Release '-p:WaitrLegacyHost=true' @restore
    } else {
        Write-Output '.NET Framework 4.7.2 consumer requires Windows; not run on this host.'
    }

    $binaryOutput = Join-Path $root ("artifacts\binary-consumer-" + [Guid]::NewGuid().ToString('N'))
    $baselineSource = Join-Path $root 'artifacts\baseline'
    $baselineCache = Join-Path $packages 'baseline'
    Invoke-Dotnet test $project -c Release -f net8.0 '-p:Version=0.1.0' `
        "-p:RestoreAdditionalProjectSources=$baselineSource" "-p:RestorePackagesPath=$baselineCache" `
        "-p:OutputPath=$binaryOutput$([IO.Path]::DirectorySeparatorChar)"
    $consumer = $binaryOutput
    foreach ($name in $baselines.Keys) {
        $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $source "$name.$version.nupkg"))
        try {
            [IO.Compression.ZipFileExtensions]::ExtractToFile(
                $zip.GetEntry("lib/net8.0/$name.dll"), (Join-Path $consumer "$name.dll"), $true)
        } finally {
            $zip.Dispose()
        }
    }
    $env:WAITR_EXPECTED_VERSION = "$version.0"
    try {
        Invoke-Dotnet vstest (Join-Path $consumer 'Waitr.PackageTests.dll')
    } finally {
        Remove-Item Env:\WAITR_EXPECTED_VERSION
    }
} finally {
    Pop-Location
}
