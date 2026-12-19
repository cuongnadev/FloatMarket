"""Encode captured Unity docs media from Temp/DocsCapture/ into docs/images/.

Outputs:
  - docs/images/main-menu.png       (width 540, proportional height, Lanczos)
  - docs/images/level-select.png    (width 540, proportional height, Lanczos)
  - docs/images/gameplay-level1.png (width 540, proportional height, Lanczos)
  - docs/images/gameplay.gif        (12 FPS, width 360, two-pass ffmpeg palette)
  - docs/images/win-state.gif       (12 FPS, width 360, two-pass ffmpeg palette)
"""

import glob
import os
import shutil
import subprocess
import sys
import tempfile
from PIL import Image


ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
CAPTURE_DIR = os.path.join(ROOT, "Temp", "DocsCapture")
OUT_DIR = os.path.join(ROOT, "docs", "images")

STATIC_FILES = ("main-menu.png", "level-select.png", "gameplay-level1.png")
STATIC_TARGET_WIDTH = 540
GIF_TARGET_WIDTH = 360
GIF_FPS = 12


def require_ffmpeg() -> str:
    ffmpeg_path = shutil.which("ffmpeg")
    if not ffmpeg_path:
        raise RuntimeError("ffmpeg not found on PATH.")
    return ffmpeg_path


def validate_inputs() -> None:
    if not os.path.isdir(CAPTURE_DIR):
        raise FileNotFoundError(f"Capture directory not found: {CAPTURE_DIR}")

    for name in STATIC_FILES:
        src = os.path.join(CAPTURE_DIR, name)
        if not os.path.isfile(src):
            raise FileNotFoundError(f"Missing captured PNG: {src}")

    for sub in ("gameplay", "win"):
        sub_dir = os.path.join(CAPTURE_DIR, sub)
        frames = sorted(glob.glob(os.path.join(sub_dir, "frame_*.png")))
        if not frames:
            raise FileNotFoundError(f"No PNG frames found in: {sub_dir}")


def encode_static_png(filename: str) -> None:
    src = os.path.join(CAPTURE_DIR, filename)
    dst = os.path.join(OUT_DIR, filename)
    with Image.open(src) as img:
        img = img.convert("RGB")
        target_h = round(img.height * (STATIC_TARGET_WIDTH / img.width))
        resized = img.resize((STATIC_TARGET_WIDTH, target_h), Image.Resampling.LANCZOS)
        resized.save(dst, format="PNG", optimize=True)
    size_kb = os.path.getsize(dst) / 1024.0
    print(f"PNG {filename}: {STATIC_TARGET_WIDTH}x{target_h}, {size_kb:.1f} KB")


def encode_gif(ffmpeg_path: str, frames_subdir: str, out_filename: str) -> None:
    frames_dir = os.path.join(CAPTURE_DIR, frames_subdir)
    pattern = os.path.join(frames_dir, "frame_%04d.png")
    dst = os.path.join(OUT_DIR, out_filename)
    vf_base = f"fps={GIF_FPS},scale={GIF_TARGET_WIDTH}:-1:flags=lanczos"

    with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as tmp:
        palette_path = tmp.name

    try:
        cmd_palette = [
            ffmpeg_path,
            "-y",
            "-framerate",
            str(GIF_FPS),
            "-i",
            pattern,
            "-vf",
            f"{vf_base},palettegen=stats_mode=diff",
            palette_path,
        ]
        subprocess.run(cmd_palette, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

        cmd_gif = [
            ffmpeg_path,
            "-y",
            "-framerate",
            str(GIF_FPS),
            "-i",
            pattern,
            "-i",
            palette_path,
            "-lavfi",
            f"{vf_base}[x];[x][1:v]paletteuse=dither=bayer:bayer_scale=3",
            "-loop",
            "0",
            dst,
        ]
        subprocess.run(cmd_gif, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    finally:
        if os.path.exists(palette_path):
            os.remove(palette_path)

    with Image.open(dst) as gif:
        w, h = gif.size
        n_frames = getattr(gif, "n_frames", 1)
    size_mb = os.path.getsize(dst) / (1024.0 * 1024.0)
    print(f"GIF {out_filename}: {w}x{h}, {n_frames} frames, {size_mb:.2f} MB")


def main() -> int:
    ffmpeg_path = require_ffmpeg()
    validate_inputs()
    os.makedirs(OUT_DIR, exist_ok=True)

    for name in STATIC_FILES:
        encode_static_png(name)

    encode_gif(ffmpeg_path, "gameplay", "gameplay.gif")
    encode_gif(ffmpeg_path, "win", "win-state.gif")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        sys.exit(1)
