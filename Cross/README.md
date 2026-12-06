# LLArchiver lintas-platform (Linux Debian, macOS)

Versi WinForms di folder induk tetap untuk Windows. Folder ini berisi versi Avalonia (.NET 10):

| Proyek | Isi |
|---|---|
| `LLArchiver.Core` | Mesin arsip yang sama dengan versi Windows: kode sumber `Archives\*.cs` dan `UI\Loc.cs` **ditautkan**, bukan disalin. `Shims.cs` mengganti plugin khusus Windows (Ekstrem dibangun langsung; LLACC tidak tersedia di luar Windows). |
| `LLArchiver.App` | UI bersama (Avalonia): buka/buat arsip, jelajah folder, ekstrak, tambah file/folder, hapus, kata sandi, ID/EN. |
| `LLArchiver.Desktop` | Head Linux dan macOS. |
| `packaging` | `make_deb.py` (.deb tanpa dpkg), `make_dmg.py` (.dmg tanpa macOS), `Info.plist`, ikon. |

## Build

```powershell
powershell -ExecutionPolicy Bypass -File Cross\build-cross.ps1   # .deb + 2 .dmg -> Cross\dist
```

Syarat: .NET SDK 10, Python 3 (`pip install pycdlib pillow`).

## Catatan

- **macOS belum ditandatangani.** Di Apple Silicon jalankan sekali setelah menyalin ke Applications:
  `codesign --force --deep -s - /Applications/LLArchiver.app` lalu `xattr -dr com.apple.quarantine /Applications/LLArchiver.app`.
  Tanda tangan/notarisasi resmi butuh Apple Developer ID dan Mac.
- `.dmg` berupa citra ISO9660 + Rock Ridge (dirakit tanpa macOS), tidak terkompresi.
- Format LLARCHIVE, ZIP, dan enkripsi sama persis dengan versi Windows, sehingga arsip bisa dipertukarkan.
