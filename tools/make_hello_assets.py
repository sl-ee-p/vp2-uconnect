#!/usr/bin/env python3
"""Generate the PLUG_HelloApp descriptor and icons (own data only; no firmware content).

Usage: python3 -I make_hello_assets.py OUT_DIR
       python3 -I make_hello_assets.py --selftest DIR_WITH_FACTORY_PLUG_BIN_FILES

The descriptor is a protobuf list of {1: key varint (omitted when 0), 2: utf-8 value} messages, byte-compatible with the
descriptors in the 12.00.24.01 UConnectApp.CAB (the selftest rebuilds those from their decoded fields and compares bytes).
"""
import os, struct, sys, zlib

PLUGIN_ID = '990100'          # not used by any 12.x plugin, constant, catalogue entry, or host code (see docs/11)
CLASS_NAME = 'HelloApp.HelloPlugin'

FIELDS = [
    (0, 'Hello'), (1, PLUGIN_ID), (2, 'False'),
    (3, '\\\\ICONS\\\\Hello_Disabled.png'), (4, '\\\\ICONS\\\\Hello.png'),
    (6, 'APP'), (7, CLASS_NAME), (8, 'F'),
    (9, '255'), (10, '140'), (11, '0'),
    (12, '\\\\ICONS\\\\Hello_MainImageDisabled.png'),
    (101, 'Hello'), (102, 'Hello'),
]

def varint(v):
    out = bytearray()
    while True:
        b = v & 0x7f; v >>= 7
        out.append(b | (0x80 if v else 0))
        if not v: return bytes(out)

def encode(fields):
    out = bytearray()
    for key, val in fields:
        payload = bytearray()
        if key != 0:                      # protobuf default omitted, as in the factory descriptors
            payload += b'\x08' + varint(key)
        v = val.encode('utf-8')
        payload += b'\x12' + varint(len(v)) + v
        out += b'\x0a' + varint(len(payload)) + payload
    return bytes(out)

def decode(b):
    i = 0; out = []
    def rv(i):
        v = s = 0
        while True:
            c = b[i]; i += 1; v |= (c & 0x7f) << s; s += 7
            if not c & 0x80: return v, i
    while i < len(b):
        t, i = rv(i); assert t == 0x0a
        n, i = rv(i); m = b[i:i+n]; i += n; j = 0; k = 0; val = None
        while j < len(m):
            tag = m[j]; j += 1
            if tag == 0x08:
                k = 0
                v = s = 0
                while True:
                    c = m[j]; j += 1; v |= (c & 0x7f) << s; s += 7
                    if not c & 0x80: break
                k = v
            elif tag == 0x12:
                l = m[j]; j += 1
                val = m[j:j+l].decode('utf-8'); j += l
        out.append((k, val))
    return out

def png(w, h, painter):
    rows = bytearray()
    for y in range(h):
        rows.append(0)
        for x in range(w):
            rows += bytes(painter(x, y))
    def chunk(t, d):
        c = struct.pack('>I', len(d)) + t + d
        return c + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) +
            chunk(b'IDAT', zlib.compress(bytes(rows), 9)) + chunk(b'IEND', b''))

def icon(size, disabled):
    fg = (255, 255, 255, 255) if not disabled else (170, 170, 170, 255)
    bg = (255, 140, 0, 255) if not disabled else (105, 105, 105, 255)
    r = size * 0.18
    def inside(x, y):
        cx = min(max(x, r), size - 1 - r); cy = min(max(y, r), size - 1 - r)
        return (x - cx) ** 2 + (y - cy) ** 2 <= r * r
    def painter(x, y):
        if not inside(x, y): return (0, 0, 0, 0)
        u, v = x / size, y / size
        bar = (0.28 <= u <= 0.38 or 0.62 <= u <= 0.72) and 0.25 <= v <= 0.75      # letter H
        mid = 0.28 <= u <= 0.72 and 0.46 <= v <= 0.54
        return fg if (bar or mid) else bg
    return png(size, size, painter)

def main():
    if sys.argv[1] == '--selftest':
        ok = bad = 0
        for f in sorted(os.listdir(sys.argv[2])):
            if not (f.startswith('PLUG_') and f.endswith('.bin')): continue
            raw = open(os.path.join(sys.argv[2], f), 'rb').read()
            try:
                again = encode(decode(raw))
            except Exception as e:
                print(f, 'DECODE-ERROR', e); bad += 1; continue
            print(f, 'byte-identical' if again == raw else 'DIFFERS', len(raw)); ok += again == raw; bad += again != raw
        print('identical', ok, 'different', bad); return
    out = sys.argv[1]
    d = os.path.join(out, 'PLUG_HelloApp'); os.makedirs(os.path.join(d, 'ICONS'), exist_ok=True)
    open(os.path.join(d, 'PLUG_HelloApp.bin'), 'wb').write(encode(FIELDS))
    open(os.path.join(d, 'ICONS', 'Hello.png'), 'wb').write(icon(50, False))
    open(os.path.join(d, 'ICONS', 'Hello_Disabled.png'), 'wb').write(icon(50, True))
    open(os.path.join(d, 'ICONS', 'Hello_MainImageDisabled.png'), 'wb').write(icon(101, True))
    print('wrote', d)

if __name__ == '__main__':
    main()
