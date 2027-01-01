"""Assemble the three local AI Task Overlay release archives. Never install or publish."""

import argparse
import hashlib
import io
import json
from pathlib import Path
import posixpath
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile


ROOT = Path(__file__).resolve().parents[2]
PROJECT = "Codex_Buddy.csproj"
GUIDES = tuple(f"{page}{language}.md" for page in ("README", "AI", "WEB")
               for language in ("", ".ko", ".ja"))
PREVIEW = "docs/assets/AI_Task_Overlay.gif"
PRESETS = "docs/assets/Presets.png"
INVENTORY = "Desktop_Windows.json"
REPORT = "_build/Desktop_Controls.json"
STAMP = ROOT / "_build/Setup_Release.json"
SETUP = ".build/setup/AI_Task_Overlay_Setup.exe"
LINK = ".build/publish/Codex_Buddy_Link.exe"
ICON = ".build/AI_Task_Overlay.ico"
EXTENSION = ("manifest.json", "worker.js", "detect.js", "status.html", "status.css", "status.js")
PNG = b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def read(name):
    path = ROOT / name
    require(path.resolve().is_relative_to(ROOT) and path.is_file(), f"Missing or external input: {name}")
    return path.read_bytes()


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def offline_guides():
    # Preserve the existing flat guide filenames in the Windows kit. Resolve
    # inline links against their original source before moving the pages.
    pages = {name if name == "README.md" else "docs/" + name: name for name in GUIDES}
    targets = {**pages, "LICENSE": "LICENSE", PREVIEW: PREVIEW, PRESETS: PRESETS}
    preview = read(PREVIEW)
    require(len(preview) <= 2 * 1024 * 1024 and preview.startswith(b"GIF89a")
            and preview.endswith(b";") and preview.count(b"\x21\xf9\x04") >= 2,
            f"Expected a reviewed animated GIF up to 2 MiB: {PREVIEW}")
    presets = read(PRESETS)
    require(len(presets) <= 512 * 1024 and presets.startswith(PNG)
            and presets.endswith(b"IEND\xaeB`\x82"), f"Expected a reviewed preset PNG: {PRESETS}")
    files = {PREVIEW: preview, PRESETS: presets}
    for source, name in pages.items():
        def relocate(match):
            link = match.group()
            if link.startswith("https://"):
                return link
            path = posixpath.normpath(posixpath.join(posixpath.dirname(source), link))
            require(path in targets, f"Unknown offline link in {source}: {link}")
            return targets[path]

        text = read(source).decode("utf-8")
        files[name] = re.sub(r"(?<=\]\()[^#)\s]+(?=[#)])", relocate, text).encode("utf-8")
    return files


def check_windows(observed):
    for name, window in observed.items():
        effects = window["effects"]
        for key in ("minimize", "maximize", "restore", "close"):
            require(effects[key] is True, f"Failed {name} {key}")
        for state, toggle in (("normal", "maximize"), ("maximized", "restore")):
            controls = window["states"][state]["controls"]
            for key in ("minimize", toggle, "close"):
                require(controls[key]["hit"] is True, f"Missing hit target: {name} {state} {key}")


def check_icons(binary, icon, role):
    # The icon generator emits seven PNG frames. Ignore an isolated PNG
    # signature constant in managed code, but reject any other actual frame.
    require(struct.unpack_from("<HHH", icon) == (0, 1, 7), "Unexpected stock icon directory")
    frames = []
    for index in range(7):
        size, start = struct.unpack_from("<II", icon, 14 + index * 16)
        frame = icon[start:start + size]
        require(len(frame) == size and frame.startswith(PNG) and frame in binary,
                f"Missing stock icon frame {index} in {role}")
        frames.append(frame)
    for match in re.finditer(PNG, binary):
        start = match.start()
        width, height = struct.unpack_from(">II", binary, start + len(PNG))
        if 0 < width < 2**31 and 0 < height < 2**31:
            require(binary.startswith(tuple(frames), start), f"Unexpected image in {role}")


def verify_build(setup):
    spec = json.loads(read(INVENTORY))
    report = json.loads(read(REPORT))
    require(report["version"] == spec["version"] == 1, "Unrecognized desktop report")
    sources = {name: digest(read(name)) for name in [INVENTORY, *spec["sources"]]}
    require(report["inputs"] == sources, "Desktop inputs changed. Run the full --setup build again.")
    require(set(spec["windows"]) == {"AiController", "BrowserGuide"}, "Review window inventory")
    binaries = {}
    for stage in ("development", "packaged"):
        build = report["builds"][stage]
        binaries[stage] = read(spec["builds"][stage])
        require(digest(binaries[stage]) == build["sha256"], f"Changed {stage} executable")
        require(build["windows"].keys() == spec["windows"].keys(), f"Incomplete {stage} window checks")
        check_windows(build["windows"])
    app, helper, icon = binaries["packaged"], read(LINK), read(ICON)
    for role, data in (("application", app), ("helper", helper), ("installer", setup)):
        require(data.startswith(b"MZ"), f"Invalid {role}")
        check_icons(data, icon, role)
    require(setup.count(app) == setup.count(helper) == 1, "Installer payload differs from tested binaries")
    return {key: digest(data) for key, data in (
        (SETUP, setup), (LINK, helper), (ICON, icon), (REPORT, read(REPORT)))}


def runtime_notices(framework, app):
    config = read(f"bin/Release/{framework}/win-x64/Codex_Buddy.runtimeconfig.json")
    require(config in app, "Runtime config differs from the packaged application")
    runtimes = json.loads(config)["runtimeOptions"]["includedFrameworks"]
    folders = json.loads(read("obj/project.assets.json"))["packageFolders"]
    notices = {}
    names = {"microsoft.netcore.app.runtime.win-x64": {
                "LICENSE-DotNet.txt": "LICENSE.TXT", "THIRD-PARTY-NOTICES.txt": "THIRD-PARTY-NOTICES.TXT"},
             "microsoft.windowsdesktop.app.runtime.win-x64": {"LICENSE-WindowsDesktop.txt": "LICENSE"}}
    for runtime in runtimes:
        version = runtime["version"]
        require(re.fullmatch(r"\d+\.\d+\.\d+", version), "Unexpected runtime version")
        package = runtime["name"].lower() + ".runtime.win-x64"
        require(package in names, f"Review notices for {package}")
        for target, filename in names[package].items():
            paths = [Path(folder) / package / version / filename for folder in folders]
            source = next((p for p in paths if p.is_file()), None)
            require(source is not None and source.stat().st_size > 0, f"Missing {package} {version} {filename}")
            notices[target] = source.read_bytes()
    require(len(notices) == 3, "Expected .NET and Windows Desktop notices")
    return notices


def archive(files):
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for name, data in files.items():
            z.writestr(name, data)
    with zipfile.ZipFile(output) as z:
        require(z.namelist() == list(files), "Unexpected archive entries")
        for name, data in files.items():
            require(z.read(name) == data, f"Archive mismatch: {name}")
    return output.getvalue()


def source_archive(head):
    source = git("archive", "--format=zip", "--prefix=AI_Task_Overlay/", head)
    paths = git("ls-tree", "-r", "--name-only", "-z", head).decode().split("\0")[:-1]
    with zipfile.ZipFile(io.BytesIO(source)) as z:
        entries = [item.filename for item in z.infolist() if not item.is_dir()]
        require(sorted(entries) == sorted("AI_Task_Overlay/" + name for name in paths), "Source inventory mismatch")
        for name in paths:
            data = z.read("AI_Task_Overlay/" + name)
            local = read(name)
            if name not in (PREVIEW, PRESETS):
                data, local = data.replace(b"\r\n", b"\n"), local.replace(b"\r\n", b"\n")
            require(data == local, f"Source differs from built checkout: {name}")
    return source


def package(destination, core):
    require(not destination.exists() and not destination.is_symlink(), "Choose a new output directory")
    require(destination.parent.is_dir(), "Create the output parent directory first")
    head = git("rev-parse", "HEAD").decode().strip()
    require(not git("status", "--porcelain"), "Commit reviewed changes before packaging")
    subprocess.run([shutil.which("pwsh") or "powershell.exe", "-NoProfile", "-File",
                    "_project/build/Verify_Source.ps1"], cwd=ROOT, check=True)
    if core:
        result = subprocess.check_output([sys.executable, "-I", "-B", str(core.resolve(strict=True)),
                                          "verify", "--repo", str(ROOT), "--desktop-interactions", "--design"], cwd=ROOT)
        checks = json.loads(result)
        require(checks["desktop"].get("interactions") == "PASS", "Missing browser and appearance checks")
        for scope in ("desktop", "design"):
            require(checks[scope]["status"] == "PASS", f"{scope} verification did not pass")
    setup = read(SETUP)
    require(verify_build(setup) == json.loads(STAMP.read_bytes()), "Changed setup. Repeat the --setup build.")
    project = ET.fromstring(read(PROJECT))
    version = project.findtext("PropertyGroup/Version", "")
    require(re.fullmatch(r"\d+\.\d+\.\d+", version), "Invalid project version")
    extension = {name: read("Browser/" + name) for name in EXTENSION}
    require(json.loads(extension["manifest.json"])["version"] == version, "Extension version mismatch")
    kit = {"LICENSE": read("LICENSE"), **offline_guides()}
    for name in ("Open_AI_Task_Overlay.cmd", "Invoke_BuddyTask.ps1"):
        kit[name] = read("_project/build/" + name)
    kit["AI_Task_Overlay_Setup.exe"] = setup
    extension["LICENSE"] = kit["LICENSE"]
    kit.update(runtime_notices(project.findtext("PropertyGroup/TargetFramework"),
                               read(".build/portable/Codex_Buddy.exe")))

    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        stage = Path(temp) / "archives"
        stage.mkdir()
        for role, data in (("source", source_archive(head)), ("extension", archive(extension)),
                           ("windows-x64", archive(kit))):
            name = f"AI_Task_Overlay-v{version}-{role}.zip"
            result = stage / name
            result.write_bytes(data)
            checksum = digest(data)
            require(digest(result.read_bytes()) == checksum, f"Write failed: {name}")
            (stage / (name + ".sha256")).write_text(f"{checksum}  {name}\n", encoding="ascii")
            print(checksum, name)
        require(not git("status", "--porcelain") and git("rev-parse", "HEAD").decode().strip() == head,
                "Source changed during packaging")
        stage.rename(destination)
    print("Verified", head, destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", nargs="?", type=Path, help="New directory under an existing parent")
    parser.add_argument("--core", type=Path, help="Path to Agent Core Tools/core.py for desktop and design checks")
    parser.add_argument("--stamp-setup", action="store_true", help="Build step following the setup self-test")
    args = parser.parse_args()
    if args.stamp_setup:
        if args.destination or args.core:
            parser.error("--stamp-setup must run alone")
        checks = verify_build(read(SETUP))
        with STAMP.open("x", encoding="utf-8") as output:
            json.dump(checks, output, indent=2)
        print("PASS setup payload, stock icon and native desktop checks")
    elif args.destination:
        package(args.destination, args.core)
    else:
        parser.error("Specify a new output directory")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, KeyError, subprocess.CalledProcessError, struct.error) as error:
        sys.exit(f"Packaging stopped: {error}")
