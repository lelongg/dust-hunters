import argparse
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
LIMIT = 1800


def changelog_section(text, version):
    for heading in (version, "Non publié"):
        match = re.search(rf"^## \[?{re.escape(heading)}\]?[^\n]*\n(.*?)(?=^## |\Z)", text, re.MULTILINE | re.DOTALL)
        if match and match.group(1).strip():
            return match.group(1).strip()
    return ""


def git(*arguments):
    return subprocess.run(["git", *arguments], cwd=ROOT, capture_output=True, text=True, check=False).stdout.strip()


def commits():
    previous = git("describe", "--tags", "--abbrev=0", "--match", "v[0-9]*", "HEAD^")
    log = git("log", "--no-merges", "--max-count=30", "--format=- %s", f"{previous}..HEAD" if previous else "HEAD")
    return log


def compose(section, log):
    parts = [part for part in (section, "Commits\n" + log if log else "") if part]
    text = "\n\n".join(parts)
    return text if len(text) <= LIMIT else text[:LIMIT].rsplit("\n", 1)[0] + "\n…"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    arguments = parser.parse_args()
    changelog = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    arguments.output.write_text(compose(changelog_section(changelog, arguments.version), commits()) + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
