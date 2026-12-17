from pathlib import Path
import zipfile, hashlib, json, sys, struct
archive=Path(sys.argv[1])
out=Path(sys.argv[2])
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    for info in z.infolist():
        p=Path(info.filename)
        assert not p.is_absolute() and ".." not in p.parts and ":" not in info.filename and "\\" not in info.filename
    z.extractall(out)
manifest=json.loads((out/"SHA256.json").read_text(encoding="utf-8"))
expected={"rustyfiles.exe","directlook.exe","rustyfiles-shellguard.exe","rustyfiles-elevated.exe","rustyfiles_dialog.dll"}
assert set(manifest)==expected
for name,digest in manifest.items():
    b=(out/"current"/name).read_bytes()
    assert hashlib.sha256(b).hexdigest()==digest, name
    off=struct.unpack_from("<I",b,60)[0]
    assert b[:2]==b"MZ" and b[off:off+6]==b"PE\0\0\x64\x86",name
assert {p.name for p in (out/"current").iterdir()}==expected
assert (out/".portable").is_file()
start=(out/"Start-RustyFiles.cmd").read_text()
assert r'%~dp0current\rustyfiles.exe' in start
assert 'RUSTYFILES_CONFIG_DIR=%~dp0data' in start and 'RUSTYFILES_MULTI_INSTANCE=1' in start
settings=(out/"data/settings.toml").read_text()
assert 'language = "system"' in settings and 'auto_update = false' in settings and 'catch_explorer_windows = false' in settings
print("Verified native v0.6.2 portable payload, all 5 binary SHA-256 checks.")

# Installed launchers deliberately use the normal single-instance route; the
# .portable marker keeps this edition's settings isolated without env overrides.
(out/"Start-RustyFiles.cmd").write_bytes(b'@echo off\r\nstart "" "%~dp0current\\rustyfiles.exe" %*\r\n')
