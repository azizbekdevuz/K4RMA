"""Prepare opaque opening illustrations and lossless streaming music for the Unity Web player."""
import json
from pathlib import Path
import subprocess
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from PIL import Image, PngImagePlugin


def prepare_atlas(mask):
    with Image.open(mask["source"]) as original:
        source = original.convert("RGBA")
        atlas = Image.new("RGBA", source.size)
        for region in mask["regions"]:
            x, y, w, h = (region[key] for key in ("x", "y", "width", "height"))
            # Unity measures sprite rectangles from the bottom left. Keep four
            # neighboring texels for sampling at the edge of every retained sprite.
            top = source.height - y - h
            box = (max(0, x - 4), max(0, top - 4), min(source.width, x + w + 4),
                   min(source.height, top + h + 4))
            atlas.paste(source.crop(box), box[:2])
        metadata = PngImagePlugin.PngInfo()
        with Path(mask["source"]).open("rb") as png:
            png.read(8)
            while header := png.read(8):
                length, kind = int.from_bytes(header[:4], "big"), header[4:]
                if kind in (b"gAMA", b"cHRM", b"sRGB"):
                    metadata.add(kind, png.read(length))
                else:
                    png.seek(length, 1)
                png.seek(4, 1)
                if kind == b"IDAT":
                    break
        atlas.save(mask["destination"], icc_profile=original.info.get("icc_profile"), pnginfo=metadata)


def prepare_font(source, destination):
    # Rebinding displays Unity key names. All non-Hangul characters remain, plus
    # every Hangul syllable present in the game's source and serialized data.
    with TTFont(source, recalcTimestamp=False) as font:
        keep = {code for code in font.getBestCmap() if not 0xac00 <= code <= 0xd7a3}
        for path in Path("Assets").rglob("*"):
            if path.suffix in (".cs", ".asset", ".unity", ".prefab", ".json", ".txt"):
                keep.update(ord(char) for char in path.read_text(encoding="utf-8-sig", errors="replace")
                            if 0xac00 <= ord(char) <= 0xd7a3)
        options = subset.Options()
        options.layout_features = ["*"]
        options.name_IDs = ["*"]
        options.name_languages = ["*"]
        sub = subset.Subsetter(options=options)
        sub.populate(unicodes=keep)
        sub.subset(font)
        font.save(destination)


def prepare(settings):
    screens = Path(settings["screens"])
    music = Path(settings["music"])
    screens.mkdir(parents=True, exist_ok=True)
    music.mkdir(parents=True, exist_ok=True)
    for mask in settings["atlases"]:
        prepare_atlas(mask)
    prepare_font(settings["fontSource"], settings["fontOutput"])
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
