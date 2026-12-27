import argparse
import os
import pathlib
import re
import subprocess
import sys

CHANNELS = ("ALPHA", "BETA", "RC", "store")
AGE_GROUPS = ("TEENS_AND_ADULTS", "MIXED_AGES", "CHILDREN")


def credentials():
    missing = [name for name in ("META_APP_ID", "META_APP_TOKEN", "META_AGE_GROUP") if not os.environ.get(name)]
    if missing:
        raise SystemExit("::error::missing " + ", ".join(missing))
    if os.environ["META_AGE_GROUP"] not in AGE_GROUPS:
        raise SystemExit("::error::META_AGE_GROUP must be one of " + ", ".join(AGE_GROUPS))
    return ["--app-id", os.environ["META_APP_ID"], "--token", os.environ["META_APP_TOKEN"], "--age-group", os.environ["META_AGE_GROUP"]]


def upload_command(tool, apk, channel, notes, symbols):
    command = [str(tool), "upload-quest-build", *credentials(), "--apk", str(apk), "--channel", channel,
               "--notes", notes.replace("\r", "").replace("\n", "\\n"), "--disable-progress-bar", "true"]
    if symbols:
        command += ["--debug-symbols-dir", str(symbols), "--debug-symbols-pattern", "*.so"]
    return command


def promote_command(tool, channel, build_id, source):
    command = [str(tool), "set-release-channel-build", *credentials(), "--destination-channel", channel]
    if build_id:
        if not re.fullmatch(r"\d+", build_id):
            raise SystemExit("::error::the build ID must be a number")
        return command + ["--build-id", build_id]
    return command + ["--source-channel", source]


def build_id_from(output):
    match = re.search(r"Created Build ID:\s*(\d+)", output)
    return match.group(1) if match else ""


def execute(command):
    process = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, check=False)
    output = process.stdout.replace(os.environ["META_APP_TOKEN"], "***")
    print(output)
    if process.returncode or re.search(r"^\s*ERROR:", output, re.MULTILINE):
        raise SystemExit("::error::the Meta tool reported a failure")
    return output


def publish_output(name, value):
    path = os.environ.get("GITHUB_OUTPUT")
    if path:
        with open(path, "a", encoding="utf-8") as stream:
            stream.write(f"{name}={value}\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tool", type=pathlib.Path, required=True)
    actions = parser.add_subparsers(dest="action", required=True)
    upload = actions.add_parser("upload")
    upload.add_argument("--apk", type=pathlib.Path, required=True)
    upload.add_argument("--channel", choices=CHANNELS[:3], required=True)
    upload.add_argument("--notes", type=pathlib.Path, required=True)
    upload.add_argument("--symbols", type=pathlib.Path)
    promote = actions.add_parser("promote")
    promote.add_argument("--channel", choices=CHANNELS, required=True)
    origin = promote.add_mutually_exclusive_group(required=True)
    origin.add_argument("--build-id")
    origin.add_argument("--source", choices=CHANNELS)
    arguments = parser.parse_args()

    if arguments.action == "promote":
        execute(promote_command(arguments.tool, arguments.channel, arguments.build_id, arguments.source))
        return 0
    notes = arguments.notes.read_text(encoding="utf-8")
    output = execute(upload_command(arguments.tool, arguments.apk, arguments.channel, notes, arguments.symbols))
    build_id = build_id_from(output)
    if not build_id:
        raise SystemExit("::error::the upload finished without a build ID")
    publish_output("build_id", build_id)
    return 0


if __name__ == "__main__":
    sys.exit(main())
