"""Marks every material in a .glb two-sided: the home-made heroes had mirrored wings wound inside out."""
import json, struct, sys

for path in sys.argv[1:]:
    data = open(path, "rb").read()
    length = struct.unpack("<I", data[12:16])[0]
    doc = json.loads(data[20:20 + length])
    for material in doc.get("materials", []):
        material["doubleSided"] = True
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    rest = data[20 + length:]
    out = data[:8] + struct.pack("<I", 20 + len(text) + len(rest)) + struct.pack("<I", len(text)) + b"JSON" + text + rest
    open(path, "wb").write(out)
    print(path, len(doc.get("materials", [])))
