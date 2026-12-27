import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
FORBIDDEN_NAMES = re.compile(r"\.(keystore|jks|p12|pfx|ulf|alf|apk|aab|pem)$|(^|/)\.env", re.IGNORECASE)
SECRETS = {
    "private key": re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    "GitHub token": re.compile(r"\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{60,})"),
    "Meta token": re.compile(r"\bFRL[A-Za-z0-9]{40,}"),
    "Unity licence": re.compile(r"<License id=\"Terms\""),
}
MAX_BYTES = 20_000_000


def inspect(name, content):
    problems = []
    if FORBIDDEN_NAMES.search(name):
        problems.append(f"{name} must not be committed")
    if len(content) > MAX_BYTES:
        problems.append(f"{name} weighs {len(content)} bytes")
    if b"\0" not in content[:4096]:
        text = content.decode("utf-8", errors="replace")
        problems += [f"{name} looks like it contains a {label}" for label, pattern in SECRETS.items() if pattern.search(text)]
    return problems


def workflow_problems(name, text):
    problems = []
    for reference in re.findall(r"^\s*(?:- )?uses:\s*(\S+)", text, re.MULTILINE):
        if not reference.startswith("./") and not re.search(r"@[0-9a-f]{40}$", reference):
            problems.append(f"{name}: {reference} is not pinned to a commit")
    if "pull_request_target" in text:
        problems.append(f"{name}: pull_request_target gives secrets to untrusted code")
    if re.search(r"^  pull_request:", text, re.MULTILINE) and re.search(r"secrets\.(ANDROID|META)_|secrets: inherit|^\s*environment:", text, re.MULTILINE):
        problems.append(f"{name}: a pull request workflow must not reach signing or publishing secrets")
    return problems


def main():
    names = subprocess.run(["git", "ls-files", "-z"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.split("\0")
    problems = []
    for name in filter(None, names):
        path = ROOT / name
        if path.is_file():
            problems += inspect(name, path.read_bytes())
    for path in sorted((ROOT / ".github/workflows").glob("*.yml")):
        problems += workflow_problems(path.name, path.read_text(encoding="utf-8"))
    for problem in problems:
        print(f"::error::{problem}")
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main())
