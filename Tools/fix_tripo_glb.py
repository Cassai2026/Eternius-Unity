"""Tripo exports some static GLBs with a three-part TANGENT, which glTF does not allow, so
Unity refuses the whole file. Dropping the attribute lets Unity work tangents out itself.
usage: python fix_tripo_glb.py file.glb [...]"""
import json, struct, sys

for path in sys.argv[1:]:
    data = open(path, 'rb').read()
    length = struct.unpack('<I', data[12:16])[0]
    doc = json.loads(data[20:20 + length])
    dropped = 0
    for mesh in doc.get('meshes', []):
        for prim in mesh['primitives']:
            index = prim['attributes'].get('TANGENT')
            if index is not None and doc['accessors'][index]['type'] != 'VEC4':
                del prim['attributes']['TANGENT']
                dropped += 1
    if not dropped:
        continue
    text = json.dumps(doc, separators=(',', ':')).encode()
    text += b' ' * (-len(text) % 4)
    rest = data[20 + length:]
    out = struct.pack('<4sII', b'glTF', 2, 20 + len(text) + len(rest))
    out += struct.pack('<I4s', len(text), b'JSON') + text + rest
    open(path, 'wb').write(out)
    print('fixed', path)
