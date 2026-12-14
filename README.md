<p align="center">
  <img src="splash.png" alt="LLArchiver" width="640">
</p>

<p align="center">
  <b>A light and simple file archiver for Windows, macOS, and Linux.</b><br>
  <i>Pengarsip file yang ringan dan sederhana untuk Windows, macOS, dan Linux.</i>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%20%7C%20macOS%20%7C%20Linux-0078D6" alt="Platform: Windows, macOS, Linux">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.7.2-512BD4" alt=".NET Framework 4.7.2">
  <img src="https://img.shields.io/badge/C%23-WinForms%20%7C%20Avalonia-239120" alt="C# WinForms, Avalonia">
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/license-MIT-green" alt="MIT License"></a>
</p>

<p align="center">
  🇬🇧 English &nbsp;·&nbsp; <a href="README-ID.md">🇮🇩 Bahasa Indonesia</a>
</p>

---

## Features

- **Create and modify archives** in ZIP and LLARCHIVE (`.llarchive`), including adding and deleting entries.
- **Open and extract** RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, and LZ (read-only).
- **Compression levels:** Store, Fast, Normal, Best, and Extreme (LLARCHIVE only).
- **Solid archives** (ZIP and LLARCHIVE) for a better ratio on many similar files. A solid ZIP wraps everything in one LZMA entry, so other apps see a single `LLArchiver.solid.zip` that must be extracted again.
- **Custom dictionary size** for ZIP and LLARCHIVE, from 64 KB to 512 MB (up to 256 MB on Linux and macOS, 128 MB on 32-bit Windows). A ZIP with a chosen dictionary uses LZMA, which Windows Explorer cannot extract.
- **LLACC compression** for 24-bit BMP images (LLARCHIVE only, Windows only).
- **AES-256 encryption** for LLARCHIVE, with file names encrypted as well.
- **Explorer context menu** (installed by the Windows installer): *Extract here*, *Extract to...*, and *Add to .llarchive archive*.
- **Tab context menu:** archive tabs offer *Refresh* and *Close Tab*; the File Manager tab offers *Refresh*.
- **Built-in file manager** with favorites, recent archives, and light and dark themes.
- **Two languages:** Bahasa Indonesia and English.

## Supported Formats

| Format | Open / extract | Create / modify | Password |
|---|:---:|:---:|---|
| LLARCHIVE (`.llarchive`) | ✅ | ✅ | AES-256, chosen when the archive is created |
| ZIP | ✅ | ✅ | Password-protected ZIP cannot be created |
| RAR, 7z, TAR, GZ, TGZ, BZ2, XZ, LZ | ✅ | ❌ | Read through [SharpCompress](https://github.com/adamhathcock/sharpcompress) |

The LLARCHIVE format, ZIP handling, and encryption are identical on every platform, so archives are interchangeable.

## Download and Install

Download from **[llarchiver.puter.site](https://llarchiver.puter.site/)**. The site picks the right version for your system automatically.

| Platform | File | Requirements |
|---|---|---|
| Windows 64-bit | `LLArchiver-Setup-x64.exe` | Windows 10 or later |
| Windows 32-bit | `LLArchiver-Setup-x86.exe` | Windows 10 or later |
| Linux (Debian / Ubuntu, x64) | `llarchiver_1.0.0_amd64.deb` | No .NET install needed (bundled) |
| macOS (Apple Silicon) | `LLArchiver-macOS-AppleSilicon.dmg` | No .NET install needed (bundled) |
| macOS (Intel) | `LLArchiver-macOS-Intel.dmg` | No .NET install needed (bundled) |

Windows 7 SP1 and 8.1 also work as long as .NET Framework 4.7.2 is installed.

> **Windows note:** the installer is signed with a self-signed certificate, so Windows SmartScreen may show a warning. The installer's options page has a **Trust the LLArchiver publisher certificate** checkbox (unchecked by default). Selecting it installs the certificate into the Windows trust stores, and it is removed again on uninstall.

> **macOS note:** the app is not signed or notarized by Apple. On Apple Silicon, run this once after copying to Applications:
> `codesign --force --deep -s - /Applications/LLArchiver.app` then `xattr -dr com.apple.quarantine /Applications/LLArchiver.app`.

> **Linux and macOS note:** the LLACC plugin is not available outside Windows. Extreme mode is available on every platform.

### Windows installer command-line options

| Command | Purpose |
|---|---|
| `LLArchiver-Setup.exe /S` | Silent install with default settings |
| `/D=C:\folder` | Set the destination folder |
| `/user` | Install for the current user only, no administrator rights |
| `/NODESKTOP` | No desktop shortcut |
| `/NOSTARTMENU` | No Start menu shortcuts |
| `/NOASSOC` | No `.llarchive` file association |
| `/TRUSTCERT` | Install the publisher certificate into the trust stores |
| `/lang=id` or `/lang=en` | Installer language |
| `Uninstall.exe /uninstall [/S]` | Uninstall |

## Keyboard Shortcuts

| Key | Action |
|---|---|
| `Ctrl` + `L` or `F4` | Focus the address bar |
| `Ctrl` + `W` | Close the active archive |
| `Alt` + `←` / `→` | Back / forward |
| `Alt` + `↑` | Up one level |

## Build from Source

### Windows version (WinForms)

**Prerequisites:** Windows, Visual Studio 2022 or Build Tools for Visual Studio 2022, and the .NET Framework 4.7.2 Developer Pack. All required libraries are already in the [`lib/`](lib/) folder.

Run from **Developer PowerShell for VS 2022**:

```powershell
git clone https://github.com/andi-arsal/LLArchiver.git
cd LLArchiver
msbuild LLArchiver.sln -p:Configuration=Release
```

The output is in `bin\Release\`. The `LLArchiver.Extreme.dll` plugin is built automatically. Use Visual Studio's MSBuild rather than `dotnet build`, because .NET Framework projects with language resources cannot be built with `dotnet build`.

In VS Code, install the recommended extensions, then press `Ctrl` + `Shift` + `B` to build or `F5` to debug.

### Windows installer

```powershell
powershell -ExecutionPolicy Bypass -File Installer\build-installer.ps1 -Arch x64   # or x86
```

The script builds the app, packs it, and produces `Installer\Output\LLArchiver-Setup-x64.exe` (or `-x86`). The installer is self-made, with no third-party tools.

To sign the output with a certificate from a CA, set the `SIGN_*` environment variables described in [`build-installer.ps1`](Installer/build-installer.ps1). Signing requires `signtool.exe` from the Windows SDK.

### Linux and macOS version (Avalonia)

The [`Cross/`](Cross/) folder holds the Avalonia version on .NET 10, which reuses the Windows archive engine. Its solution is [`Cross/LLArchiver.Cross.slnx`](Cross/LLArchiver.Cross.slnx) (Visual Studio 2022 17.13 or later, or Rider).

**Prerequisites:** .NET SDK 10 and Python 3 (`pip install pycdlib pillow`).

```powershell
powershell -ExecutionPolicy Bypass -File Cross\build-cross.ps1   # .deb + 2 .dmg -> Cross\dist
```

Packaging details and notes are in [`Cross/README.md`](Cross/README.md).

## Project Structure

```text
LLArchiver/
├── Archives/     # Archive formats, encryption, and plugin loader
├── UI/           # UI components, themes, and translations
├── Extreme/      # Extreme compression plugin (LLArchiver.Extreme.dll)
├── Cross/        # Linux and macOS version (Avalonia, .NET 10)
├── Installer/    # Installer source and build scripts
├── lib/          # Supporting libraries, including llacc.dll
├── Properties/   # Assembly information
├── MainForm.cs   # Main window
└── Program.cs    # Entry point and Explorer context-menu commands
```

## Technical Details

### Security of password-protected LLARCHIVE archives

- **AES-256-CBC** encryption.
- **PBKDF2-HMAC-SHA256** key derivation with 600,000 iterations.
- **Encrypt-then-MAC**: **HMAC-SHA256** is verified before any data is decrypted.
- The table of contents is encrypted too, so file names are hidden without the password.

Password-protected archives in the old format (version 1: PBKDF2-SHA1, no HMAC) can still be opened and modified, and are saved in the old format.

### Optional components

| File | Purpose | If the file is missing |
|---|---|---|
| `LLArchiver.Extreme.dll` | Extreme compression (LZMA with a large dictionary) | Extreme archives cannot be created, but existing ones can still be extracted |
| `llacc.dll` | LLACC compression for 24-bit BMP | Images compressed with LLACC can be neither created nor extracted |

Extreme compression uses more CPU and RAM and is much slower. Archives containing LLACC images also cannot be fully extracted by older LLArchiver versions.

## License

LLArchiver is released under the [MIT License](LICENSE.txt). The copyright notice, including the original author's name, must be included in every copy or substantial portion of the software.

Third-party component licenses are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

---

## Author

**Andi Arsal Nur**: [GitHub @andi-arsal](https://github.com/andi-arsal)

Copyright © 2026 Andi Arsal Nur
