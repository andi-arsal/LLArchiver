#!/usr/bin/env python3
"""Membuat paket .deb (Ubuntu/Debian) dari hasil `dotnet publish -r linux-x64 --self-contained`.
Pemakaian: make_deb.py <folder_publish> <ikon.png> <keluaran.deb> [versi] [arsitektur]
Tidak butuh dpkg: .deb dirakit langsung (ar + tar)."""
import hashlib, io, lzma, os, sys, tarfile, time

pub, icon, out = sys.argv[1], sys.argv[2], sys.argv[3]
version = sys.argv[4] if len(sys.argv) > 4 else "1.0.0"
arch = sys.argv[5] if len(sys.argv) > 5 else "amd64"
now = int(time.time())

DESKTOP = """[Desktop Entry]
Type=Application
Name=LLArchiver
GenericName=File Archiver
GenericName[id]=Pengarsip File
Comment=A light and simple file archiver
Comment[id]=Pengarsip file yang ringan dan sederhana
Exec=llarchiver %f
Icon=llarchiver
Terminal=false
Categories=Utility;Archiving;Compression;
MimeType=application/x-llarchive;application/zip;application/vnd.rar;application/x-7z-compressed;application/x-tar;application/gzip;application/x-bzip2;application/x-xz;
StartupWMClass=LLArchiver
"""

MIME = """<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="application/x-llarchive">
    <comment>LLArchiver archive</comment>
    <comment xml:lang="id">Arsip LLArchiver</comment>
    <magic priority="60"><match type="string" offset="0" value="LLARCH"/></magic>
    <glob pattern="*.llarchive"/>
  </mime-type>
</mime-info>
"""

COPYRIGHT = open(os.path.join(os.path.dirname(__file__), "..", "..", "LICENSE.txt"), encoding="utf-8", errors="replace").read()

POSTINST = """#!/bin/sh
set -e
if [ "$1" = "configure" ]; then
  command -v update-mime-database >/dev/null 2>&1 && update-mime-database /usr/share/mime || true
  command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q || true
  command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi
exit 0
"""
POSTRM = """#!/bin/sh
set -e
command -v update-mime-database >/dev/null 2>&1 && update-mime-database /usr/share/mime || true
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q || true
exit 0
"""

files = []   # (path_in_pkg, bytes, mode)
for root, _, names in os.walk(pub):
    for n in sorted(names):
        full = os.path.join(root, n)
        rel = os.path.relpath(full, pub).replace(os.sep, "/")
        if rel.endswith(".pdb"): continue
        data = open(full, "rb").read()
        mode = 0o755 if n == "LLArchiver" else 0o644
        files.append(("opt/llarchiver/" + rel, data, mode))
files.append(("usr/share/applications/llarchiver.desktop", DESKTOP.encode(), 0o644))
files.append(("usr/share/mime/packages/llarchiver.xml", MIME.encode(), 0o644))
files.append(("usr/share/doc/llarchiver/copyright", COPYRIGHT.encode(), 0o644))
files.append(("usr/share/icons/hicolor/256x256/apps/llarchiver.png", open(icon, "rb").read(), 0o644))

def add(tf, name, data=None, mode=0o644, typ=tarfile.REGTYPE, link=None):
    ti = tarfile.TarInfo("./" + name)
    ti.mtime = now; ti.uid = ti.gid = 0; ti.uname = ti.gname = "root"; ti.mode = mode; ti.type = typ
    if typ == tarfile.SYMTYPE: ti.linkname = link; tf.addfile(ti)
    elif typ == tarfile.DIRTYPE: tf.addfile(ti)
    else: ti.size = len(data); tf.addfile(ti, io.BytesIO(data))

def make_tar(builder):
    bio = io.BytesIO()
    with tarfile.open(fileobj=bio, mode="w", format=tarfile.GNU_FORMAT) as tf: builder(tf)
    return lzma.compress(bio.getvalue(), preset=9 | lzma.PRESET_EXTREME)

installed = sum(len(d) for _, d, _ in files) // 1024

def data_builder(tf):
    dirs = set()
    for p, _, _ in files:
        parts = p.split("/")[:-1]
        for i in range(1, len(parts) + 1): dirs.add("/".join(parts[:i]))
    dirs.add("usr/bin")
    for d in sorted(dirs): add(tf, d + "/", mode=0o755, typ=tarfile.DIRTYPE)
    for p, d, m in files: add(tf, p, d, m)
    add(tf, "usr/bin/llarchiver", typ=tarfile.SYMTYPE, mode=0o777, link="/opt/llarchiver/LLArchiver")

CONTROL = f"""Package: llarchiver
Version: {version}
Section: utils
Priority: optional
Architecture: {arch}
Depends: libc6, libfontconfig1, libx11-6, libice6, libsm6
Installed-Size: {installed}
Maintainer: Andi Arsal Nur <noreply@llarchiver.puter.site>
Homepage: https://llarchiver.puter.site
Description: Light and simple file archiver
 LLArchiver creates, opens and extracts ZIP and LLARCHIVE archives and reads
 RAR, 7z, TAR, GZ, BZ2 and XZ. LLARCHIVE supports solid LZMA compression and
 AES-256 encryption. Available in Bahasa Indonesia and English.
"""

md5 = "".join(f"{hashlib.md5(d).hexdigest()}  {p}\n" for p, d, _ in files)

def control_builder(tf):
    add(tf, "", mode=0o755, typ=tarfile.DIRTYPE)
    add(tf, "control", CONTROL.encode(), 0o644)
    add(tf, "md5sums", md5.encode(), 0o644)
    add(tf, "postinst", POSTINST.encode(), 0o755)
    add(tf, "postrm", POSTRM.encode(), 0o755)

control = make_tar(control_builder)
data = make_tar(data_builder)

def ar_member(name, payload):
    hdr = f"{name:<16}{now:<12}{0:<6}{0:<6}{'100644':<8}{len(payload):<10}`\n".encode()
    return hdr + payload + (b"\n" if len(payload) % 2 else b"")

with open(out, "wb") as f:
    f.write(b"!<arch>\n")
    f.write(ar_member("debian-binary", b"2.0\n"))
    f.write(ar_member("control.tar.xz", control))
    f.write(ar_member("data.tar.xz", data))
print(f"{out}: {os.path.getsize(out)/1048576:.1f} MB, {len(files)} file")
