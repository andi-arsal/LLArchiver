#!/usr/bin/env python3
"""Membuat berkas .dmg (citra disk ISO9660 + Rock Ridge + Joliet) berisi LLArchiver.app dan pintasan /Applications.
Pemakaian: make_dmg.py <LLArchiver.app> <keluaran.dmg> [nama_volume]
Dibuat tanpa macOS: izin eksekusi disimpan lewat Rock Ridge, nama asli lewat Rock Ridge/Joliet."""
import io, os, sys, pycdlib

app, out = sys.argv[1], sys.argv[2]
vol = (sys.argv[3] if len(sys.argv) > 3 else "LLArchiver")[:30]
appname = os.path.basename(app.rstrip("/\\"))

iso = pycdlib.PyCdlib()
iso.new(interchange_level=3, rock_ridge="1.09", joliet=3, vol_ident=vol.upper().replace(" ", "_")[:30])

dcount = 0
fcount = 0
def isodir(parent_iso):
    global dcount
    dcount += 1
    return f"{parent_iso}/D{dcount:05d}"

def add_dir(host, parent_iso, parent_joliet, name):
    iso_path = isodir(parent_iso)
    jol = f"{parent_joliet}/{name}"
    iso.add_directory(iso_path, rr_name=name, joliet_path=jol, file_mode=0o040755)
    walk(host, iso_path, jol)

def walk(host, iso_dir, jol_dir):
    global fcount
    for n in sorted(os.listdir(host)):
        p = os.path.join(host, n)
        if os.path.isdir(p):
            add_dir(p, iso_dir, jol_dir, n)
        else:
            fcount += 1
            mode = 0o100755 if os.access(p, os.X_OK) or n == "LLArchiver" or n.endswith(".dylib") else 0o100644
            data = open(p, "rb").read()
            iso.add_fp(io.BytesIO(data), len(data), f"{iso_dir}/F{fcount:05d}.;1", rr_name=n,
                       joliet_path=f"{jol_dir}/{n}", file_mode=mode)

add_dir(app, "", "", appname)
iso.add_symlink("/APPLINK.;1", "Applications", "/Applications")   # tarik-dan-lepas ke Applications
iso.write(out)
iso.close()
print(f"{out}: {os.path.getsize(out)/1048576:.1f} MB, {fcount} file")
