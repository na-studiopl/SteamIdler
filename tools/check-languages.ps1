# Checks that every file in lang/ matches lang/en.json: the same keys, the same {0} placeholders
# and no empty texts. Run it after changing a translation:
#   powershell -ExecutionPolicy Bypass -File tools/check-languages.ps1
$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path $PSScriptRoot -Parent) 'lang'

function Read-Texts($path) {
    $json = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    $texts = @{}
    foreach ($property in $json.PSObject.Properties) {
        $texts[$property.Name] = [string]$property.Value
    }
    return $texts
}

function Get-Placeholders($text) {
    ([regex]::Matches($text, '\{[^{}]*\}') | ForEach-Object { $_.Value } | Sort-Object) -join ''
}

$english = Read-Texts (Join-Path $folder 'en.json')
$files = @(Get-ChildItem -LiteralPath $folder -Filter '*.json')
$problems = @()

foreach ($file in $files) {
    $texts = Read-Texts $file.FullName
    foreach ($key in $english.Keys) {
        if (-not $texts.ContainsKey($key)) {
            $problems += "$($file.Name): '$key' is missing"
            continue
        }
        if ([string]::IsNullOrWhiteSpace($texts[$key])) {
            $problems += "$($file.Name): '$key' is empty"
        }
        if ((Get-Placeholders $texts[$key]) -ne (Get-Placeholders $english[$key])) {
            $problems += "$($file.Name): '$key' must keep the same {0} placeholders as in en.json"
        }
        # A brace that is not part of a placeholder would stop the app when the text is shown.
        if (($texts[$key] -replace '\{\d+\}', '') -match '[{}]') {
            $problems += "$($file.Name): '$key' has a stray { or }"
        }
    }
    foreach ($key in $texts.Keys) {
        if (-not $english.ContainsKey($key)) {
            $problems += "$($file.Name): '$key' is not in en.json"
        }
    }
    # The file name is the two-letter language code, and _culture belongs to that language.
    if ($file.BaseName -notmatch '^[a-z]{2}$' -or $texts['_culture'] -notlike "$($file.BaseName)-*") {
        $problems += "$($file.Name): name the file with a two-letter code and set _culture to a matching one, such as it.json with it-IT"
    }
}

if ($problems.Count -gt 0) {
    $problems | Sort-Object | ForEach-Object { Write-Output $_ }
    exit 1
}

Write-Output "All $($files.Count) language files match en.json."
