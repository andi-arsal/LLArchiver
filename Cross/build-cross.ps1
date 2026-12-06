# Membuat paket Linux Debian (.deb) dan macOS (.dmg) ke Cross\dist.
#   powershell -ExecutionPolicy Bypass -File Cross\build-cross.ps1
# Syarat: .NET SDK 10, Python 3 (+ pip install pycdlib pillow).
$ErrorActionPreference = 'Stop'
$cross = $PSScriptRoot
$dist = "$cross\dist"; $pub = "$cross\publish"
New-Item -ItemType Directory -Force $dist | Out-Null
$ver = "1.0.0"

foreach ($rid in 'linux-x64','osx-x64','osx-arm64') {
  Write-Host "Publish $rid..."
  dotnet publish "$cross\LLArchiver.Desktop\LLArchiver.Desktop.csproj" -c Release -r $rid --self-contained true -p:DebugType=None -p:DebugSymbols=false -o "$pub\$rid" -nologo -v:q
  if ($LASTEXITCODE -ne 0) { throw "publish $rid gagal" }
}

Write-Host "Linux .deb..."
python "$cross\packaging\make_deb.py" "$pub\linux-x64" "$cross\packaging\icon-256.png" "$dist\llarchiver_${ver}_amd64.deb" $ver amd64

foreach ($t in @(@{rid='osx-arm64'; name='AppleSilicon'}, @{rid='osx-x64'; name='Intel'})) {
  Write-Host "macOS $($t.name)..."
  $app = "$cross\publish\app-$($t.rid)\LLArchiver.app"
  if (Test-Path "$cross\publish\app-$($t.rid)") { Remove-Item "$cross\publish\app-$($t.rid)" -Recurse -Force }
  New-Item -ItemType Directory -Force "$app\Contents\MacOS","$app\Contents\Resources" | Out-Null
  Copy-Item "$pub\$($t.rid)\*" "$app\Contents\MacOS" -Recurse
  Copy-Item "$cross\packaging\app.icns" "$app\Contents\Resources\app.icns"
  (Get-Content "$cross\packaging\Info.plist" -Raw).Replace('@VERSION@', $ver) | Set-Content "$app\Contents\Info.plist" -Encoding UTF8
  python "$cross\packaging\make_dmg.py" $app "$dist\LLArchiver-macOS-$($t.name).dmg" "LLArchiver"
}

Get-ChildItem $dist | Format-Table Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
