"""Optional offline profile rebuild from the installed Dota folder. Requires Python 3.10+, Pillow and numpy."""
import argparse, base64, io, json, struct, zlib
from pathlib import Path
from PIL import Image
import numpy as np


def selected_vpk_files(directory, wanted):
    data = (directory / "pak01_dir.vpk").read_bytes()
    magic, version, tree_size = struct.unpack_from("<III", data)
    assert magic == 0x55aa1234 and version == 2
    pos = 28

    def next_string():
        nonlocal pos
        end = data.index(b"\0", pos)
        value = data[pos:end].decode("utf-8")
        pos = end + 1
        return value

    while ext := next_string():
        while folder := next_string():
            while name := next_string():
                crc, pre, arc, off, size, terminator = struct.unpack_from("<IHHIIH", data, pos)
                assert terminator == 65535
                pos += 18 + pre
                name = f"{folder}/{name}.{ext}"
                if name not in wanted:
                    continue
                with (directory / f"pak01_{arc:03d}.vpk").open("rb") as archive:
                    archive.seek(off)
                    raw = data[pos-pre:pos] + archive.read(size)
                assert zlib.crc32(raw) == crc
                yield name, raw
    assert pos == 28 + tree_size


def decode(raw):
    resource_tail, version, _, block_dir, count = struct.unpack_from("<IHHII", raw)
    assert version == 12
    for i in range(count):
        entry = 8 + block_dir + i * 12
        kind, relative, _ = struct.unpack_from("<4sII", raw, entry)
        if kind != b"DATA":
            continue
        start = entry + 4 + relative
        texture_version, _, *fields = struct.unpack_from("<HH4f3HBBI2I", raw, start)
        width, height, depth, fmt, mips = fields[4:9]
        assert texture_version == 1 and depth == 1 and mips == 1, fields
        payload = raw[resource_tail:]
        if fmt in (15, 16, 17, 18, 29, 30):
            with Image.open(io.BytesIO(payload)) as encoded:
                assert encoded.size == (width, height)
                return encoded.convert("RGBA")
        if fmt in (4, 28):
            assert len(payload) == width * height * 4
            return Image.frombytes("RGBA", (width, height), payload, "raw",
                                   "BGRA" if fmt == 28 else "RGBA")
        bcn = {1: (1, "DXT1", 8), 2: (3, "DXT5", 16), 20: (7, "BC7", 16)}
        rule = bcn[fmt]
        assert len(payload) == ((width + 3)//4) * ((height + 3)//4) * rule[2], fields
        bitmap = Image.frombytes("RGBA", (width,height), payload, "bcn", rule[:2])
        if b"YCoCg" not in raw[:resource_tail]:
            return bitmap
        # Color transforms are recorded by the texture compiler in RED2.
        # In scaled YCoCg-DXT5 alpha stores luma, blue stores chroma scale.
        co, cg, encoded_scale, luma = np.asarray(bitmap, dtype=np.float32).transpose(2, 0, 1)
        assert set(np.unique(encoded_scale)) <= {0, 8, 24}
        scale = 1 + encoded_scale / 8
        co = (co - 128) / scale
        cg = (cg - 128) / scale
        rgb = np.stack((luma + co - cg, luma + cg, luma - co - cg), axis=-1)
        return Image.fromarray(np.rint(rgb).clip(0, 255).astype(np.uint8)).convert("RGBA")
    raise ValueError("Missing texture DATA block")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dota", type=Path, help="Local game/dota folder with pak01_dir.vpk")
    args = parser.parse_args()
    base = Path(__file__).resolve().parents[1]
    db = json.loads((base / "Catalog.json").read_text(encoding="utf-8-sig"))
    heroes = {h["id"] for h in db["heroes"]}

    class Portraits:
        def __contains__(self, path):
            if not (path.startswith("panorama/images/heroes/npc_dota_hero_") and path.endswith("_png.vtex_c")):
                return False
            stem = path.split("npc_dota_hero_")[1][:-len("_png.vtex_c")]
            return any(stem == h or stem.startswith((h + "_alt", h + "_persona", h + "_carnival")) for h in heroes)

    result = []
    for path, raw in selected_vpk_files(args.dota, Portraits()):
        name = path.split("npc_dota_hero_")[1][:-len("_png.vtex_c")]
        hero = max((h for h in heroes if name == h or name.startswith(h + "_")), key=len)
        rgb = decode(raw).convert("RGB")
        # Match the 12 x 5 interior samples in PartyMatcher, skipping HUD edges, HP and hearts.
        data = rgb.resize((14, 8), Image.Resampling.BOX).crop((1, 1, 13, 6)).tobytes()
        result.append((hero, name, base64.b64encode(data).decode("ascii")))
    assert {h for h, n, _ in result if h == n} == heroes
    lines = ["# hero  appearance  12x5 RGB samples"] + [" ".join(row) for row in sorted(result)]
    (base / "PartyLooks.txt").write_text(chr(10).join(lines) + chr(10), encoding="ascii", newline=chr(10))
    print(len(result), "profiles for", len(heroes), "heroes")


if __name__ == "__main__":
    main()
