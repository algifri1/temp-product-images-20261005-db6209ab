from pathlib import Path
import zipfile, hashlib, struct, json, sys
root=Path(sys.argv[1]).resolve()
out=Path(sys.argv[2]).resolve()
files=["rustyfiles.exe","directlook.exe","rustyfiles-shellguard.exe","rustyfiles-elevated.exe","rustyfiles_dialog.dll"]
settings='language = "system"\nauto_update = false\naddons_auto_update = false\ncatch_explorer_windows = false\ndock_enabled = false\ndock_show_desktop = false\nferry_enabled = false\nshell_hide_taskbar = false\nshell_tray_host = false\n'
start='@echo off\r\nsetlocal\r\nset "RUSTYFILES_CONFIG_DIR=%~dp0data"\r\nset "RUSTYFILES_MULTI_INSTANCE=1"\r\nset "RUSTYFILES_INSTANCE=algifri-native-v06"\r\nset "RUSTYFILES_NO_INDEX=1"\r\ncd /d "%~dp0current"\r\nstart "" "%~dp0current\\rustyfiles.exe"\r\nendlocal\r\n'
manifest={}
with zipfile.ZipFile(out,"x",compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    z.writestr(".portable",b"")
    z.writestr("data/settings.toml",settings)
    assert "\\rustyfiles.exe" in start and "\r" not in start.replace("\r\n","")
    z.writestr("Start-RustyFiles.cmd",start)
    z.writestr("README.txt","Experimental unsigned ALGIFRI Workspace V0.6, native Home workspace integrated with RustyFiles and Arabic RTL support. Choose Arabic in Settings; other languages remain available. Run Start-RustyFiles.cmd only. Do not enable shell integration, Dock, default manager, Open/Save interception, or elevation. Test on disposable files. Upstream: https://github.com/gelenmedya/rustyfiles/pull/2711. No installer or updater included.")
    for name in files:
        p=root/"target"/"release"/name
        b=p.read_bytes()
        off=struct.unpack_from("<I",b,60)[0]
        assert b[:2]==b"MZ" and b[off:off+6]==b"PE\0\0\x64\x86",name
        z.write(p,"current/"+name)
        manifest[name]=hashlib.sha256(b).hexdigest()
    z.write(root/"LICENSE","LICENSE")
    for p in (root/"vendor").rglob("*"):
        if p.is_file() and (p.name.upper().startswith(("LICENSE","COPYING","NOTICE")) or p.name=="VENDORED.md"):
            z.write(p,"licenses/"+p.relative_to(root).as_posix())
    z.writestr("SHA256.json",json.dumps(manifest,indent=2))
with zipfile.ZipFile(out) as z: assert z.testzip() is None
