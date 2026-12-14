<p align="center">
  <img src="splash.png" alt="LLArchiver" width="640">
</p>

<p align="center">
  <b>Pengarsip file yang ringan dan sederhana untuk Windows, macOS, dan Linux.</b><br>
  <i>A light and simple file archiver for Windows, macOS, and Linux.</i>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%20%7C%20macOS%20%7C%20Linux-0078D6" alt="Platform: Windows, macOS, Linux">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.7.2-512BD4" alt=".NET Framework 4.7.2">
  <img src="https://img.shields.io/badge/C%23-WinForms%20%7C%20Avalonia-239120" alt="C# WinForms, Avalonia">
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/lisensi-MIT-green" alt="MIT License"></a>
</p>

<p align="center">
  <a href="README.md">🇬🇧 English</a> &nbsp;·&nbsp; 🇮🇩 Bahasa Indonesia
</p>

---

## Fitur

- **Buat dan ubah arsip** ZIP serta LLARCHIVE (`.llarchive`), termasuk menambah dan menghapus isinya.
- **Buka dan ekstrak** RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, dan LZ (hanya baca).
- **Tingkat kompresi:** Simpan, Cepat, Normal, Terbaik, dan Ekstrem (khusus LLARCHIVE).
- **Arsip solid** (ZIP dan LLARCHIVE) untuk rasio yang lebih baik pada banyak file yang mirip. ZIP solid membungkus semua file dalam satu entri LZMA, sehingga aplikasi lain hanya melihat satu `LLArchiver.solid.zip` yang harus diekstrak lagi.
- **Ukuran kamus bisa diatur sendiri** untuk ZIP dan LLARCHIVE, dari 64 KB sampai 512 MB (maksimum 256 MB di Linux dan macOS, 128 MB di Windows 32-bit). ZIP dengan kamus pilihan memakai LZMA, yang tidak bisa diekstrak Windows Explorer.
- **Kompresi LLACC** untuk gambar BMP 24-bit (khusus LLARCHIVE, hanya Windows).
- **Enkripsi AES-256** untuk LLARCHIVE, dengan nama file ikut terenkripsi.
- **Menu klik kanan Explorer** (dipasang oleh installer Windows): *Ekstrak di sini*, *Ekstrak ke...*, dan *Tambahkan ke dalam arsip .llarchive*.
- **Menu klik kanan pada tab:** tab arsip punya *Segarkan* dan *Tutup Tab*; tab Pengelola File punya *Segarkan*.
- **Pengelola file bawaan** dengan favorit, daftar arsip terakhir, serta tema terang dan gelap.
- **Dua bahasa:** Bahasa Indonesia dan English.

## Format yang Didukung

| Format | Buka / ekstrak | Buat / ubah | Password |
|---|:---:|:---:|---|
| LLARCHIVE (`.llarchive`) | ✅ | ✅ | AES-256, ditentukan saat arsip dibuat |
| ZIP | ✅ | ✅ | Tidak bisa membuat ZIP berpassword |
| RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, LZ | ✅ | ❌ | Dibaca lewat [SharpCompress](https://github.com/adamhathcock/sharpcompress) |

Format LLARCHIVE, ZIP, dan enkripsinya sama persis di semua platform, sehingga arsip bisa dipertukarkan.

## Unduh dan Instal

Unduh dari **[llarchiver.puter.site](https://llarchiver.puter.site/)**. Situs memilihkan versi yang sesuai dengan sistem Anda secara otomatis.

| Platform | Berkas | Kebutuhan |
|---|---|---|
| Windows 64-bit | `LLArchiver-Setup-x64.exe` | Windows 10 atau lebih baru |
| Windows 32-bit | `LLArchiver-Setup-x86.exe` | Windows 10 atau lebih baru |
| Linux (Debian / Ubuntu, x64) | `llarchiver_1.0.0_amd64.deb` | Tidak perlu memasang .NET (sudah dibundel) |
| macOS (Apple Silicon) | `LLArchiver-macOS-AppleSilicon.dmg` | Tidak perlu memasang .NET (sudah dibundel) |
| macOS (Intel) | `LLArchiver-macOS-Intel.dmg` | Tidak perlu memasang .NET (sudah dibundel) |

Windows 7 SP1 dan 8.1 juga bisa dipakai selama .NET Framework 4.7.2 terpasang.

> **Catatan Windows:** installer ditandatangani dengan sertifikat buatan sendiri (self-signed), sehingga Windows SmartScreen dapat menampilkan peringatan. Di halaman pilihan installer ada kotak centang **Percayai sertifikat penerbit LLArchiver** (tidak dicentang secara default). Memilihnya memasang sertifikat ke penyimpanan tepercaya Windows dan dicabut kembali saat uninstall.

> **Catatan macOS:** aplikasi belum ditandatangani atau dinotarisasi Apple. Di Apple Silicon, jalankan sekali setelah menyalin ke Applications:
> `codesign --force --deep -s - /Applications/LLArchiver.app` lalu `xattr -dr com.apple.quarantine /Applications/LLArchiver.app`.

> **Catatan Linux dan macOS:** plugin LLACC tidak tersedia di luar Windows. Mode Ekstrem tersedia di semua platform.

### Opsi baris perintah installer Windows

| Perintah | Fungsi |
|---|---|
| `LLArchiver-Setup.exe /S` | Instal senyap dengan pengaturan bawaan |
| `/D=C:\folder` | Menentukan folder tujuan |
| `/user` | Instal untuk pengguna saat ini saja, tanpa hak administrator |
| `/NODESKTOP` | Tanpa ikon desktop |
| `/NOSTARTMENU` | Tanpa pintasan menu Start |
| `/NOASSOC` | Tanpa asosiasi file `.llarchive` |
| `/TRUSTCERT` | Memasang sertifikat penerbit ke penyimpanan tepercaya |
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

### Versi Windows (WinForms)

**Prasyarat:** Windows, Visual Studio 2022 atau Build Tools for Visual Studio 2022, dan .NET Framework 4.7.2 Developer Pack. Semua pustaka yang dibutuhkan sudah ada di folder [`lib/`](lib/).

Jalankan dari **Developer PowerShell for VS 2022**:

```powershell
git clone https://github.com/andi-arsal/LLArchiver.git
cd LLArchiver
msbuild LLArchiver.sln -p:Configuration=Release
```

Hasilnya ada di `bin\Release\`. Plugin `LLArchiver.Extreme.dll` ikut dibangun otomatis. Gunakan MSBuild Visual Studio, bukan `dotnet build`, karena project .NET Framework yang punya resource bahasa tidak bisa dibangun dengan `dotnet build`.

Di VS Code, pasang ekstensi yang disarankan, lalu tekan `Ctrl` + `Shift` + `B` untuk build atau `F5` untuk debug.

### Installer Windows

```powershell
powershell -ExecutionPolicy Bypass -File Installer\build-installer.ps1 -Arch x64   # atau x86
```

Script ini membangun aplikasi, mengemasnya, lalu membuat `Installer\Output\LLArchiver-Setup-x64.exe` (atau `-x86`). Installer dibuat sendiri tanpa alat pihak ketiga.

Untuk menandatangani hasil build dengan sertifikat dari CA, atur variabel lingkungan `SIGN_*` yang dijelaskan di [`build-installer.ps1`](Installer/build-installer.ps1). Penandatanganan memerlukan `signtool.exe` dari Windows SDK.

### Versi Linux dan macOS (Avalonia)

Folder [`Cross/`](Cross/) berisi versi Avalonia di atas .NET 10 yang memakai ulang mesin arsip versi Windows. Solution-nya ada di [`Cross/LLArchiver.Cross.slnx`](Cross/LLArchiver.Cross.slnx) (Visual Studio 2022 17.13 atau lebih baru, atau Rider).

**Prasyarat:** .NET SDK 10 dan Python 3 (`pip install pycdlib pillow`).

```powershell
powershell -ExecutionPolicy Bypass -File Cross\build-cross.ps1   # .deb + 2 .dmg -> Cross\dist
```

Rincian paket dan catatan ada di [`Cross/README.md`](Cross/README.md).

## Struktur Proyek

```text
LLArchiver/
├── Archives/     # Format arsip, enkripsi, dan pemuat plugin
├── UI/           # Komponen antarmuka, tema, dan terjemahan
├── Extreme/      # Plugin kompresi Ekstrem (LLArchiver.Extreme.dll)
├── Cross/        # Versi Linux dan macOS (Avalonia, .NET 10)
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

---

## Pembuat

**Andi Arsal Nur**: [GitHub @andi-arsal](https://github.com/andi-arsal)

Copyright © 2026 Andi Arsal Nur
