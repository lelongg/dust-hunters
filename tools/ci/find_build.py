import argparse
import json
import os
import re
import subprocess
import sys


def problems_for(record, channel):
    if not record:
        return ["no release of this repository records this build ID"]
    if channel == "store" and not re.fullmatch(r"\d+\.\d+\.\d+", record.get("version", "")):
        return [f"version {record.get('version')} was not built from a release candidate tag"]
    return []


def records(repository):
    page = 1
    while True:
        releases = json.loads(gh(f"repos/{repository}/releases?per_page=100&page={page}"))
        if not releases:
            return
        for release in releases:
            if not release["tag_name"].startswith("build-"):
                continue
            for asset in release["assets"]:
                if asset["name"] == "build.json":
                    yield json.loads(gh(f"repos/{repository}/releases/assets/{asset['id']}", "Accept: application/octet-stream"))
        page += 1


def gh(path, header="Accept: application/vnd.github+json"):
    return subprocess.run(["gh", "api", "-H", header, path], capture_output=True, text=True, check=True).stdout


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--build-id", required=True)
    parser.add_argument("--channel", required=True)
    arguments = parser.parse_args()
    record = next((item for item in records(os.environ["GITHUB_REPOSITORY"]) if item.get("metaBuildId") == arguments.build_id), None)
    problems = problems_for(record, arguments.channel)
    for problem in problems:
        print(f"::error::{problem}")
    if not problems:
        print(json.dumps(record, indent=2))
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main())
