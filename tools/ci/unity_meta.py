import argparse
import hashlib
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets"
GUID = re.compile(r"^guid: ([0-9a-f]{32})$", re.MULTILINE)


def assets():
    for path in sorted(ASSETS.rglob("*")):
        relative = path.relative_to(ASSETS)
        if path.suffix == ".meta" or any(part.startswith(".") or part.endswith("~") for part in relative.parts):
            continue
        if relative.parts[0] in ("Generated", "Oculus", "XR", "Resources", "Plugins"):
            continue
        yield path


def meta_of(path):
    return path.with_name(path.name + ".meta")


def write(path):
    guid = hashlib.md5(("dust-hunters/" + path.relative_to(ROOT).as_posix()).encode()).hexdigest()
    folder = "folderAsset: yes\n" if path.is_dir() else ""
    meta_of(path).write_text(f"fileFormatVersion: 2\nguid: {guid}\n{folder}", encoding="utf-8", newline="\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    arguments = parser.parse_args()
    problems = []
    seen = {}
    for path in assets():
        meta = meta_of(path)
        if not meta.exists():
            if not arguments.write:
                problems.append(f"missing {meta.relative_to(ROOT)}")
                continue
            write(path)
        match = GUID.search(meta.read_text(encoding="utf-8"))
        if not match:
            problems.append(f"no GUID in {meta.relative_to(ROOT)}")
        elif match.group(1) in seen:
            problems.append(f"{meta.relative_to(ROOT)} repeats the GUID of {seen[match.group(1)]}")
        else:
            seen[match.group(1)] = meta.relative_to(ROOT)
    for meta in ASSETS.rglob("*.meta"):
        if not meta.with_suffix("").exists():
            problems.append(f"orphan {meta.relative_to(ROOT)}")
    print("\n".join(problems) or f"{len(seen)} assets have a valid .meta file")
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main())
