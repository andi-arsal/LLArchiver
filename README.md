<p align="center">
  <img src="splash.png" alt="LLArchiver" width="640">
</p>

<p align="center">
  <b>Pengarsip file yang ringan dan sederhana untuk Windows.</b><br>
  <i>A light and simple file archiver for Windows.</i>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows-0078D6" alt="Platform: Windows">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.7.2-512BD4" alt=".NET Framework 4.7.2">
  <img src="https://img.shields.io/badge/C%23-WinForms-239120" alt="C# WinForms">
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/lisensi-MIT-green" alt="Lisensi MIT"></a>
</p>

---

## Fitur

- **Buat dan ubah arsip** ZIP serta LLARCHIVE (`.llarchive`), termasuk menambah dan menghapus isinya.
- **Buka dan ekstrak** RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, dan LZ (hanya baca).
- **Tingkat kompresi:** Simpan, Cepat, Normal, Terbaik, dan Ekstrem (khusus LLARCHIVE).
- **Arsip solid** untuk rasio yang lebih baik pada banyak file yang mirip.
- **Kompresi LLACC** untuk gambar BMP 24-bit (khusus LLARCHIVE).
- **Enkripsi AES-256** untuk LLARCHIVE, dengan nama file ikut terenkripsi.
- **Menu klik kanan Explorer** (dipasang oleh installer): *Ekstrak di sini*, *Ekstrak ke...*, dan *Tambahkan ke dalam arsip .llarchive*.
- **Pengelola file bawaan** dengan favorit, daftar arsip terakhir, serta tema terang dan gelap.
- **Dua bahasa:** Bahasa Indonesia dan English.

## Format yang Didukung

| Format | Buka / ekstrak | Buat / ubah | Password |
|---|:---:|:---:|---|
| LLARCHIVE (`.llarchive`) | ✅ | ✅ | AES-256, ditentukan saat arsip dibuat |
| ZIP | ✅ | ✅ | Tidak bisa membuat ZIP berpassword |
| RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, LZ | ✅ | ❌ | Dibaca lewat [SharpCompress](https://github.com/adamhathcock/sharpcompress) |

## Unduh dan Instal

Unduh installer dari **[llarchiver.puter.site](https://llarchiver.puter.site/)**, lalu jalankan `LLArchiver-Setup-x64.exe` (Windows 64-bit) atau `LLArchiver-Setup-x86.exe` (Windows 32-bit). Situs memilihkan versi yang sesuai secara otomatis.

**Kebutuhan sistem:** Windows 10 atau lebih baru. Windows 7 SP1 dan 8.1 juga bisa dipakai selama .NET Framework 4.7.2 terpasang.

> **Catatan:** Windows SmartScreen dapat menampilkan peringatan bila installer tidak ditandatangani dengan sertifikat dari CA tepercaya.

### Opsi baris perintah installer

| Perintah | Fungsi |
|---|---|
| `LLArchiver-Setup.exe /S` | Instal senyap dengan pengaturan bawaan |
| `/D=C:\folder` | Menentukan folder tujuan |
| `/user` | Instal untuk pengguna saat ini saja, tanpa hak administrator |
| `/NODESKTOP` | Tanpa ikon desktop |
| `/NOSTARTMENU` | Tanpa pintasan menu Start |
| `/NOASSOC` | Tanpa asosiasi file `.llarchive` |
| `/lang=id` atau `/lang=en` | Bahasa installer |
| `Uninstall.exe /uninstall [/S]` | Menghapus instalasi |

## Pintasan Keyboard

| Tombol | Fungsi |
|---|---|
| `Ctrl` + `L` atau `F4` | Fokus ke kotak alamat |
| `Ctrl` + `W` | Menutup arsip aktif |
| `Alt` + `←` / `→` | Kembali / maju |
| `Alt` + `↑` | Naik satu level |

## Build dari Source

### Prasyarat

- Windows
- Visual Studio 2022 atau Build Tools for Visual Studio 2022
- .NET Framework 4.7.2 Developer Pack

Semua pustaka yang dibutuhkan sudah tersedia di folder [`lib/`](lib/).

### Build aplikasi

Jalankan dari **Developer PowerShell for VS 2022**:

```powershell
git clone https://github.com/andi-arsal/LLArchiver.git
cd LLArchiver
msbuild LLArchiver.sln -p:Configuration=Release
```

Hasilnya ada di `bin\Release\`. Plugin `LLArchiver.Extreme.dll` ikut dibangun secara otomatis.

Di VS Code, pasang ekstensi yang disarankan, lalu tekan `Ctrl` + `Shift` + `B` untuk build atau `F5` untuk menjalankan debug.

### Build installer

```powershell
powershell -ExecutionPolicy Bypass -File Installer\build-installer.ps1
```

Script ini membangun aplikasi, mengemas hasilnya, lalu membuat `Installer\Output\LLArchiver-Setup.exe`. Installer dibuat sendiri tanpa alat pihak ketiga.

Untuk menandatangani hasil build, atur variabel lingkungan `SIGN_*` yang dijelaskan di [`build-installer.ps1`](Installer/build-installer.ps1). Penandatanganan dengan sertifikat memerlukan `signtool.exe` dari Windows SDK.

## Struktur Proyek

```text
LLArchiver/
├── Archives/     # Format arsip, enkripsi, dan pemuat plugin
├── UI/           # Komponen antarmuka, tema, dan terjemahan
├── Extreme/      # Plugin kompresi Ekstrem (LLArchiver.Extreme.dll)
├── Installer/    # Source installer dan script build
├── lib/          # Pustaka pendukung, termasuk llacc.dll
├── Properties/   # Informasi assembly
├── MainForm.cs   # Jendela utama
└── Program.cs    # Titik masuk aplikasi dan perintah menu Explorer
```

## Detail Teknis

### Keamanan arsip LLARCHIVE berpassword

- Enkripsi **AES-256-CBC**.
- Turunan kunci **PBKDF2-HMAC-SHA256** dengan 600.000 iterasi.
- Skema **encrypt-then-MAC**: **HMAC-SHA256** diperiksa sebelum data didekripsi.
- Daftar isi ikut terenkripsi, sehingga nama file tidak terlihat tanpa password.

Arsip berpassword format lama (versi 1: PBKDF2-SHA1, tanpa HMAC) tetap bisa dibuka dan diubah, dan tetap disimpan dalam format lama.

### Komponen tambahan

| File | Fungsi | Bila file tidak ada |
|---|---|---|
| `LLArchiver.Extreme.dll` | Kompresi Ekstrem (LZMA dengan kamus besar) | Tidak bisa membuat arsip Ekstrem, tetapi arsip yang sudah ada tetap bisa diekstrak |
| `llacc.dll` | Kompresi LLACC untuk BMP 24-bit | Gambar yang dikompres dengan LLACC tidak bisa dibuat maupun diekstrak |

Kompresi Ekstrem memakai lebih banyak CPU dan RAM, dan prosesnya jauh lebih lambat. Arsip berisi gambar LLACC juga tidak bisa diekstrak sepenuhnya oleh LLArchiver versi lama.

## Lisensi

LLArchiver dirilis dengan [Lisensi MIT](LICENSE.txt). Pemberitahuan hak cipta, termasuk nama pembuat asli, wajib disertakan pada setiap salinan atau bagian substansial dari perangkat lunak ini.

Lisensi komponen pihak ketiga tercantum di [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Pembuat

**Andi Arsal Nur**: [GitHub @andi-arsal](https://github.com/andi-arsal)

Copyright © 2026 Andi Arsal Nur
