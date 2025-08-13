param(
  [Parameter(Mandatory=$true)][string]$Version,   # ör: 1.0.1
  [Parameter(Mandatory=$true)][string]$Repo,      # ör: orgAdi/repoAdi
  [switch]$SelfContained,                         # -SelfContained dersen runtime dahil edilir
  [switch]$PreRelease,                            # -PreRelease dersen prerelease flag'i
  [switch]$Draft,                                 # -Draft dersen taslak olarak bırakır
  [string]$NotesFile = ""                         # Release notları dosyası (opsiyonel)
)

$ErrorActionPreference = "Stop"
Set-Location -Path $PSScriptRoot  # eViziteApp kökü

# --- Ön koşul: gh CLI ve login ---
function Test-Gh {
  try { & gh --version | Out-Null; return $true } catch { return $false }
}
if (-not (Test-Gh)) { throw "GitHub CLI (gh) yok. Kur: https://cli.github.com/ ve 'gh auth login'." }
try { & gh auth status | Out-Null } catch { throw "Lütfen 'gh auth login' yapın." }

# --- 1) Publish klasörü ---
$pub = Join-Path $PSScriptRoot "publish\prod"
if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
New-Item $pub -ItemType Directory | Out-Null

# --- 2) eViziteApp'i publish et ---
Write-Host "Publishing eViziteApp..."
$sc = "false"
if ($SelfContained) { $sc = "true" }
& dotnet publish ".\eViziteApp.csproj" -c Release -r win-x64 --self-contained $sc -o $pub

# --- 3) UpdateTool.exe'yi kopyala ---
$updateToolSrc = Join-Path $PSScriptRoot "..\eViziteUpdateTool\bin\Release\net8.0\UpdateTool.exe"
if (!(Test-Path $updateToolSrc)) {
  Write-Host "UpdateTool.exe yok, derleniyor (Release/net8.0)..."
  $updOut = Split-Path $updateToolSrc
  & dotnet publish "..\eViziteUpdateTool\eViziteUpdateTool.csproj" -c Release -r win-x64 --self-contained false -o $updOut
}
Copy-Item $updateToolSrc $pub -Force

# --- 4) Zip ---
$zip = Join-Path $PSScriptRoot ("eViziteApp_{0}.zip" -f $Version)
if (Test-Path $zip) { Remove-Item $zip -Force }
Write-Host "Zipping to $zip ..."
Compress-Archive -Path (Join-Path $pub "*") -DestinationPath $zip -Force

# --- 5) SHA256 ---
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
Write-Host ("SHA256: {0}" -f $hash)

# --- 6) version.json ---
$zipUrl = "https://github.com/$Repo/releases/download/v$Version/$(Split-Path $zip -Leaf)"
$verObj = New-Object psobject -Property @{
  version = $Version
  zipUrl  = $zipUrl
  sha256  = $hash
  launch  = "eViziteApp.exe"
}
$verPath = Join-Path $PSScriptRoot "version.json"
$verJson = $verObj | ConvertTo-Json -Compress
$verJson | Out-File -FilePath $verPath -Encoding utf8 -NoNewline
Write-Host "version.json hazır: $verPath"

# --- 7) Release oluştur ya da güncelle ---
$tag = "v$Version"
$releaseExists = $false
try {
  & gh release view $tag --repo $Repo 1>$null 2>$null
  $releaseExists = $true
} catch { $releaseExists = $false }

# Flags
$flagPrerelease = @()
if ($PreRelease) { $flagPrerelease = @("--prerelease") }
$flagDraft = @()
if ($Draft) { $flagDraft = @("--draft") }

# Notes
$notesArgs = @()
if ($NotesFile -and (Test-Path $NotesFile)) { $notesArgs = @("-F", $NotesFile) }  # --notes-file

if (-not $releaseExists) {
  Write-Host "Release yok → oluşturuluyor: $tag"
  & gh release create $tag `
      $zip $verPath `
      --repo $Repo `
      -t $tag `
      -n ("Release {0}" -f $tag) `
      @notesArgs `
      @flagPrerelease `
      @flagDraft
} else {
  Write-Host "Release var → güncelleniyor: $tag"
  if ($notesArgs.Count -gt 0) {
    & gh release edit $tag --repo $Repo @notesArgs | Out-Null
  }
  & gh release upload $tag $zip $verPath --repo $Repo --clobber
}

# --- 8) Çıktılar ---
$channelUrl = "https://github.com/$Repo/releases/download/$tag/version.json"
Write-Host ""
Write-Host "✅ Tamam."
Write-Host "ChannelUrl (Program.cs → UpdateOptions.ChannelUrl):"
Write-Host $channelUrl
Write-Host "zipUrl (version.json içinde kullanılıyor):"
Write-Host $zipUrl
Write-Host "SHA256:"
Write-Host $hash
