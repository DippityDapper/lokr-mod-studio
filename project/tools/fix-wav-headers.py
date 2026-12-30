#!/usr/bin/env python3
"""Fills in the RIFF and data chunk sizes the asset extraction left at 0 in every WAV under ExportedProject/Assets.

Unity's audio importer (FMOD's FSBTool) rejects such files as "format of the source file is invalid", so they
never become AudioClips and can't go into the Linux sound bundle. Only canonical 44-byte PCM headers
(fmt chunk of 16 bytes, data chunk right after it) with both sizes at 0 are changed; the audio data is untouched.
Usage: tools/fix-wav-headers.py [--check]   (--check only reports; exit code 1 when any file needs fixing)
"""
import os
import struct
import sys

root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ExportedProject", "Assets")
check = "--check" in sys.argv
broken, fixed, skipped = 0, 0, []
for folder, _, files in os.walk(root):
    for name in files:
        if not name.lower().endswith(".wav"):
            continue
        path = os.path.join(folder, name)
        with open(path, "r+b") as f:
            header = f.read(44)
            length = os.fstat(f.fileno()).st_size
            riff, size, wave, fmt, fmt_size = struct.unpack("<4sI4s4sI", header[:20])
            data, data_size = struct.unpack("<4sI", header[36:44])
            if (riff, wave, fmt, fmt_size, data) != (b"RIFF", b"WAVE", b"fmt ", 16, b"data"):
                skipped.append(path)
                continue
            if size != 0 or data_size != 0:
                continue
            broken += 1
            if not check:
                f.seek(4)
                f.write(struct.pack("<I", length - 8))
                f.seek(40)
                f.write(struct.pack("<I", length - 44))
                fixed += 1
print("WAV headers: %d broken, %d fixed, %d not canonical (left alone)" % (broken, fixed, len(skipped)))
for path in skipped:
    print("  not canonical: " + os.path.relpath(path, root))
sys.exit(1 if check and broken else 0)
