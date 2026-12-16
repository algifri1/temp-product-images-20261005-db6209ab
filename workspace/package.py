from pathlib import Path
import sys, zipfile, json, hashlib, shutil
src=Path(sys.argv[1]); exe=Path(sys.argv[2]); out=Path(sys.argv[3])
with zipfile.ZipFile(src) as z:
    assert z.testzip() is None
    entries={x.filename:z.read(x) for x in z.infolist() if not x.is_dir()}
manifest=json.loads(entries["SHA256.json"])
for name,h in manifest.items():
    assert hashlib.sha256(entries["current/"+name]).hexdigest()==h
settings=entries["data/settings.toml"].decode("utf-8")
assert "[[toolbar_commands]]" not in settings
settings += '\n[[toolbar_commands]]\nlabel = "ALGIFRI Workspace"\nprogram = "%ALGIFRI_WORKSPACE_EXE%"\narguments = ""\ntooltip = "تحليل التخزين، المشاريع، والبحث داخل النصوص"\nin_menu = true\n'
entries["data/settings.toml"]=settings.encode("utf-8")
launcher=entries.pop("Start-RustyFiles.cmd").decode("ascii")
launcher=launcher.replace("multilingual-rtl-v04","algifri-workspace-v05").replace('set "RUSTYFILES_NO_INDEX=1"', 'set "RUSTYFILES_NO_INDEX=1"\r\nset "ALGIFRI_WORKSPACE_EXE=%~dp0current\\AlgifriWorkspace.exe"')
assert "ALGIFRI_WORKSPACE_EXE" in launcher
entries["Start-RustyFiles.cmd"]=launcher.encode("ascii")
entries["Start-Workspace.cmd"]=('@echo off\r\nsetlocal\r\nset "RUSTYFILES_CONFIG_DIR=%~dp0data"\r\nset "RUSTYFILES_MULTI_INSTANCE=1"\r\nset "RUSTYFILES_INSTANCE=algifri-workspace-v05"\r\nset "RUSTYFILES_NO_INDEX=1"\r\nset "ALGIFRI_WORKSPACE_EXE=%~dp0current\\AlgifriWorkspace.exe"\r\nstart "" "%ALGIFRI_WORKSPACE_EXE%"\r\nendlocal\r\n').encode("ascii")
entries["current/AlgifriWorkspace.exe"]=exe.read_bytes()
manifest["AlgifriWorkspace.exe"]=hashlib.sha256(exe.read_bytes()).hexdigest()
entries["SHA256.json"]=json.dumps(manifest,indent=2).encode()
entries["ALGIFRI-README.txt"]=("Experimental ALGIFRI Workspace v0.5. Bundles the unchanged v0.4 RustyFiles binaries. Launch Start-RustyFiles.cmd and choose ALGIFRI Workspace from the custom toolbar; alternatively Start-Workspace.cmd. Extract to a fresh folder, not on top of existing installations. Read-only storage scan and text search; project links saved locally. No deletion, no automatic transfer, no OCR, no AI or telemetry. Limits: 200,000 entries, 1,000 displayed matches, 2 MiB per text file. Logical sizes, not allocated or deduplicated. Unofficial test, unsigned. Original MIT copyright and license retained.").encode()
with zipfile.ZipFile(out,"x",zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for k,v in entries.items(): z.writestr(k,v)
with zipfile.ZipFile(out) as z: assert z.testzip() is None
print("Verified base payload and packaged workspace.")
