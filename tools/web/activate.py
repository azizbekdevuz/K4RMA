#!/usr/bin/env python3
"""Activate a packaged site on trainium.shop using the provisioned Nginx config."""
import argparse
import filecmp
import fcntl
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import subprocess
import tarfile
import tempfile

from package import content_id, require_encounters, require_opening_media

ROOT = Path("/var/www/k4rma")
INCOMING = Path("/home/ubuntu/k4rma-incoming")
SITE_NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]{0,63}")
GAME_ID = re.compile(r"[0-9a-f]{16}")


def check_installed(path, recursive=False):
    info = path.lstat()
    if info.st_uid != 0 or info.st_mode & 0o022 or not (stat.S_ISDIR(info.st_mode) or stat.S_ISREG(info.st_mode)):
        raise ValueError(f"Unsafe ownership, permissions or type: {path}")
    if recursive and stat.S_ISDIR(info.st_mode):
        for child in path.iterdir():
            check_installed(child, recursive=True)


def stage_upload(source, stage):
    # Only the publishing account opens incoming files. Build and site directories
    # in the staging area are created by this process with fresh ownership.
    command = ["runuser", "-u", "ubuntu", "--", "tar", "-C", str(source), "-cf", "-", "site", "game-builds"]
    size_limit = min(4 * 1024**3, shutil.disk_usage(stage).free - 2 * 1024**3)
    if size_limit <= 0:
        raise ValueError("Insufficient staging space")
    staged_bytes = 0
    with subprocess.Popen(command, stdout=subprocess.PIPE) as producer:
        try:
            with tarfile.open(fileobj=producer.stdout, mode="r|") as archive:
                for count, member in enumerate(archive, 1):
                    staged_bytes += member.size
                    if count > 10000 or member.size < 0 or staged_bytes > size_limit:
                        raise ValueError("Upload exceeds staging capacity")
                    name = PurePosixPath(member.name)
                    if not name.parts or name.parts[0] not in ("site", "game-builds") or ".." in name.parts:
                        raise ValueError(f"Invalid upload path {name}")
                    destination = stage.joinpath(*name.parts)
                    if member.isdir():
                        destination.mkdir(exist_ok=True)
                    elif member.isreg():
                        with archive.extractfile(member) as src, destination.open("xb") as dst:
                            shutil.copyfileobj(src, dst)
                    else:
                        raise ValueError(f"Expected a regular file or directory at {name}")
        finally:
            producer.stdout.close()
        if producer.wait() != 0:
            raise ValueError("Could not read the complete upload")


def payload_entries(site, builds, installed=False):
    config = json.loads((site / "play/build.json").read_text(encoding="utf-8"))
    files = []
    game = None
    for key in ("loaderUrl", "dataUrl", "frameworkUrl", "codeUrl"):
        parts = PurePosixPath(config[key]).parts
        if len(parts) != 4 or parts[:2] != ("..", "game-builds") or not GAME_ID.fullmatch(parts[2]):
            raise ValueError(f"Invalid {key} in build.json")
        if game is not None and parts[2] != game:
            raise ValueError("Manifest references different releases")
        game = parts[2]
        files.append(("Build/" + parts[3], builds / game / parts[3]))
    payload = builds / game
    if installed:
        check_installed(payload, recursive=True)
    streaming = payload / "StreamingAssets"
    require_encounters(streaming)
    if not installed and config.get("streamedMusic") is not True:
        raise ValueError("New uploads must declare streamed opening media")
    if config.get("streamedMusic"):
        require_opening_media(streaming)
    expected = {path.name for _, path in files}
    if streaming.exists():
        if config.get("streamingAssetsUrl") != f"../game-builds/{game}/StreamingAssets":
            raise ValueError("Invalid StreamingAssets location")
        expected.add("StreamingAssets")
        files.extend((p.relative_to(payload).as_posix(), p) for p in sorted(streaming.rglob("*")) if p.is_file())
    if {p.name for p in payload.iterdir()} != expected or any(not p.is_file() or p.stat().st_size == 0 for _, p in files):
        raise ValueError("Incomplete or unexpected payload files")
    if content_id(files) != game:
        raise ValueError("Payload checksum differs from its release ID")
    return payload


def same_site(first, second):
    def names(root):
        return {f.relative_to(root) for f in root.rglob("*") if f.is_file()}
    paths = names(first)
    return paths == names(second) and all(filecmp.cmp(first / p, second / p, shallow=False) for p in paths)


def switch(site, scratch):
    web_manifest = site / "play/build.json"
    current = ROOT / "current"
    link = current.lstat()
    if not stat.S_ISLNK(link.st_mode) or link.st_uid != 0:
        raise ValueError("The active release pointer must be a root-owned symlink")
    previous = current.resolve(strict=True)
    if previous.parent != ROOT / "sites" or not SITE_NAME.fullmatch(previous.name):
        raise ValueError("The active release is outside the versioned sites directory")
    check_installed(previous, recursive=True)
    payload_entries(previous, ROOT / "game-builds", installed=True)
    new_link = scratch / "current"
    new_link.symlink_to(site, target_is_directory=True)
    os.replace(new_link, ROOT / "current")
    try:
        manifest = subprocess.check_output(["curl", "--fail", "--silent", "--show-error", "--max-time", "20",
            "--resolve", "trainium.shop:443:127.0.0.1", "https://trainium.shop/k4rma/play/build.json"])
        if json.loads(manifest) != json.loads(web_manifest.read_bytes()):
            raise ValueError("The hosted manifest differs from the staged manifest")
    except BaseException:
        new_link.symlink_to(previous, target_is_directory=True)
        os.replace(new_link, ROOT / "current")
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("release", help="Versioned site directory name")
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--upload", metavar="NAME", help="Directory under /home/ubuntu/k4rma-incoming")
    group.add_argument("--rollback", action="store_true", help="Activate an existing release")
    args = parser.parse_args()
    if not SITE_NAME.fullmatch(args.release) or args.upload and not SITE_NAME.fullmatch(args.upload):
        parser.error("Invalid release or upload name")
    os.umask(0o022)
    site = ROOT / "sites" / args.release
    builds = ROOT / "game-builds"
    for directory in (ROOT, site.parent, builds):
        check_installed(directory)
    with (ROOT / ".activate.lock").open("a") as lock, tempfile.TemporaryDirectory(dir=ROOT) as temp:
        fcntl.flock(lock, fcntl.LOCK_EX)
        scratch = Path(temp)
        if args.upload:
            stage_upload(INCOMING / args.upload, scratch)
            staged_site = scratch / "site"
            payload = payload_entries(staged_site, scratch / "game-builds")
            if {p.name for p in (scratch / "game-builds").iterdir()} != {payload.name}:
                raise ValueError("Expected one game payload")
            if not (staged_site / "index.html").is_file() or not (staged_site / "play/index.html").is_file():
                raise ValueError("Missing site entry point")
            if site.exists():
                check_installed(site, recursive=True)
                if not same_site(staged_site, site):
                    raise ValueError("The site version is already in use with different contents")
            if (builds / payload.name).exists():
                check_installed(builds / payload.name, recursive=True)
                payload_entries(staged_site, builds)
            else:
                payload.rename(builds / payload.name)
            if not site.exists():
                staged_site.rename(site)
        else:
            check_installed(site, recursive=True)
            payload_entries(site, builds, installed=True)
        switch(site, scratch)
    print(f"Active site: {site.name}")


if __name__ == "__main__":
    main()
