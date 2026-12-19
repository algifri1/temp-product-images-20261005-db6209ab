from pathlib import Path
import subprocess, json, sys
root = Path(sys.argv[1]).resolve()
assert subprocess.check_output(["git","-C",str(root),"rev-parse","HEAD"],text=True).strip() == "80a8fc5413dee9db85547657a10745bb8994f84c"
rules = json.loads(Path(__file__).with_name("rules.json").read_text(encoding="utf-8"))
for rel, changes in rules.items():
    p=root/rel
    s=p.read_text(encoding="utf-8")
    for old,new in changes:
        if s.count(old)!=1: raise RuntimeError("Unexpected source: "+old)
        s=s.replace(old,new,1)
    p.write_text(s,encoding="utf-8",newline="\n")

(root/"crates/rf-app/src/folder_view/algifri_hub.rs").write_text(Path(__file__).with_name("native_hub.rs").read_text(encoding="utf-8"),encoding="utf-8",newline="\n")

(root/"crates/rf-app/src/algifri_version.txt").write_text(Path(__file__).with_name("VERSION").read_text(encoding="utf-8").strip(),encoding="utf-8")

subprocess.run([sys.executable, str(Path(__file__).with_name("naroar_brand.py")), str(root)], check=True)
