"""Compare the two native Windows builds to reviewed 96 DPI desktop fixtures.

The reference includes the 0.13.2 controller dropdowns and the original
0.10.2 guide and caption regions. The
product title and folder drag label changed. Compare the caption actions
separately and split the guide around the text of that button. Inspect both
renamed labels in the full captures. Never refresh expectations on test runs.

Run on the reference Windows host with Pillow after the regular setup build.
The native tests still run on all supported display scales.
"""
import hashlib
import json
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
PLAN = "Design_Reference.json"
OUTPUT = ROOT / "_build"
STAGES = {"development": "guide", "packaged": "guide-portable"}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def rgb(pixel):
    return "#%02X%02X%02X" % pixel


def button(image, x, y):
    """Scan across the first ordinary control inside its straight edges."""
    pixel = image.getpixel
    background = pixel((0, 0))
    left, top = x, y
    right, bottom = x, y
    while left and pixel((left - 1, y)) != background:
        left -= 1
    while top and pixel((x, top - 1)) != background:
        top -= 1
    while right < image.width and pixel((right, y)) != background:
        right += 1
    while bottom < image.height and pixel((x, bottom)) != background:
        bottom += 1
    return {"action.width": right - left, "action.height": bottom - top,
            "action.border_color": rgb(pixel((left, y))), "action.background": rgb(pixel((x, y)))}


def caption(image):
    background = image.getpixel((0, 0))
    # The leftmost control in this clip is the minimize glyph.
    ink = [x for x in range(40, 77)
           if any(image.getpixel((x, y)) != background for y in range(image.height))]
    if not ink:
        raise ValueError("Missing minimize glyph")
    return {"caption.background": rgb(background), "minimize_ink.width": max(ink) - min(ink) + 1}


def regions(image, controller):
    expected = (444, 519 if controller else 509)
    if image.mode != "RGB" or image.size != expected:
        raise ValueError(f"Require opaque RGB at 96 DPI {expected}, got {image.mode} {image.size}")
    bar = image.crop((300, 0, image.width, 41))
    yield "caption", bar, caption(bar)
    if controller:
        body = image.crop((0, 41, image.width, image.height))
        yield "body", body, button(body, 306, 176)
    else:
        upper = image.crop((0, 41, image.width, 237))
        lower = image.crop((0, 255, image.width, image.height))
        yield "steps", upper, button(upper, 32, 50)
        yield "footer", lower, button(lower, 32, 216)


def captures(directory, stage, prefix):
    for panel, suffix in (("controller", ".controller"), ("guide", "")):
        for mode, palette in (("white", ""), ("dark", ".dark")):
            for language, locale in (("ko", ""), ("en", ".en"), ("ja", ".ja")):
                path = directory / f"{prefix}{suffix}{palette}{locale}.png"
                with Image.open(path) as image:
                    for role, part, metrics in regions(image, panel == "controller"):
                        key = f"{stage}_{panel}_{mode}_{language}_{role}"
                        yield key, part.tobytes(), {"size": list(part.size), "metrics": metrics}


def main():
    report = OUTPUT / "Design_Observations.json"
    if report.exists():
        report.unlink()
    plan = json.loads((ROOT / PLAN).read_bytes())
    native = json.loads((OUTPUT / "Desktop_Controls.json").read_bytes())
    inputs = {name: digest((ROOT / name).read_bytes()) for name in [PLAN, *plan["sources"]]}
    if inputs != native["inputs"] or set(native["builds"]) != set(STAGES):
        raise ValueError("Changed design inputs or missing native measurements. Repeat the setup build.")
    frames = OUTPUT / "Design"
    frames.mkdir(exist_ok=True)
    observed = {}
    for stage, prefix in STAGES.items():
        for key, data, view in captures(ROOT / ".build", stage, prefix):
            expected = plan["views"][key]
            for prop in ("size", "metrics"):
                if view[prop] != expected[prop]:
                    raise ValueError(f"{key}: expected {expected[prop]}, observed {view[prop]}")
            if digest(data) != expected["rgb_sha256"]:
                raise ValueError(f"{key}: pixels changed, review the capture and host fonts before release")
            (frames / f"{key}.rgb").write_bytes(data)
            observed[key] = view
    if set(observed) != set(plan["views"]):
        raise ValueError("Incomplete render coverage")
    report.write_text(json.dumps({"version": 1, "inputs": inputs, "views": observed}, indent=2),
                      encoding="utf-8")
    print(f"PASS {len(observed)} reference regions across both native builds at 96 DPI")


if __name__ == "__main__":
    main()
