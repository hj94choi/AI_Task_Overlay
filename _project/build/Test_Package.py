"""Exercise release boundaries with synthetic inputs, without installing anything."""

import importlib.util
import io
import json
import re
from pathlib import Path
import struct
import unittest
from unittest.mock import patch
import zipfile


spec = importlib.util.spec_from_file_location("release", Path(__file__).with_name("Package_Release.py"))
release = importlib.util.module_from_spec(spec)
spec.loader.exec_module(release)


def frame(size):
    return release.PNG + struct.pack(">II", size, size) + b"synthetic"


class PackageTests(unittest.TestCase):
    def test_csharp_warning_policy(self):
        project = release.ET.fromstring(release.read(release.PROJECT))
        for name, value in (("TreatWarningsAsErrors", "true"), ("Nullable", "enable")):
            settings = project.findall(f"./PropertyGroup/{name}")
            self.assertEqual([item.text for item in settings], [value], name)
            self.assertIsNone(settings[0].get("Condition"), name)
            self.assertIsNone(project.find(f"./PropertyGroup[{name}]").get("Condition"), name)

    def test_csharp_layout(self):
        root = release.ROOT
        project = release.ET.fromstring(release.read(release.PROJECT))
        patterns = [item.get("Include") for item in project.iter("Compile")]
        self.assertEqual(project.findtext(".//EnableDefaultCompileItems"), "false")
        self.assertCountEqual(patterns, ["_project/src/**/*.cs", "_project/tests/**/*.cs"])
        self.assertFalse(list(root.glob("*.cs")), "Move root C# files under _project/src or _project/tests")
        sources = {p.relative_to(root).as_posix() for pattern in patterns for p in root.glob(pattern)}
        self.assertIn("_project/src/Program.cs", sources)
        self.assertTrue(any(s.startswith("_project/tests/") for s in sources))
        for name in sources:
            if name != "_project/src/Program.cs":
                self.assertGreaterEqual(len(name.split("/")), 4, f"Choose a feature directory for {name}")
            if name.endswith(("Test.cs", "Tests.cs")):
                self.assertTrue(name.startswith("_project/tests/"), f"Move {name} under _project/tests")
        for plan in (release.INVENTORY, "Design_Reference.json"):
            paths = json.loads(release.read(plan))["sources"]
            self.assertCountEqual([p for p in paths if p.endswith(".cs")], sources, plan)

    def test_document_layout(self):
        root = release.ROOT
        self.assertEqual({p.name for p in root.glob("*.md")} - {"SECURITY.md"}, {"README.md", "AGENTS.md"})
        expected = (set(release.GUIDES) - {"README.md"}) | {"RELEASE.md"}
        self.assertEqual({p.name for p in (root / "docs").glob("*.md")}, expected)

    def test_offline_guides(self):
        expected = {page + suffix for page in ("README", "AI", "WEB")
                    for suffix in (".md", ".ko.md", ".ja.md")}
        self.assertCountEqual(release.GUIDES, expected)
        preview = "docs/assets/AI_Task_Overlay.gif"
        presets = "docs/assets/Presets.png"
        with zipfile.ZipFile(io.BytesIO(release.archive(release.offline_guides()))) as z:
            self.assertCountEqual(z.namelist(), expected | {preview, presets})
            self.assertEqual(z.read(preview), release.read(preview))
            self.assertEqual(z.read(presets), release.read(presets))
            guides = {name: z.read(name).decode("utf-8") for name in expected}
        for file in expected:
            text = guides[file]
            if file.startswith("README"):
                self.assertIn("](" + presets + ")", text)
                self.assertRegex(text, r"!\[[^\]\n]+\]\(" + re.escape(preview) + r"\)")
            if file.count(".") == 1:
                self.assertNotRegex(text, r"(?m)^#+ .*[가-힣ぁ-ヺ]")
                for locale in ("ko", "ja"):
                    self.assertIn("](" + file.replace(".md", f".{locale}.md") + ")", text)
            for link in re.findall(r"\]\((?!https://)([^)]+)\)", text):
                target, _, anchor = link.partition("#")
                target = target or file
                self.assertIn(target, expected | {"LICENSE", preview, presets}, file)
                if anchor:
                    headings = re.findall(r"(?m)^#+ (.+)$", guides[target])
                    slugs = {re.sub(r"[^\w -]", "", h.lower()).replace(" ", "-") for h in headings}
                    self.assertIn(anchor, slugs, f"Broken link in {file}: {link}")

    def test_offline_links_do_not_hide_stale_source_paths(self):
        read = release.read
        def stale(name):
            return b"[Old path](AI.md#english)" if name == "README.md" else read(name)

        with patch.object(release, "read", side_effect=stale):
            with self.assertRaisesRegex(ValueError, "Unknown offline link in README.md: AI.md"):
                release.offline_guides()

    def test_preview_rejects_unexpected_content(self):
        for content in (b"not a GIF", b"GIF89a\x21\xf9\x04;", b"GIF89a" + b"\x21\xf9\x04" * 700000 + b";"):
            with patch.object(release, "read", return_value=content):
                with self.assertRaisesRegex(ValueError, "animated GIF"):
                    release.offline_guides()

    def test_preset_image_rejects_wrong_content(self):
        read = release.read
        for content in (b"not a PNG", read(release.PRESETS) + b"trailing data"):
            with patch.object(release, "read", side_effect=lambda path: content if path == release.PRESETS else read(path)):
                with self.assertRaisesRegex(ValueError, "preset PNG"):
                    release.offline_guides()

    def test_public_entry_points(self):
        project = release.ET.fromstring(release.read(release.PROJECT))
        title = project.findtext(".//Product")
        version = project.findtext(".//Version")
        self.assertEqual(title, "AI Task Overlay")
        self.assertEqual(title, project.findtext(".//AssemblyTitle"))
        browser = json.loads(release.read("Browser/manifest.json"))
        self.assertEqual((browser["name"], browser["version"]), (title, version))
        base = title.replace(" ", "_")
        tag = f"v{version}"
        repo = f"https://github.com/hj94choi/{base}"
        archive = f"{base}-{tag}-windows-x64.zip"
        download = f"{repo}/releases/download/{tag}/{archive}"
        readme = release.read("README.md").decode().splitlines()
        self.assertEqual(readme[0], "# " + title)
        self.assertEqual(readme[2].split()[:3], title.split())
        self.assertIn("Windows desktop", readme[2])
        intro = "\n".join(readme[:15])
        for url in (download, download + ".sha256", f"{repo}/releases/tag/{tag}"):
            self.assertIn(f"]({url})", intro)
        self.assertIn(Path(release.SETUP).name, intro)
        self.assertIn(f"Open_{base}.cmd", intro)
        self.assertTrue(release.read(f"Build_{base}.cmd"))
        self.assertTrue(release.read(f"_project/build/Open_{base}.cmd"))

    def setUp(self):
        frames = [frame(2**n) for n in range(2, 9)]
        images = b"".join(frames)
        icon = struct.pack("<HHH", 0, 1, 7)
        for i, data in enumerate(frames):
            icon += struct.pack("<8xII", len(data), 6 + 7*16 + i*len(data))
        self.files = {release.ICON: icon + images, release.LINK: b"MZhelper" + images,
                      "dev": b"MZdev", "app": b"MZapp" + images, "input": b"reviewed"}
        self.setup = b"MZsetup" + images + self.files["app"] + self.files[release.LINK]
        windows = {"AiController", "BrowserGuide"}
        inventory = dict(version=1, sources=["input"], windows=dict.fromkeys(windows, {}),
                         builds={"development": "dev", "packaged": "app"})
        self.files[release.INVENTORY] = json.dumps(inventory).encode()
        effects = dict(minimize=True, maximize=True, restore=True, close=True)
        states = {state: dict(controls={name: dict(hit=True) for name in ("minimize", toggle, "close")})
                  for state, toggle in (("normal", "maximize"), ("maximized", "restore"))}
        measurements = {name: dict(effects=effects, states=states) for name in windows}
        self.report = dict(version=1, inputs={n: release.digest(self.files[n]) for n in [release.INVENTORY, "input"]},
                           builds={k: dict(windows=measurements, sha256=release.digest(self.files[n]))
                                   for k, n in inventory["builds"].items()})

    def verify(self):
        self.files[release.REPORT] = json.dumps(self.report).encode()
        with patch.object(release, "read", side_effect=self.files.__getitem__):
            return release.verify_build(self.setup)

    def test_shared_archive_excludes_unselected_files(self):
        self.assertEqual(self.verify()[release.SETUP], release.digest(self.setup))
        self.files["sample.buddy"] = b"user data"
        with zipfile.ZipFile(io.BytesIO(release.archive({"Setup.exe": self.setup}))) as z:
            self.assertEqual(z.namelist(), ["Setup.exe"])
            self.assertEqual(z.read("Setup.exe"), self.setup)

    def test_release_does_not_offer_a_second_build(self):
        obsolete = re.compile(
            r"_project[/\\](?:local|assets)\b|UseLocalPet|(?:personal|private) builds?\b"
            r"|개인(?:용으로 별도)? 빌드", re.IGNORECASE)
        patterns = ("*.md", "docs/*.md", "_project/src/**/*.cs", "_project/tests/**/*.cs",
                    "*.csproj", "*.cmd", "_project/build/*.cmd",
                    "_project/build/*.ps1", "_project/setup/*.rc", "_project/link/*.rc")
        for pattern in patterns:
            for path in release.ROOT.glob(pattern):
                with self.subTest(source=path.name):
                    match = obsolete.search(path.read_text(encoding="utf-8-sig"))
                    self.assertIsNone(match, "Keep custom media in the user profile only")

    def test_unexpected_image(self):
        self.setup += frame(1536)
        with self.assertRaisesRegex(ValueError, "Unexpected image"):
            self.verify()

    def test_changed_source(self):
        self.files["input"] = b"modified"
        with self.assertRaisesRegex(ValueError, "inputs changed"):
            self.verify()

    def test_changed_application(self):
        self.files["app"] += b"changed"
        with self.assertRaisesRegex(ValueError, "Changed packaged"):
            self.verify()

    def test_mismatched_helper_in_setup(self):
        self.setup = self.setup.replace(b"MZhelper", b"MZold")
        with self.assertRaisesRegex(ValueError, "payload differs"):
            self.verify()

    def test_failed_window_action(self):
        self.report["builds"]["packaged"]["windows"]["AiController"]["effects"]["close"] = False
        with self.assertRaisesRegex(ValueError, "close"):
            self.verify()

    def test_existing_directory_is_never_replaced(self):
        with self.assertRaisesRegex(ValueError, "new output directory"):
            release.package(Path.cwd(), None)


if __name__ == "__main__":
    unittest.main()
