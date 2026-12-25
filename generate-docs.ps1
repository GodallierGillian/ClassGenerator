<#
.SYNOPSIS
    Régénère les captures d'écran du wiki à partir de l'extension compilée.
.EXAMPLE
    .\generate-docs.ps1
.EXAMPLE
    .\generate-docs.ps1 -Language en -OutputDirectory ..\ClassGenerator.wiki\images\en
.NOTES
    Toute instance ouverte de DevToys est fermée. Les réglages de DevToys sont remplacés
    pendant les captures, puis restaurés.
#>
[CmdletBinding()]
param(
    [string] $DevToysPath = $env:DevToysGuiDebugEntryPoint,
    [string] $OutputDirectory, # Par défaut : ..\ClassGenerator.wiki\images
    [ValidateSet('fr', 'en')] [string] $Language = 'fr',
    [int] $Port = 9222,
    [string] $SettingsPath = (Join-Path $env:LOCALAPPDATA 'DevToys-preview\settings.ini')
)

$ErrorActionPreference = 'Stop'
$extensionProject = Join-Path $PSScriptRoot 'src\ClassGenerator.DevToys'
$captureProject = Join-Path $PSScriptRoot 'tools\ClassGenerator.DocsCapture'
$settingsBackup = "$SettingsPath.docs-backup"
# $PSScriptRoot est vide dans param() avec « powershell -File » : la valeur par défaut se calcule ici.
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot '..\ClassGenerator.wiki\images' }
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)

function Stop-DevToys {
    $processes = @(Get-Process -Name DevToys -ErrorAction SilentlyContinue)
    foreach ($process in $processes) { [void] $process.CloseMainWindow() }
    foreach ($process in $processes) {
        if (-not $process.WaitForExit(5000)) {
            Write-Warning "DevToys ($($process.Id)) ne répond pas : arrêt forcé."
            $process.Kill()
            $process.WaitForExit()
        }
    }
}

function Test-DebugPort {
    try { return [bool] (Invoke-RestMethod "http://127.0.0.1:$Port/json/version" -TimeoutSec 1) }
    catch { return $false }
}

function Wait-DebugPort([bool] $Open, [int] $TimeoutSeconds = 30) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Test-DebugPort) -ne $Open) {
        if ((Get-Date) -gt $deadline) {
            if ($Open) { throw "DevToys n'a pas ouvert le port $Port en $TimeoutSeconds s." }
            throw "Le port $Port est déjà utilisé par un autre programme : choisissez-en un autre avec -Port."
        }
        Start-Sleep -Milliseconds 300
    }
}

function Set-CaptureSettings {
    $culture = @{ fr = 'fr-FR'; en = 'en-US' }[$Language]
    $overrides = [ordered]@{
        'DevToys.Core.Language'            = $culture
        'DevToys.Core.Theme'               = 'Light'
        'DevToys.Core.MainWindowMaximized' = 'True'
        'DevToys.Core.CheckForUpdate'      = 'False'
        # Sinon DevToys colle le presse-papiers dans l'outil : il finirait dans les captures.
        'DevToys.Core.SmartDetection'      = 'False'
        'DevToys.Core.SmartDetectionPaste' = 'False'
    }
    # Les options de l'outil repartent de leurs valeurs par défaut.
    $kept = Get-Content $settingsBackup -Encoding UTF8 | Where-Object {
        $key = $_.Split('=')[0]
        -not $overrides.Contains($key) -and $key -notlike 'ClassGenerator.*'
    }
    $lines = @($kept) + @($overrides.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" })
    [IO.File]::WriteAllLines($SettingsPath, [string[]] $lines, (New-Object Text.UTF8Encoding $false))
}

if (-not $DevToysPath -or -not (Test-Path $DevToysPath)) {
    throw 'DevToys.exe introuvable : définissez DevToysGuiDebugEntryPoint ou passez -DevToysPath.'
}
if (-not (Test-Path $SettingsPath)) {
    throw "Réglages de DevToys introuvables ($SettingsPath) : lancez DevToys une fois ou passez -SettingsPath."
}

Write-Host 'Compilation...'
dotnet build $captureProject -c Debug -nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }

$previousArguments = $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
$previousPlugin = $env:EXTRAPLUGIN

Stop-DevToys
Wait-DebugPort -Open $false -TimeoutSeconds 10

# Une sauvegarde déjà présente vient d'une exécution interrompue : c'est elle qui contient les vrais réglages.
if (-not (Test-Path $settingsBackup)) { Copy-Item $SettingsPath $settingsBackup }

try {
    Set-CaptureSettings
    # Sans ces options, Chromium suspend le rendu quand la fenêtre est masquée : les captures ralentissent beaucoup.
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$Port" +
        ' --disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows --disable-renderer-backgrounding'
    $env:EXTRAPLUGIN = Join-Path $extensionProject 'bin\Debug\net8.0'

    Write-Host 'Lancement de DevToys...'
    Start-Process $DevToysPath
    Wait-DebugPort -Open $true

    Write-Host "Captures vers $OutputDirectory"
    dotnet run --project $captureProject -c Debug --no-build -- "http://127.0.0.1:$Port" $OutputDirectory $Language
    if ($LASTEXITCODE -ne 0) { throw 'Les captures ont échoué.' }
}
finally {
    Stop-DevToys
    Move-Item $settingsBackup $SettingsPath -Force
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $previousArguments
    $env:EXTRAPLUGIN = $previousPlugin
}

Write-Host 'Terminé.'
