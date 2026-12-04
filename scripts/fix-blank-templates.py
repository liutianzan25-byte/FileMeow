"""Remove the embedded blank-page thumbnail from FileMeow's blank Office templates.

Windows Explorer shows an Office file's embedded `docProps/thumbnail.jpeg` in
medium/large icon views and overlays the associated app's icon on it.  Our
generated blank documents carried an all-white thumbnail, so every file created
from them looked like a blank sheet of paper with the FileMeow badge instead of
FileMeow's colored per-type document icon.  Stripping the thumbnail (and its
package relationship) makes Explorer fall back to the registered .docx/.pptx
DefaultIcon.

Idempotent: run any time; already-clean templates are left untouched.

    python scripts/fix-blank-templates.py
"""
from __future__ import annotations

import os
import re
import sys
import tempfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEMPLATES = os.path.join(ROOT, "templates")
TARGETS = ["blank.docx", "blank.pptx"]

THUMB_NAMES = {"docProps/thumbnail.jpeg", "docProps/thumbnail.jpg", "docProps/thumbnail.png"}
THUMB_REL_RE = re.compile(
    r'<Relationship\b[^>]*metadata/thumbnail[^>]*/>',
    re.IGNORECASE,
)


def strip_thumbnail(path: str) -> bool:
    with zipfile.ZipFile(path) as src:
        names = src.namelist()
        has_thumb = any(n in THUMB_NAMES for n in names)
        rels = src.read("_rels/.rels").decode("utf-8") if "_rels/.rels" in names else ""
        rels_clean = THUMB_REL_RE.sub("", rels)
        has_rel = rels_clean != rels
        if not has_thumb and not has_rel:
            return False
        entries = [(info, src.read(info.filename)) for info in src.infolist()]

    fd, tmp = tempfile.mkstemp(suffix=".tmp", dir=os.path.dirname(path))
    os.close(fd)
    try:
        with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as dst:
            for info, data in entries:
                name = info.filename
                if name in THUMB_NAMES:
                    continue
                if name == "_rels/.rels":
                    data = rels_clean.encode("utf-8")
                # keep the original timestamps / attributes so Office accepts it
                dst.writestr(info, data)
        os.replace(tmp, path)
    finally:
        try:
            os.remove(tmp)
        except OSError:
            pass
    return True


def main() -> int:
    changed = 0
    for name in TARGETS:
        path = os.path.join(TEMPLATES, name)
        if not os.path.exists(path):
            print("missing", name, file=sys.stderr)
            continue
        if strip_thumbnail(path):
            changed += 1
            print("stripped thumbnail:", name)
        else:
            print("already clean:", name)
    print(f"done ({changed} file(s) changed)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
