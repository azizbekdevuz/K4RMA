"""Prepare opaque opening illustrations and lossless streaming music for the Unity Web player."""
import json
from pathlib import Path
import subprocess
import sys

from PIL import Image


def prepare(settings):
    screens = Path(settings["screens"])
    music = Path(settings["music"])
    screens.mkdir(parents=True, exist_ok=True)
    music.mkdir(parents=True, exist_ok=True)
    for source in map(Path, settings["images"]):
        with Image.open(source) as image:
            rgba = image.convert("RGBA")
            if rgba.getchannel("A").getextrema() != (255, 255):
                raise ValueError(f"The opening JPEG requires an opaque illustration: {source}")
            rgba.convert("RGB").save(screens / (source.stem + ".bytes"), "JPEG",
                                     quality=95, subsampling=0, optimize=True)
    for name in ("title", "arena"):
        subprocess.run(["ffmpeg", "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
                        "-i", settings[name], "-map", "0:a:0", "-c:a", "flac",
                        str(music / (name + ".flac"))], check=True)


if __name__ == "__main__":
    prepare(json.load(sys.stdin))
