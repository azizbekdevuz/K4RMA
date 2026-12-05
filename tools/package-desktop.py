"""Archive the public or presentation Mono player produced by KarmaDesktopBuild."""
import argparse
import json
import os
from pathlib import Path
import plistlib
import re
import stat
import shutil
import struct
import subprocess
import tempfile
import zipfile


def mac_architectures(binary):
    with binary.open("rb") as file:
        magic, count = struct.unpack(">II", file.read(8))
        if magic not in (0xCAFEBABE, 0xCAFEBABF) or not 0 < count <= 16:
            raise ValueError(f"Expected a universal Mach-O executable in {binary}")
        width = 20 if magic == 0xCAFEBABE else 32
        return {struct.unpack_from(">I", file.read(width))[0] for _ in range(count)}


def verify_build(platform, variant, source, project):
    windows = platform == "windows"
    manifest = source / ("K4RMA.provenance.json" if windows else "unity-build.provenance.json")
    report = json.loads(manifest.read_text(encoding="utf-8"))
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=project, text=True).strip()
    vcs = report["source"]
    if vcs["revision"] != revision or vcs["dirty"] is not False:
        raise ValueError("The player must be built from a clean checkout of the current release commit")
    method = "KarmaPrototype.EditorTools.KarmaDesktopBuild." + variant.capitalize()
    target = "StandaloneWindows64" if windows else "StandaloneOSX"
    output = source / "K4RMA.exe" if windows else source
    build = report["build"]
    if (report["outcome"] != "success" or report["exitCode"] != 0
            or build["target"] != target or build["executeMethod"] != method
            or (project / build["outputPath"]).resolve() != output):
        raise ValueError("Unity provenance differs from the requested output, platform or edition")
    return revision


def package(platform, variant, source, destination):
    source = source.resolve(strict=True)
    destination = destination.resolve()
    if destination.is_relative_to(source):
        raise ValueError("Choose a destination outside the input player")
    project = Path(__file__).resolve().parents[1]
    revision = verify_build(platform, variant, source, project)
    if platform == "macos":
        with (source / "Contents/Info.plist").open("rb") as file:
            info = plistlib.load(file)
        main = source / "Contents/MacOS" / info["CFBundleExecutable"]
        if not {0x01000007, 0x0100000C} <= mac_architectures(main):
            raise ValueError("The Mac player must include Intel x86-64 and Apple silicon arm64")
        if source.suffix != ".app":
            raise ValueError("Select the .app bundle")
    else:
        main = source / "K4RMA.exe"
        with main.open("rb") as file:
            if file.read(2) != b"MZ":
                raise ValueError("Expected a Windows player")
            file.seek(0x3C)
            file.seek(struct.unpack("<I", file.read(4))[0])
            if file.read(6) != b"PE\0\0\x64\x86":
                raise ValueError("Expected an x86-64 Windows executable")
    managed = [path for path in source.rglob("Assembly-CSharp.dll") if "Managed" in path.parts]
    if len(managed) != 1:
        raise ValueError("Expected one runtime gameplay assembly")
    assembly = managed[0].read_bytes()
    if (b"DefeatForPresentation" in assembly) != (variant == "presentation"):
        raise ValueError("The requested variant differs from the compiled gameplay assembly")
    if any(marker in assembly for marker in (b"KarmaReleaseCapture", b"ToggleTestInvincibility")):
        raise ValueError("The player includes a retired development command or footage recorder")

    settings = subprocess.check_output(
        ["git", "show", revision + ":ProjectSettings/ProjectSettings.asset"], cwd=project, text=True, encoding="utf-8"
    )
    version = re.search(r"^  bundleVersion: (\d+\.\d+\.\d+)$", settings, re.M).group(1)
    label = "Windows-x64" if platform == "windows" else "macOS"
    prefix = "Presentation-" if variant == "presentation" else ""
    destination.mkdir(parents=True, exist_ok=True)
    archive = destination / f"K4RMA-{version}-{prefix}{label}.zip"
    if archive.exists():
        raise FileExistsError(f"Choose a fresh output directory: {archive}")
    root = source.name if platform == "macos" else "K4RMA"
    with tempfile.NamedTemporaryFile(dir=destination, prefix=archive.stem + "-", suffix=".partial", delete=False) as stage:
        temporary = Path(stage.name)
    try:
        with zipfile.ZipFile(temporary, "w", zipfile.ZIP_DEFLATED, compresslevel=4) as output:
            for directory, folders, files in os.walk(source):
                folders[:] = sorted(f for f in folders if "ButDontShipItWithYourGame" not in f)
                symlinks = [f for f in folders if (Path(directory) / f).is_symlink()]
                folders[:] = [f for f in folders if f not in symlinks]
                for filename in sorted(files + symlinks):
                    file = Path(directory) / filename
                    if filename.endswith(".provenance.json") or filename == ".DS_Store":
                        continue
                    name = root + "/" + file.relative_to(source).as_posix()
                    if file.is_symlink():
                        link = os.readlink(file)
                        if Path(link).is_absolute() or not file.resolve().is_relative_to(source):
                            raise ValueError(f"External bundle link: {name}")
                        entry = zipfile.ZipInfo(name)
                        entry.create_system = 3
                        entry.external_attr = (stat.S_IFLNK | 0o777) << 16
                        output.writestr(entry, link.replace(os.sep, "/"))
                    elif platform == "macos":
                        entry = zipfile.ZipInfo.from_file(file, name)
                        with file.open("rb") as data:
                            magic = data.read(4)
                            data.seek(0)
                            mode = 0o755 if file == main or magic in (
                                b"\xca\xfe\xba\xbe", b"\xca\xfe\xba\xbf", b"\xcf\xfa\xed\xfe", b"\xfe\xed\xfa\xcf"
                            ) or magic.startswith(b"#!") else 0o644
                            entry.create_system = 3
                            entry.external_attr = (stat.S_IFREG | mode) << 16
                            entry.compress_type = zipfile.ZIP_DEFLATED
                            with output.open(entry, "w") as target:
                                shutil.copyfileobj(data, target, 1024 * 1024)
                    else:
                        output.write(file, name)
        with zipfile.ZipFile(temporary) as result:
            bad = result.testzip()
            if bad:
                raise ValueError(f"Failed CRC validation: {bad}")
        os.link(temporary, archive)  # Atomic publication fails if another run already published.
    finally:
        temporary.unlink(missing_ok=True)
    print(archive, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("platform", choices=("windows", "macos"))
    parser.add_argument("variant", choices=("public", "presentation"))
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    package(args.platform, args.variant, args.source, args.destination)
