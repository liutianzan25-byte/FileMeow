# -*- coding: utf-8 -*-
"""Generate the blank "new file" templates shipped with FileMeow.

The Windows "New" menu entries created by the installer copy these files, and
the in-app New File command copies the same bytes, so a freshly created file is
a genuine empty Office document instead of a hand-written OOXML stub.

Run:  python scripts/make-blank-templates.py
"""
import os
import sys

from docx import Document
from openpyxl import Workbook
from pptx import Presentation
from pptx.util import Emu

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "templates")

# Widescreen 16:9, the standard PowerPoint size (13.333in x 7.5in).  The old
# debug build produced 4:3 decks; this is the ratio desktop PowerPoint uses.
SLIDE_W = 12192000
SLIDE_H = 6858000


def make_docx(path):
    doc = Document()
    # A single empty paragraph keeps every consumer (Word, LibreOffice,
    # GenOffice) happy while still looking like a blank document.
    doc.add_paragraph()
    doc.save(path)


def make_xlsx(path):
    wb = Workbook()
    ws = wb.active
    ws.title = "Sheet1"
    wb.save(path)


def make_pptx(path):
    prs = Presentation()
    prs.slide_width = Emu(SLIDE_W)
    prs.slide_height = Emu(SLIDE_H)
    # python-pptx keeps the template's stale type="screen4x3" marker even after
    # the slide size is changed; PowerPoint/GenOffice read cx/cy, but other
    # tools trust the marker, so mark the presentation as true widescreen.
    prs.part._element.sldSz.set("type", "screen16x9")
    # Layout 6 is "Blank" in the default template: a real, empty slide.
    prs.slides.add_slide(prs.slide_layouts[6])
    prs.save(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    jobs = [
        ("blank.docx", make_docx),
        ("blank.xlsx", make_xlsx),
        ("blank.pptx", make_pptx),
    ]
    for name, fn in jobs:
        target = os.path.join(OUT, name)
        fn(target)
        print("%-12s %8d bytes" % (name, os.path.getsize(target)))
    # Text formats are created empty by the app / Explorer, no template file.
    return 0


if __name__ == "__main__":
    sys.exit(main())
