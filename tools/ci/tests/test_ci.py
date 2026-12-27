import datetime
import os
import pathlib
import sys
import unittest
from unittest import mock

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))

import check_repository
import find_build
import meta_store
import release_notes
import verify_apk
import version

ANDROID = "http://schemas.android.com/apk/res/android:"


def element(tag, **values):
    lines = [f"  E: {tag} (line=1)"]
    lines += [f'    A: {ANDROID}{key}(0x01010003)="{value}" (Raw: "{value}")' for key, value in values.items()]
    return "\n".join(lines)


def manifest(debuggable="false", extra=()):
    permissions = [*verify_apk.REQUIRED_PERMISSIONS, *extra]
    return "\n".join([
        "N: android=http://schemas.android.com/apk/res/android (line=2)",
        "  E: manifest (line=2)",
        f"    A: {ANDROID}versionCode(0x0101021b)=1234",
        f'    A: {ANDROID}versionName(0x0101021c)="1.2.0" (Raw: "1.2.0")',
        f"    A: {ANDROID}installLocation(0x010102b7)=0",
        '    A: package="com.lelongg.dusthunters" (Raw: "com.lelongg.dusthunters")',
        "  E: uses-sdk (line=3)",
        f"    A: {ANDROID}minSdkVersion(0x0101020c)=32",
        f"    A: {ANDROID}targetSdkVersion(0x01010270)=34",
        *[element("uses-permission", name=name) for name in permissions],
        element("uses-feature", name="com.oculus.feature.PASSTHROUGH", required="true"),
        element("uses-feature", name="android.hardware.vr.headtracking", required="true"),
        element("application", debuggable=debuggable),
        element("meta-data", name="com.oculus.supportedDevices", value="quest3|quest3s"),
        element("category", name="com.oculus.intent.category.VR"),
    ])


class VersionTests(unittest.TestCase):
    def test_code_increases_every_minute(self):
        start = datetime.datetime(2026, 12, 27, 10, 0, tzinfo=datetime.timezone.utc)
        self.assertEqual(version.version_code(start) + 1, version.version_code(start + datetime.timedelta(minutes=1)))

    def test_names(self):
        self.assertEqual("1.2.0", version.version_name("tag", "v1.2.0-rc.3", "", "abc"))
        self.assertEqual("1.2.1-dev.7", version.version_name("branch", "main", "v1.2.0-rc.3-7-gabcdef0", "abc"))
        self.assertEqual("0.1.0-dev.abcdef0", version.version_name("branch", "main", "", "abcdef0123"))
        with self.assertRaises(ValueError):
            version.version_name("tag", "vnext-rc.1", "", "abc")


class ApkTests(unittest.TestCase):
    def test_valid_manifest(self):
        self.assertEqual([], verify_apk.check_manifest(manifest(), "1.2.0", 1234))

    def test_debuggable_and_network_are_refused(self):
        problems = verify_apk.check_manifest(manifest("true", ["android.permission.INTERNET"]), "1.2.0", 1234)
        self.assertEqual(["the application is debuggable", "unexpected permission android.permission.INTERNET"], problems)

    def test_contents(self):
        names = [f"lib/arm64-v8a/{name}" for name in verify_apk.REQUIRED_LIBRARIES] + ["assets/bin/Data/data.unity3d"]
        self.assertEqual([], verify_apk.check_contents(names, 1000))
        self.assertTrue(verify_apk.check_contents(names + ["lib/armeabi-v7a/libunity.so"], 1000))

    def test_signature(self):
        digest = "ab" * 32
        report = f"Verified using v2 scheme (APK Signature Scheme v2): true\nSigner #1 certificate DN: CN=Dust\nSigner #1 certificate SHA-256 digest: {digest}\n"
        self.assertEqual(([], digest), verify_apk.check_signature(report, digest.upper()))
        self.assertTrue(verify_apk.check_signature(report.replace("CN=Dust", "CN=Android Debug"), "")[0])
        self.assertTrue(verify_apk.check_signature(report, "cd" * 32)[0])


class StoreTests(unittest.TestCase):
    def setUp(self):
        patch = mock.patch.dict(os.environ, {"META_APP_ID": "1", "META_APP_TOKEN": "secret", "META_AGE_GROUP": "TEENS_AND_ADULTS"})
        patch.start()
        self.addCleanup(patch.stop)

    def test_build_id(self):
        self.assertEqual("123", meta_store.build_id_from("done\nCreated Build ID: 123\n"))

    def test_promotion_uses_the_same_build(self):
        command = meta_store.promote_command("tool", "store", "123", None)
        self.assertEqual(["--destination-channel", "store", "--build-id", "123"], command[-4:])
        with self.assertRaises(SystemExit):
            meta_store.promote_command("tool", "store", "12; ls", None)

    def test_production_needs_a_release_candidate(self):
        self.assertEqual([], find_build.problems_for({"version": "1.2.0"}, "store"))
        self.assertTrue(find_build.problems_for({"version": "1.2.1-dev.7"}, "store"))
        self.assertEqual([], find_build.problems_for({"version": "1.2.1-dev.7"}, "BETA"))
        self.assertTrue(find_build.problems_for(None, "BETA"))


class RepositoryTests(unittest.TestCase):
    def test_secrets_are_found(self):
        self.assertTrue(check_repository.inspect("release.keystore", b""))
        self.assertTrue(check_repository.inspect("a.txt", b"-----BEGIN " + b"PRIVATE KEY-----"))
        self.assertEqual([], check_repository.inspect("a.txt", b"hello"))

    def test_pull_requests_never_reach_signing(self):
        text = "on:\n  pull_request:\njobs:\n  a:\n    env:\n      K: ${{ secrets.ANDROID_KEYSTORE_BASE64 }}\n"
        self.assertTrue(check_repository.workflow_problems("a.yml", text))

    def test_notes(self):
        changelog = "# Journal\n\n## [Non publié]\n\n- Nouveau\n\n## [1.0.0] - 2026-12-27\n\n- Premier\n"
        self.assertEqual("- Premier", release_notes.changelog_section(changelog, "1.0.0"))
        self.assertEqual("- Nouveau", release_notes.changelog_section(changelog, "1.0.1-dev.2"))


if __name__ == "__main__":
    unittest.main()
