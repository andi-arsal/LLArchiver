# Mengemas bin\Release menjadi payload.llarchive memakai mesin arsip LLArchiver.exe (x86 -> harus dijalankan di PowerShell 32-bit).
# Dipanggil oleh build-installer.ps1.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$inst = $PSScriptRoot
$rel = "$root\bin\Release"
$pkg = "$inst\payload.llarchive"
foreach ($old in @("$inst\payload.zip", $pkg)) { if (Test-Path $old) { Remove-Item $old -Force } }
# pakai mesin arsip dari LLArchiver.exe hasil build (DLL pendukung dimuat dari dalam exe lewat EmbeddedAssemblies)
$asm = [Reflection.Assembly]::LoadFrom("$rel\LLArchiver.exe")
$asm.GetType('LLArchiver.EmbeddedAssemblies').GetMethod('Install', [Reflection.BindingFlags]'Public,NonPublic,Static').Invoke($null, $null) | Out-Null
$tItem = $asm.GetType('LLArchiver.Archives.AddItem')
$tList = [Collections.Generic.List``1].MakeGenericType($tItem)
$items = [Activator]::CreateInstance($tList)
Get-ChildItem $rel -Recurse -File | Where-Object { $_.Extension -ne '.pdb' } | ForEach-Object {
  $it = [Activator]::CreateInstance($tItem)
  $it.DiskPath = $_.FullName
  $it.ArchivePath = $_.FullName.Substring($rel.Length + 1).Replace([string][char]92, "/")
  $items.Add($it)
  Write-Host "   + $($it.ArchivePath)"
}
$tLla = $asm.GetType('LLArchiver.Archives.LlaArchive')
$tLla.GetMethod('CreateEmpty').Invoke($null, @($pkg, $null)) | Out-Null
$arc = $tLla.GetMethod('Open').Invoke($null, @($pkg, $null))
$ctx = $asm.GetType('LLArchiver.Archives.OpContext').GetField('None').GetValue($null)
$level = 3 -bor 0x100   # Terbaik + solid (satu blok LZMA)
$arc.Add($items, $level, $ctx)
$arc.Dispose()

