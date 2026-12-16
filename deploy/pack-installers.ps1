<#
.SYNOPSIS
    Crea gli installer di Stilo Office con Velopack (Windows, Linux, macOS) e, a richiesta, li pubblica su GitHub Releases.

.DESCRIPTION
    Per ogni destinazione: dotnet publish (self-contained) → vpk pack. I pacchetti finiscono in .\releases
    (Setup.exe / .AppImage / .pkg o .zip, più i .nupkg full/delta e il file releases.<canale>.json per gli aggiornamenti).
    Ogni destinazione usa come canale il proprio RID, così le architetture non si mescolano.

    macOS e Linux si impacchettano anche da Windows (cross-pack), ma i pacchetti macOS non vengono firmati né notarizzati:
    per la distribuzione pubblica usare -SignMacId/-NotaryProfile da un Mac.

.PARAMETER Targets
    RID da costruire. Predefiniti: win-x64, linux-x64, osx-arm64, osx-x64.

.PARAMETER Version
    Versione dell'app (SemVer). Se omessa si legge <Version> da Stilo.Office.App.csproj.

.PARAMETER Upload
    Dopo il pack carica su GitHub Releases (richiede -RepoUrl e un token in -Token o GITHUB_TOKEN).
    Il token non va scritto in file: usare la variabile d'ambiente.

.PARAMETER Prerelease
    Contrassegna la release GitHub come pre-release.

.PARAMETER ExtraSource
    Feed NuGet aggiuntivo per il restore (cartella locale con pacchetti non ancora su nuget.org).

.EXAMPLE
    .\deploy\pack-installers.ps1 -Targets win-x64
.EXAMPLE
    $env:GITHUB_TOKEN = '...'; .\deploy\pack-installers.ps1 -Upload -RepoUrl https://github.com/utente/Stilo.Office -Prerelease
#>
param(
    [string[]]$Targets = @('win-x64', 'linux-x64', 'osx-arm64', 'osx-x64'),
    [string]$Version = '',
    [string]$Configuration = 'Release',
    [string]$OutputDir = '',
    [switch]$Upload,
    [string]$RepoUrl = '',
    [string]$Token = $env:GITHUB_TOKEN,
    [switch]$Prerelease,
    [string]$ExtraSource = '',
    [string]$SignMacId = '',
    [string]$NotaryProfile = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Copia gli asset statici dei componenti Razor (manifest runtime dei static web assets) in wwwroot\_content.
function Copy-RclStaticAssets([string]$Manifest, [string]$WwwRoot) {
    if (-not (Test-Path $Manifest)) { throw "Manifest static web assets non trovato: $Manifest" }
    $m = Get-Content $Manifest -Raw | ConvertFrom-Json
    $roots = @($m.ContentRoots)
    $script:rclCount = 0
    function Walk($node, [string]$path) {
        if ($node.Asset) {
            $src = Join-Path $roots[$node.Asset.ContentRootIndex] $node.Asset.SubPath
            $dst = Join-Path $WwwRoot $path
            New-Item -ItemType Directory -Force (Split-Path $dst -Parent) | Out-Null
            Copy-Item $src $dst -Force
            $script:rclCount++
        }
        if ($node.Children) {
            foreach ($p in $node.Children.PSObject.Properties) { Walk $p.Value (Join-Path $path $p.Name) }
        }
    }
    $content = $m.Root.Children.PSObject.Properties['_content']
    if (-not $content) { throw 'Il manifest non contiene _content.' }
    Walk $content.Value '_content'
    Write-Host "  Asset statici copiati in wwwroot\_content: $script:rclCount" -ForegroundColor DarkGreen
}

$root = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $root 'Stilo.Office.App\Stilo.Office.App.csproj'
if (-not $OutputDir) { $OutputDir = Join-Path $root 'releases' }
$work = Join-Path $root 'obj\installers'
$packId = 'StiloOffice'
$title  = 'Stilo Office'

if (-not $Version) {
    $m = [regex]::Match((Get-Content $proj -Raw), '<Version>([^<]+)</Version>')
    if (-not $m.Success) { throw 'Versione non trovata in Stilo.Office.App.csproj: usare -Version.' }
    $Version = $m.Groups[1].Value.Trim()
}
if ($Upload -and (-not $RepoUrl)) { throw '-Upload richiede -RepoUrl (https://github.com/<utente>/<repo>).' }
if ($Upload -and (-not $Token))   { throw '-Upload richiede un token GitHub in -Token o nella variabile GITHUB_TOKEN.' }

Push-Location $root
try {
    Write-Host "== Stilo Office $Version — installer Velopack ==" -ForegroundColor Cyan
    dotnet tool restore | Out-Null          # installa vpk dalla versione fissata in dotnet-tools.json
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore non riuscito.' }

    New-Item -ItemType Directory -Force $OutputDir | Out-Null
    $notes = Join-Path $work 'release-notes.md'
    New-Item -ItemType Directory -Force $work | Out-Null
    # note di rilascio: sezione [Unreleased] del CHANGELOG
    $cl = Join-Path $root 'CHANGELOG.md'
    if (Test-Path $cl) {
        $txt = Get-Content $cl -Raw -Encoding UTF8
        $mm = [regex]::Match($txt, '(?s)## \[Unreleased\]\s*(.*?)\r?\n## \[')
        Set-Content $notes -Value ($(if ($mm.Success) { $mm.Groups[1].Value.Trim() } else { "Stilo Office $Version" })) -Encoding UTF8
    } else { Set-Content $notes -Value "Stilo Office $Version" -Encoding UTF8 }

    foreach ($rid in $Targets) {
        $os = ($rid -split '-')[0]
        if ($os -notin 'win', 'linux', 'osx') { throw "RID non supportato: $rid" }
        Write-Host "`n--- $rid ---" -ForegroundColor Yellow

        $pub = Join-Path $work "publish\$rid"
        if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
        $pubArgs = @('publish', $proj, '-c', $Configuration, '-r', $rid, '--self-contained', 'true', '-o', $pub, '--nologo')
        if ($ExtraSource) { $pubArgs += @('-p:RestoreAdditionalProjectSources=' + $ExtraSource) }
        dotnet @pubArgs
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish non riuscito per $rid." }

        # Gli asset statici dei componenti (_content/Stilo.*/css, js, font) in publish non vengono copiati dall SDK
        # (l app non e un progetto Razor): li copiamo in wwwroot/_content, dove li serve il server interno.
        Copy-RclStaticAssets -Manifest (Join-Path $root "Stilo.Office.App\bin\$Configuration\net11.0\$rid\StiloOffice.staticwebassets.runtime.json") -WwwRoot (Join-Path $pub "wwwroot")

        $main = if ($os -eq 'win') { 'StiloOffice.exe' } else { 'StiloOffice' }
        $icon = switch ($os) {
            'win'   { Join-Path $root 'Stilo.Office.App\Assets\stilo-icon.ico' }
            'linux' { Join-Path $root 'Stilo.Office.App\Assets\stilo-icon.png' }
            default { Join-Path $root 'Stilo.Office.App\Assets\stilo-icon.icns' }
        }
        $vpk = @('tool', 'run', 'vpk', '--')
        $osSel = "[$os]"

        if ($Upload) {   # scarica la release precedente per creare i delta
            & dotnet @vpk $osSel download github --repoUrl $RepoUrl --token $Token --channel $rid -o $OutputDir 2>&1 | Out-Host
            $global:LASTEXITCODE = 0
        }

        $pack = @($osSel, 'pack', '--packId', $packId, '--packVersion', $Version, '--packDir', $pub, '--mainExe', $main,
                  '--packTitle', $title, '--packAuthors', 'Passaro Francesco Paolo', '--channel', $rid, '--runtime', $rid,
                  '--outputDir', $OutputDir, '--releaseNotes', $notes)
        if (Test-Path $icon) { $pack += @('--icon', $icon) }
        elseif ($os -eq 'osx') { Write-Warning 'Manca Assets\stilo-icon.icns: il pacchetto macOS userà l''icona predefinita.' }
        if ($os -eq 'osx' -and $SignMacId) { $pack += @('--signAppIdentity', $SignMacId) }
        if ($os -eq 'osx' -and $NotaryProfile) { $pack += @('--notaryProfile', $NotaryProfile) }
        $onMac = ($PSVersionTable.PSObject.Properties['Platform'] -and $PSVersionTable.Platform -eq 'Unix' -and (uname) -eq 'Darwin')
        if ($os -eq 'osx' -and -not $onMac) {
            # Da Windows/Linux vpk sa creare solo il bundle .app (niente .pkg né aggiornamenti automatici): per l'installer completo serve un Mac.
            Write-Warning 'macOS da un host non-macOS: creo solo il bundle .app (senza firma, .pkg e aggiornamenti). Per il pacchetto completo eseguire lo script su un Mac.'
            $bundle = @($osSel, 'bundle', '--packId', $packId, '--packVersion', $Version, '--packDir', $pub, '--mainExe', $main,
                        '--packTitle', $title, '--packAuthors', 'Passaro Francesco Paolo', '--runtime', $rid, '--outputDir', (Join-Path $work "bundle\$rid"))
            if (Test-Path $icon) { $bundle += @('--icon', $icon) }
            if (Test-Path (Join-Path $work "bundle\$rid")) { Remove-Item (Join-Path $work "bundle\$rid") -Recurse -Force }
            & dotnet @vpk @bundle
            if ($LASTEXITCODE -ne 0) { throw "vpk bundle non riuscito per $rid." }
            $tar = Join-Path $OutputDir "$packId-$Version-$rid.app.tar.gz"
            if (Test-Path $tar) { Remove-Item $tar -Force }
            $tarExe = Get-Command tar -ErrorAction SilentlyContinue
            if ($tarExe) { $tarExe = $tarExe.Source } elseif (Test-Path "$env:SystemRoot\System32\tar.exe") { $tarExe = "$env:SystemRoot\System32\tar.exe" }
            if ($tarExe) {
                & $tarExe -czf $tar -C (Join-Path $work "bundle\$rid") .
                if ($LASTEXITCODE -ne 0) { throw "Archivio .app non creato per $rid." }
            } else {
                $tar = [IO.Path]::ChangeExtension($tar, $null).TrimEnd('.') + '.zip'
                Compress-Archive -Path (Join-Path $work "bundle\$rid\*") -DestinationPath $tar -Force
                Write-Warning 'tar non trovato: creato uno zip (su macOS servirà "chmod +x" sull''eseguibile).'
            }
            continue
        }
        & dotnet @vpk @pack
        if ($LASTEXITCODE -ne 0) { throw "vpk pack non riuscito per $rid." }

        if ($Upload) {
            $up = @($osSel, 'upload', 'github', '--repoUrl', $RepoUrl, '--token', $Token, '--channel', $rid, '--outputDir', $OutputDir,
                    '--releaseName', "$title $Version", '--tag', "v$Version", '--publish', '--merge')
            if ($Prerelease) { $up += '--pre' }
            & dotnet @vpk @up
            if ($LASTEXITCODE -ne 0) { throw "vpk upload non riuscito per $rid." }
        }
    }
    Write-Host "`nFatto. Pacchetti in: $OutputDir" -ForegroundColor Green
    Get-ChildItem $OutputDir | Where-Object { -not $_.PSIsContainer } | Sort-Object Name | ForEach-Object { '  ' + $_.Name }
}
finally { Pop-Location }
