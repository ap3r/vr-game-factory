#!/usr/bin/env python3
"""
Inspect the exact local-space bounding box (min, max, size on X/Y/Z) of any .glb file.
Always run this BEFORE guessing equip rotations in Unity so weapons, wands, bows,
and hats align accurately in VR hands!

Usage:
    python3 scripts/inspect_glb_bounds.py unity-vr-game/Assets/Models/Tools/my_wand.glb
"""
import json
import struct
import sys


def inspect_glb(path: str):
    with open(path, "rb") as f:
        magic, version, length = struct.unpack("<4sII", f.read(12))
        if magic != b"glTF":
            raise SystemExit(f"Not a valid GLB file: {path}")
        chunk_len, chunk_type = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(chunk_len).decode("utf-8"))

    mins = [float("inf")] * 3
    maxs = [float("-inf")] * 3
    for acc in gltf.get("accessors", []):
        if acc.get("type") == "VEC3" and "min" in acc and "max" in acc:
            for i in range(3):
                mins[i] = min(mins[i], acc["min"][i])
                maxs[i] = max(maxs[i], acc["max"][i])

    if mins[0] == float("inf"):
        print(f"{path}: no VEC3 bounds found")
        return

    size = [maxs[i] - mins[i] for i in range(3)]
    print(f"GLB: {path}")
    print(f"  X: min={mins[0]:+.3f}  max={maxs[0]:+.3f}  size={size[0]:.3f}m")
    print(f"  Y: min={mins[1]:+.3f}  max={maxs[1]:+.3f}  size={size[1]:.3f}m")
    print(f"  Z: min={mins[2]:+.3f}  max={maxs[2]:+.3f}  size={size[2]:.3f}m")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("Usage: python3 scripts/inspect_glb_bounds.py <path/to/model.glb> [...]")
        sys.exit(1)
    for p in sys.argv[1:]:
        inspect_glb(p)
