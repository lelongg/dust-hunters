import argparse
import datetime
import os
import re
import subprocess
import sys

EPOCH = datetime.datetime(2026, 1, 1, tzinfo=datetime.timezone.utc)
RELEASE_TAG = re.compile(r"^v(\d+)\.(\d+)\.(\d+)(?:-rc\.(\d+))?$")


def version_code(moment):
    minutes = int((moment - EPOCH).total_seconds() // 60)
    if not 0 < minutes < 2_100_000_000:
        raise ValueError(f"version code out of range: {minutes}")
    return minutes


def version_name(ref_type, ref_name, described, sha):
    if ref_type == "tag":
        match = RELEASE_TAG.match(ref_name)
        if not match:
            raise ValueError(f"{ref_name} is not a vMAJOR.MINOR.PATCH-rc.N tag")
        return ".".join(match.group(1, 2, 3))
    match = re.match(r"^v(\d+)\.(\d+)\.(\d+)(?:-rc\.\d+)?-(\d+)-g[0-9a-f]+$", described or "")
    if not match:
        return f"0.1.0-dev.{sha[:7]}"
    major, minor, patch, distance = (int(part) for part in match.groups())
    return f"{major}.{minor}.{patch + 1}-dev.{distance}"


def describe():
    result = subprocess.run(
        ["git", "describe", "--tags", "--long", "--match", "v[0-9]*"],
        capture_output=True, text=True, check=False)
    return result.stdout.strip()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--ref-type", default=os.environ.get("GITHUB_REF_TYPE", "branch"))
    parser.add_argument("--ref-name", default=os.environ.get("GITHUB_REF_NAME", ""))
    parser.add_argument("--sha", default=os.environ.get("GITHUB_SHA", "0000000"))
    arguments = parser.parse_args()
    name = version_name(arguments.ref_type, arguments.ref_name, describe(), arguments.sha)
    code = version_code(datetime.datetime.now(datetime.timezone.utc))
    lines = f"version={name}\nversion_code={code}\n"
    output = os.environ.get("GITHUB_OUTPUT")
    if output:
        with open(output, "a", encoding="utf-8") as stream:
            stream.write(lines)
    print(lines, end="")
    return 0


if __name__ == "__main__":
    sys.exit(main())
