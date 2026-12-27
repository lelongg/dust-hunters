import argparse
import hashlib
import json
import pathlib
import re
import subprocess
import sys
import zipfile

PACKAGE = "com.lelongg.dusthunters"
MIN_SDK = 32
TARGET_SDK = 34
MAX_BYTES = 1_000_000_000
DEVICES = {"quest3", "quest3s"}
REQUIRED_LIBRARIES = {"libil2cpp.so", "libunity.so", "libmain.so", "libOVRPlugin.so"}
REQUIRED_PERMISSIONS = {
    "horizonos.permission.HEADSET_CAMERA",
    "com.oculus.permission.USE_SCENE",
    "com.oculus.permission.USE_ANCHOR_API",
}
ALLOWED_PERMISSIONS = REQUIRED_PERMISSIONS | {
    "com.oculus.permission.HAND_TRACKING",
    "android.permission.VIBRATE",
    "android.permission.MODIFY_AUDIO_SETTINGS",
    PACKAGE + ".DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION",
}


def run(*command):
    return subprocess.run(command, capture_output=True, text=True, check=True).stdout


def attributes(tree, element):
    blocks = re.split(r"^\s*E: ", tree, flags=re.MULTILINE)
    found = []
    for block in blocks[1:]:
        if not re.match(rf"{re.escape(element)}[ (]", block):
            continue
        values = {}
        for line in block.splitlines()[1:]:
            match = re.match(r'\s*A: (?:\S*[:/])?(\w+)(?:\(0x[0-9a-f]+\))?=(?:"([^"]*)"|(\S+))', line)
            if match:
                values[match.group(1)] = match.group(2) if match.group(2) is not None else match.group(3)
        found.append(values)
    return found


def check_manifest(tree, version, version_code):
    problems = []
    manifest = attributes(tree, "manifest")[0]
    sdk = attributes(tree, "uses-sdk")[0]
    application = attributes(tree, "application")[0]
    permissions = {entry.get("name") for entry in attributes(tree, "uses-permission")}
    features = {entry.get("name"): entry for entry in attributes(tree, "uses-feature")}
    metadata = {entry.get("name"): entry.get("value") for entry in attributes(tree, "meta-data")}
    categories = {entry.get("name") for entry in attributes(tree, "category")}

    def expect(condition, message):
        if not condition:
            problems.append(message)

    expect(manifest.get("package") == PACKAGE, f"package is {manifest.get('package')}")
    expect(manifest.get("versionName") == version, f"version name is {manifest.get('versionName')}, expected {version}")
    expect(manifest.get("versionCode") == str(version_code), f"version code is {manifest.get('versionCode')}, expected {version_code}")
    expect(sdk.get("minSdkVersion") == str(MIN_SDK), f"minSdkVersion is {sdk.get('minSdkVersion')}")
    expect(sdk.get("targetSdkVersion") == str(TARGET_SDK), f"targetSdkVersion is {sdk.get('targetSdkVersion')}")
    expect(application.get("debuggable") in (None, "false"), "the application is debuggable")
    expect(application.get("testOnly") in (None, "false"), "the application is test-only")
    expect(manifest.get("installLocation") in ("0", "auto"), f"installLocation is {manifest.get('installLocation')}")
    for name in sorted(REQUIRED_PERMISSIONS - permissions):
        problems.append(f"missing permission {name}")
    for name in sorted(str(name) for name in permissions - ALLOWED_PERMISSIONS):
        problems.append(f"unexpected permission {name}")
    expect("com.oculus.feature.PASSTHROUGH" in features, "the passthrough feature is not declared")
    expect("android.hardware.vr.headtracking" in features, "head tracking is not declared")
    expect(set((metadata.get("com.oculus.supportedDevices") or "").split("|")) == DEVICES, f"supported devices are {metadata.get('com.oculus.supportedDevices')}")
    expect("com.oculus.intent.category.VR" in categories, "the VR category is missing")
    return problems


def check_contents(names, size):
    problems = []
    architectures = {name.split("/")[1] for name in names if re.match(r"lib/[^/]+/[^/]+\.so$", name)}
    if architectures != {"arm64-v8a"}:
        problems.append(f"architectures are {sorted(architectures)}")
    libraries = {name.rsplit("/", 1)[1] for name in names if name.startswith("lib/arm64-v8a/")}
    for name in sorted(REQUIRED_LIBRARIES - libraries):
        problems.append(f"missing library {name}")
    if not any(name.startswith("assets/bin/Data/") for name in names):
        problems.append("the Unity data is missing")
    if size > MAX_BYTES:
        problems.append(f"the APK weighs {size} bytes")
    return problems


def check_signature(report, expected):
    problems = []
    digests = re.findall(r"certificate SHA-256 digest: ([0-9a-f]{64})", report)
    if len(set(digests)) != 1:
        problems.append(f"{len(set(digests))} signing certificates")
    if "CN=Android Debug" in report:
        problems.append("the APK carries a debug signature")
    if not re.search(r"Verified using v[234][^:]*: true", report):
        problems.append("no v2 or later signature")
    wanted = re.sub(r"[^0-9a-f]", "", (expected or "").lower())
    if wanted and digests and digests[0] != wanted:
        problems.append("the signing certificate is not the expected one")
    return problems, digests[0] if digests else ""


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("apk", type=pathlib.Path)
    parser.add_argument("--build-tools", type=pathlib.Path, required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--version-code", type=int, required=True)
    parser.add_argument("--certificate", default="")
    parser.add_argument("--unsigned", action="store_true")
    parser.add_argument("--report", type=pathlib.Path)
    arguments = parser.parse_args()

    tree = run(arguments.build_tools / "aapt2", "dump", "xmltree", "--file", "AndroidManifest.xml", arguments.apk)
    problems = check_manifest(tree, arguments.version, arguments.version_code)
    with zipfile.ZipFile(arguments.apk) as archive:
        problems += check_contents(archive.namelist(), arguments.apk.stat().st_size)
    run(arguments.build_tools / "zipalign", "-c", "-P", "16", "4", arguments.apk)
    certificate = ""
    if not arguments.unsigned:
        report = run(arguments.build_tools / "apksigner", "verify", "--verbose", "--print-certs", arguments.apk)
        found, certificate = check_signature(report, arguments.certificate)
        problems += found
    digest = hashlib.sha256(arguments.apk.read_bytes()).hexdigest()
    if arguments.report:
        arguments.report.write_text(json.dumps({
            "version": arguments.version,
            "versionCode": arguments.version_code,
            "sha256": digest,
            "certificateSha256": certificate,
            "bytes": arguments.apk.stat().st_size,
        }, indent=2) + "\n", encoding="utf-8")
    for problem in problems:
        print(f"::error::{problem}")
    if not problems:
        print(f"{arguments.apk.name} passes every check, SHA-256 {digest}")
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main())
