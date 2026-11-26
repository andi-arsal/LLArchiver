# Membuat Installer\Output\LLArchiver-Setup.exe
#   1) build solution Release  2) kemas bin\Release menjadi payload.llarchive  3) bangun installer (payload tertanam)
# Jalankan:  powershell -ExecutionPolicy Bypass -File Installer\build-installer.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$inst = $PSScriptRoot

# MSBuild: Visual Studio 2022 Build Tools / VS, lalu fallback ke MSBuild .NET Framework 4.0
$candidates = @(
  "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
  "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
  "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
  "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe",
  "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe")
$msbuild = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $msbuild) { throw "MSBuild tidak ditemukan." }
Write-Host "MSBuild: $msbuild"

# ikon installer = ikon aplikasi (disalin agar proyek installer mandiri)
if (-not (Test-Path "$inst\app.ico")) {
  $ico = "$root\app.ico"
  if (Test-Path $ico) { Copy-Item $ico "$inst\app.ico" } else { throw "app.ico tidak ada di folder Installer." }
}

# gambar splash installer = gambar splash aplikasi (PNG diambil dari SplashScreen.resx bila belum ada)
if (-not (Test-Path "$inst\splash.png")) {
  [xml]$x = Get-Content "$root\SplashScreen.resx" -Raw -Encoding UTF8
  $node = $x.root.data | Where-Object { $_.name -eq 'pictureBox1.Image' }
  [IO.File]::WriteAllBytes("$inst\splash.png", [Convert]::FromBase64String(($node.value -replace '\s','')))
}

# Tanda tangan digital (Authenticode): aplikasi ditandatangani SEBELUM dikemas, installer sesudah dibangun
# (Uninstall.exe adalah salinan installer, jadi ikut bertanda tangan). Pilih sertifikat CA lewat variabel lingkungan:
#   SIGN_PFX + SIGN_PFX_PASSWORD   : berkas .pfx (sertifikat OV/EV dari CA)
#   SIGN_THUMBPRINT                : sertifikat di Windows cert store / token USB / cloud
#   SIGN_AZURE_DLIB + SIGN_AZURE_META : Azure Trusted Signing (Artifact Signing)
# Tanpa SIGN_*: dipakai sertifikat self-signed pembuat BILA sudah ada di komputer ini (lihat sign-selfsigned.ps1).
# Hanya sertifikat CA yang membuat SmartScreen menampilkan nama penerbit.
$ts = if ($env:SIGN_TIMESTAMP_URL) { $env:SIGN_TIMESTAMP_URL } else { 'http://timestamp.digicert.com' }
$signArgs = $null
if ($env:SIGN_AZURE_DLIB -and $env:SIGN_AZURE_META) {
  $signArgs = @('sign','/v','/fd','SHA256','/tr','http://timestamp.acs.microsoft.com','/td','SHA256','/dlib',$env:SIGN_AZURE_DLIB,'/dmdf',$env:SIGN_AZURE_META)
} elseif ($env:SIGN_PFX) {
  $signArgs = @('sign','/v','/fd','SHA256','/tr',$ts,'/td','SHA256','/f',$env:SIGN_PFX,'/p',$env:SIGN_PFX_PASSWORD)
} elseif ($env:SIGN_THUMBPRINT) {
  $signArgs = @('sign','/v','/fd','SHA256','/tr',$ts,'/td','SHA256','/sha1',$env:SIGN_THUMBPRINT)
}
$signtool = $null
if ($signArgs) {
  $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
  if (-not $signtool) { throw "signtool.exe tidak ditemukan (pasang Windows SDK)." }
}
$selfSigned = (-not $signArgs) -and [bool](Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
  Where-Object { $_.Subject -eq 'CN=Andi Arsal Nur (Self-Signed), O=LLArchiver' -and $_.NotAfter -gt (Get-Date).AddDays(1) -and $_.HasPrivateKey })
if (-not $signArgs -and -not $selfSigned) {
  Write-Warning "Tidak ada sertifikat: aplikasi dan installer TIDAK ditandatangani, SmartScreen akan memperingatkan."
}

function Invoke-Signing([string[]]$files, [string]$description) {
  foreach ($f in $files) {
    if ($signArgs) {
      & $signtool @signArgs /d $description $f
      if ($LASTEXITCODE -ne 0) { throw "Penandatanganan gagal: $f" }
      & $signtool verify /pa /v $f
      if ($LASTEXITCODE -ne 0) { throw "Verifikasi tanda tangan gagal: $f" }
    } elseif ($selfSigned) {
      & "$inst\sign-selfsigned.ps1" -File $f -TimestampUrl $ts
    }
  }
}

Write-Host "1) Build aplikasi (Release)..."
& $msbuild "$root\LLArchiver.sln" -nologo -v:m -p:Configuration=Release -t:Rebuild
if ($LASTEXITCODE -ne 0) { throw "Build aplikasi gagal." }

# hanya file buatan proyek ini (DLL pihak ketiga tidak ditandatangani atas nama pembuat)
$appFiles = @("$root\bin\Release\LLArchiver.exe", "$root\bin\Release\LLArchiver.Extreme.dll", "$root\bin\Release\llacc.dll", "$root\bin\Release\id-ID\LLArchiver.resources.dll")
Invoke-Signing @($appFiles | Where-Object { Test-Path $_ }) "LLArchiver"

Write-Host "2) Mengemas payload.llarchive (dikompres dengan LLArchiver, LZMA solid)..."
$ps32 = "$env:WINDIR\SysWOW64\WindowsPowerShell\v1.0\powershell.exe"
if (-not (Test-Path $ps32)) { $ps32 = "powershell.exe" }
& $ps32 -NoProfile -ExecutionPolicy Bypass -File "$inst\pack-payload.ps1"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$inst\payload.llarchive")) { throw "Pengemasan payload gagal." }

Write-Host "3) Membangun installer..."
& $msbuild "$inst\LLArchiver.Setup.csproj" -nologo -v:m -p:Configuration=Release -t:Rebuild
if ($LASTEXITCODE -ne 0) { throw "Build installer gagal." }

$out = "$inst\Output\LLArchiver-Setup.exe"

Invoke-Signing @($out) "LLArchiver Setup"

Write-Host ("Selesai: {0}  ({1:N1} MB)" -f $out, ((Get-Item $out).Length / 1MB))
