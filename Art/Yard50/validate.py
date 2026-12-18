"""Run Unity on an isolated copy when the project is open in another editor."""
from pathlib import Path
import shutil
import subprocess
from time import time_ns

root = Path(__file__).resolve().parents[2]
check = root / 'Builds' / 'YardCheck'
version = (root / 'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split()[-1]
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
(check / 'Art/Yard50').mkdir(parents=True, exist_ok=True)
if (check/'Temp/UnityLockfile').exists():
    raise RuntimeError('The verification editor is already open')
if not (root/'Assets/Scenes/Yard50.unity').exists():
    backup = check/'History'/str(time_ns())
    for asset in ['Scenes/Yard50.unity','Yard/Materials','Yard/Evening.asset']:
        for suffix in ('','.meta'):
            file = check/'Assets'/(asset+suffix)
            if file.exists():
                backup.mkdir(parents=True, exist_ok=True)
                file.rename(backup/file.name)
for folder in ('Assets','Packages','ProjectSettings'):
    (check/folder).mkdir(exist_ok=True)
    for item in (root/folder).rglob('*'):
        dest = check/item.relative_to(root)
        if item.is_dir():
            dest.mkdir(exist_ok=True, parents=True)
        elif not dest.exists() or item.stat().st_mtime_ns > dest.stat().st_mtime_ns:
            shutil.copy2(item,dest)
subprocess.run([str(unity),'-batchmode','-quit','-projectPath',str(check),
                '-executeMethod','Yard50Setup.Open','-logFile',str(check/'verify.log')],check=True)
report = (check/'Art/Yard50/route.txt').read_text()
print(report)
if 'FAIL' in report:
    raise SystemExit(1)
