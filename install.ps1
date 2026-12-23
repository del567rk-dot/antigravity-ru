# Antigravity-RU: One-command Russian localization patch
# Usage: irm https://raw.githubusercontent.com/del567rk-dot/antigravity-ru/main/install.ps1 | iex

$ErrorActionPreference = "Stop"
$RepoBase = "https://raw.githubusercontent.com/del567rk-dot/antigravity-ru/main"

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    Write-Host "Node.js is required. Install it from https://nodejs.org/" -ForegroundColor Red
    exit 1
}

$antigravityDir = Join-Path $env:LOCALAPPDATA "Programs\Antigravity"
if (-not (Test-Path (Join-Path $antigravityDir "resources\app.asar"))) {
    $antigravityDir = Join-Path $env:LOCALAPPDATA "Programs\antigravity"
}
$asarPath = Join-Path $antigravityDir "resources\app.asar"
$bakPath = Join-Path $antigravityDir "resources\app.asar.bak"

if (-not (Test-Path $asarPath)) {
    Write-Host "Antigravity not found at $asarPath" -ForegroundColor Red
    exit 1
}

Write-Host "Closing Antigravity if running..." -ForegroundColor Yellow
Get-Process -Name "Antigravity" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

if (-not (Test-Path $bakPath)) {
    Copy-Item $asarPath $bakPath -Force
    Write-Host "Backup created: app.asar.bak" -ForegroundColor Green
}

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("antigravity-ru-" + [System.Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

try {
    Write-Host "Downloading Russian localization files..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri "$RepoBase/ru_translations.json" -OutFile (Join-Path $tmp "ru_translations.json")
    Invoke-WebRequest -Uri "$RepoBase/i18n_dom_injector.js" -OutFile (Join-Path $tmp "i18n_dom_injector.js")
    Invoke-WebRequest -Uri "$RepoBase/asar_tool.js" -OutFile (Join-Path $tmp "asar_tool.js")

    $srcDir = Join-Path $tmp "app_src"
    Write-Host "Unpacking app.asar..." -ForegroundColor Cyan
    & node (Join-Path $tmp "asar_tool.js") unpack $bakPath $srcDir

    Write-Host "Injecting Russian translation..." -ForegroundColor Cyan
    $patchJs = @'
const fs = require('fs');
const path = require('path');
const tmp = process.argv[2];
const srcDir = process.argv[3];
const ru = JSON.parse(fs.readFileSync(path.join(tmp, 'ru_translations.json'), 'utf8'));
let inj = fs.readFileSync(path.join(tmp, 'i18n_dom_injector.js'), 'utf8');
const m = 'const TRANSLATIONS = {';
const s = inj.indexOf(m);
let d = 0, e = -1;
for (let i = s + m.length - 1; i < inj.length; i++) {
  if (inj[i] === '{') d++;
  else if (inj[i] === '}') { d--; if (d === 0) { e = i + 1; break; } }
}
inj = inj.slice(0, s) + 'const TRANSLATIONS = ' + JSON.stringify(ru, null, 2) + inj.slice(e);
const preloadPath = path.join(srcDir, 'dist', 'preload.js');
fs.writeFileSync(preloadPath, fs.readFileSync(preloadPath, 'utf8') + '\n\n' + inj + '\n', 'utf8');
'@
    $patchScript = Join-Path $tmp "patch.js"
    Set-Content -Path $patchScript -Value $patchJs -Encoding UTF8
    & node $patchScript $tmp $srcDir

    Write-Host "Packing app.asar..." -ForegroundColor Cyan
    & node (Join-Path $tmp "asar_tool.js") pack $srcDir $asarPath

    Write-Host "Russian localization installed successfully!" -ForegroundColor Green
} finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
