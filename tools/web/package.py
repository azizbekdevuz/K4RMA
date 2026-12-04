"""Package the site and a completed Unity Web build for static hosting."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil

ROOT = Path(__file__).resolve().parents[2]


def read_unity_config(build):
    template = (build / "index.html").read_text(encoding="utf-8")
    files = {}
    for name in ("dataUrl", "frameworkUrl", "codeUrl"):
        match = re.search(rf'{name}:\s*buildUrl\s*\+\s*"/([^"/]+)"', template)
        if not match:
            raise ValueError(f"The generated Unity HTML is missing {name}")
        files[name] = build / "Build" / match.group(1)
    loaders = list((build / "Build").glob("*.loader.js"))
    if len(loaders) != 1:
        raise ValueError("Expected one Unity Web loader")
    return {"loaderUrl": loaders[0], **files}


def require_encounters(streaming):
    for name in ("arena", "wave", "rise", "ward"):
        bundle = streaming / "encounters" / (name + ".bundle")
        if not bundle.is_file() or bundle.stat().st_size == 0:
            raise ValueError(f"Missing encounter bundle: {name}")


def require_opening_media(streaming):
    training = streaming / "encounters/training.bundle"
    if not training.is_file() or training.stat().st_size == 0:
        raise ValueError("Missing later training artwork")
    for name in ("title", "arena"):
        path = streaming / "music" / (name + ".flac")
        with path.open("rb") as media:
            if media.read(4) != b"fLaC" or path.stat().st_size <= 42:
                raise ValueError(f"Invalid streaming music: {name}")


def content_id(entries):
    digest = hashlib.sha256()
    for name, path in entries:
        digest.update(name.encode("utf-8") + b"\0")
        digest.update(path.stat().st_size.to_bytes(8, "big"))
        with path.open("rb") as asset:
            while chunk := asset.read(1024 * 1024):
                digest.update(chunk)
    return digest.hexdigest()[:16]


def package(build, destination):
    if destination.exists():
        raise FileExistsError(f"Choose a fresh destination: {destination}")
    files = read_unity_config(build)
    streaming = build / "StreamingAssets"
    require_encounters(streaming)
    require_opening_media(streaming)
    streamed_files = sorted((path for path in streaming.rglob("*") if path.is_file()), key=lambda path: path.as_posix())
    release = content_id((p.relative_to(build).as_posix(), p) for p in [*files.values(), *streamed_files])
    site = destination / "site"
    payload = destination / "game-builds" / release
    shutil.copytree(ROOT / "website", site)
    payload.mkdir(parents=True)
    config = {key: f"../game-builds/{release}/{path.name}" for key, path in files.items()}
    for path in files.values():
        shutil.copy2(path, payload / path.name)
    if streamed_files:
        shutil.copytree(streaming, payload / "StreamingAssets")
        config["streamingAssetsUrl"] = f"../game-builds/{release}/StreamingAssets"
        config["streamedMusic"] = True
        config["directPause"] = (streaming / "encounters").is_dir()
    startup_bytes = sum(p.stat().st_size for p in files.values())
    config.update(companyName="K4RMA", productName="K4RMA", productVersion=release,
                  sizeMB=round(startup_bytes / 1_000_000),
                  totalMB=round((startup_bytes + sum(p.stat().st_size for p in streamed_files)) / 1_000_000))
    (site / "play" / "build.json").write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
    print(release)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("unity_build", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    package(args.unity_build, args.destination)
