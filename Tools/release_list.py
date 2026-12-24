"""List what is in a release zip, so installed games download only the files that changed.

usage: python Tools/release_list.py Builds/LastEmber-v0.4.1.3-windows.zip   -> ...-windows.files.txt next to it
"""
import hashlib, sys, zipfile

path = sys.argv[1]
assert path.endswith('-windows.zip'), path
with zipfile.ZipFile(path) as z, open(path[:-4] + '.files.txt', 'w', encoding='utf-8', newline='\n') as out:
    for name in z.namelist():
        if name.endswith('/'):
            continue
        with z.open(name) as f:
            out.write(f"{hashlib.file_digest(f, 'sha256').hexdigest()}  {name}\n")
