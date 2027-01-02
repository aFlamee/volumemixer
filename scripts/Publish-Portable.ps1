$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $runtime = '8.0.34'
    dotnet publish Mixer.vbproj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:RuntimeFrameworkVersion=$runtime -p:DebugType=none -p:DebugSymbols=false `
        -p:ContinuousIntegrationBuild=true -o dist/Portable
    if ($LASTEXITCODE -ne 0) { throw 'Portable build failed' }

    $packages = (dotnet nuget locals global-packages --list) -replace '^.*?:\s*', ''
    $core = Join-Path $packages "microsoft.netcore.app.runtime.win-x64/$runtime"
    $desktop = Join-Path $packages "microsoft.windowsdesktop.app.runtime.win-x64/$runtime"

    # Package only named files, even when dist contains output from earlier builds.
    $files = [ordered]@{
        'Mixer.exe' = 'dist/Portable/Mixer.exe'
        'assets/NET-Lizenz.txt' = "$core/LICENSE.TXT"
        'assets/NET-Hinweise.txt' = "$core/THIRD-PARTY-NOTICES.TXT"
        'assets/NET-Desktop-Lizenz.txt' = "$desktop/LICENSE"
    }
    foreach ($path in @('LICENSE', 'README.md', 'CONTRIBUTING.md', 'SECURITY.md', 'CODE_OF_CONDUCT.md',
            'docs/README.de.md', 'docs/mixer.png', 'docs/settings.png', 'docs/floating-logo.png', 'assets/icon.svg',
            'assets/Manrope-Lizenz.txt', 'assets/NAudio-Lizenz.txt')) {
        $files[$path] = $path
    }

    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $zip = Join-Path $PWD 'dist/Mixer-Portable.zip'
    $stream = [IO.File]::Create("$zip.tmp")
    try {
        $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($entry in $files.GetEnumerator()) {
                $source = (Get-Item -LiteralPath $entry.Value).FullName
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $source, $entry.Key) | Out-Null
            }
        } finally {
            $archive.Dispose()
        }
    } finally {
        $stream.Dispose()
    }
    Move-Item -LiteralPath "$zip.tmp" -Destination $zip -Force
    Get-FileHash -LiteralPath $zip -Algorithm SHA256
} finally {
    Pop-Location
}
