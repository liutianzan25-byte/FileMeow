from collections import Counter
from pathlib import Path

IGNORED = {"node_modules", ".git", "dist", "vendor"}


def scan(root: Path) -> Counter:
    counter: Counter = Counter()
    for p in root.rglob("*"):
        if any(part in IGNORED for part in p.parts):
            continue
        if p.is_file():
            counter[p.suffix.lower() or "(无扩展名)"] += 1
    return counter


if __name__ == "__main__":
    stats = scan(Path.cwd())
    for ext, count in stats.most_common(12):
        print(f"{ext:<16}{count:>6}")
