import os
import sys
import zipfile

src = os.path.abspath(sys.argv[1])
out = os.path.abspath(sys.argv[2])
# Never ship per-user caches or temporary files that may have been created by
# test runs of the portable build.
EXCLUDE_TOP = {"userdata", "temp"}
files = []
for root, dirs, names in os.walk(src):
    if os.path.abspath(root) == src:
        dirs[:] = [d for d in dirs if d not in EXCLUDE_TOP]
    for name in names:
        files.append(os.path.join(root, name))
files.sort()
print(f"[payload] {len(files)} files -> {out}", flush=True)
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as z:
    for i, full in enumerate(files, 1):
        rel = os.path.relpath(full, src)
        z.write(full, rel)
        if i % 200 == 0:
            print(f"[payload] {i}/{len(files)}", flush=True)
print(f"[payload] done: {os.path.getsize(out)} bytes", flush=True)
