"""Read-only: enum constants (Constant table) and a minimal IL disassembler for managed assemblies. Python 3 stdlib only.
Never executes anything; it only parses bytes.

  python3 -I il_constants.py enums ASSEMBLY TYPE_NAME...   # numeric value of every member of each named enum (nested or not)
  python3 -I il_constants.py il ASSEMBLY [TYPE[::METHOD]]   # disassemble method bodies (ldc.* literals, resolved call targets)
"""
import struct, sys
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as c

def blob(m, i):
    o = m.blob[0] + i; b = m.d[o]
    if b < 0x80: n, o = b, o + 1
    elif b < 0xC0: n, o = ((b & 0x3F) << 8) | m.d[o + 1], o + 2
    else: n, o = ((b & 0x1F) << 24) | (m.d[o + 1] << 16) | (m.d[o + 2] << 8) | m.d[o + 3], o + 4
    return m.d[o:o + n]

def tname(m, t):
    """Full name of TypeDef (table 2) row t, with enclosing type for nested types."""
    r = m.row(2, t); n = (m.S(r[2]) + '.' + m.S(r[1])).lstrip('.')
    for k in range(m.rows.get(0x29, 0)):  # NestedClass: nested, enclosing
        nc = m.row(0x29, k + 1)
        if nc[0] == t: return tname(m, nc[1]) + '/' + m.S(r[1])
    return n

def field_owner_map(m):
    T = m.rows.get(2, 0); nf = m.rows.get(4, 0); own = {}
    for t in range(1, T + 1):
        s = m.row(2, t)[4]; e = m.row(2, t + 1)[4] if t < T else nf + 1
        for f in range(s, e): own[f] = t
    return own

def enums(path, wanted):
    m, _ = c.info(path); own = field_owner_map(m); out = {}
    for i in range(m.rows.get(0xB, 0)):
        typ, parent, val = m.row(0xB, i + 1)
        if (parent & 3) != 0: continue  # field constants only
        f = parent >> 2; t = own.get(f)
        if not t: continue
        full = tname(m, t)
        if not any(full == w or full.endswith('/' + w) or full.endswith('.' + w) for w in wanted): continue
        b = blob(m, val); sign = typ in (4, 6, 8, 0xA)
        out.setdefault(full, []).append((m.S(m.row(4, f)[1]), int.from_bytes(b, 'little', signed=sign), typ))
    return out

# ---- IL ----
ONE = {0x00: 'nop', 0x01: 'break', 0x14: 'ldnull', 0x15: 'ldc.i4.m1', 0x25: 'dup', 0x26: 'pop', 0x2A: 'ret', 0x7A: 'throw', 0x58: 'add', 0x59: 'sub', 0x5A: 'mul',
       0x5B: 'div', 0x5F: 'and', 0x60: 'or', 0x61: 'xor', 0x62: 'shl', 0x63: 'shr', 0x65: 'neg', 0x66: 'not', 0x67: 'conv.i1', 0x68: 'conv.i2', 0x69: 'conv.i4', 0x6A: 'conv.i8',
       0x6B: 'conv.r4', 0x6C: 'conv.r8', 0x6D: 'conv.u4', 0x6E: 'conv.u8', 0x8E: 'ldlen', 0xDC: 'endfinally', 0xD1: 'conv.u2', 0xD2: 'conv.u1', 0xD3: 'conv.i', 0xE0: 'conv.u',
       0x9A: 'ldelem.ref', 0xA2: 'stelem.ref', 0x4A: 'ldind.i4', 0x54: 'stind.i4', 0x50: 'ldind.ref', 0x51: 'stind.ref'}
for i in range(4): ONE[0x02 + i] = 'ldarg.%d' % i; ONE[0x06 + i] = 'ldloc.%d' % i; ONE[0x0A + i] = 'stloc.%d' % i
for i in range(9): ONE[0x16 + i] = 'ldc.i4.%d' % i
U1 = {0x0E: 'ldarg.s', 0x0F: 'ldarga.s', 0x10: 'starg.s', 0x11: 'ldloc.s', 0x12: 'ldloca.s', 0x13: 'stloc.s'}
BR1 = {0x2B: 'br.s', 0x2C: 'brfalse.s', 0x2D: 'brtrue.s', 0x2E: 'beq.s', 0x2F: 'bge.s', 0x30: 'bgt.s', 0x31: 'ble.s', 0x32: 'blt.s', 0x33: 'bne.un.s', 0xDE: 'leave.s'}
BR4 = {0x38: 'br', 0x39: 'brfalse', 0x3A: 'brtrue', 0x3B: 'beq', 0x3C: 'bge', 0x3D: 'bgt', 0x3E: 'ble', 0x3F: 'blt', 0x40: 'bne.un', 0xDD: 'leave'}
TOK = {0x27: 'jmp', 0x28: 'call', 0x6F: 'callvirt', 0x73: 'newobj', 0x72: 'ldstr', 0x74: 'castclass', 0x75: 'isinst', 0x7B: 'ldfld', 0x7C: 'ldflda', 0x7D: 'stfld',
       0x7E: 'ldsfld', 0x7F: 'ldsflda', 0x80: 'stsfld', 0x8C: 'box', 0x8D: 'newarr', 0xD0: 'ldtoken', 0xA5: 'unbox.any', 0x79: 'unbox'}
TWO = {0x01: 'ceq', 0x02: 'cgt', 0x04: 'clt', 0x06: 'ldftn', 0x07: 'ldvirtftn', 0x15: 'initobj', 0x16: 'constrained.', 0x13: 'volatile.', 0x14: 'tail.'}


# --- completeness additions (full ECMA-335 single-byte set) ---
for _o, _n in {0x46:'ldind.i1',0x47:'ldind.u1',0x48:'ldind.i2',0x49:'ldind.u2',0x4B:'ldind.u4',0x4C:'ldind.i8',0x4D:'ldind.i',0x4E:'ldind.r4',0x4F:'ldind.r8',
               0x52:'stind.i1',0x53:'stind.i2',0x55:'stind.i8',0x56:'stind.r4',0x57:'stind.r8',0x5C:'div.un',0x5D:'rem',0x5E:'rem.un',0x64:'shr.un',0x76:'conv.r.un',
               0x82:'conv.ovf.i1.un',0x83:'conv.ovf.i2.un',0x84:'conv.ovf.i4.un',0x85:'conv.ovf.i8.un',0x86:'conv.ovf.u1.un',0x87:'conv.ovf.u2.un',0x88:'conv.ovf.u4.un',
               0x89:'conv.ovf.u8.un',0x8A:'conv.ovf.i.un',0x8B:'conv.ovf.u.un',0xC3:'ckfinite',0xDF:'stind.i',0xD4:'conv.ovf.i',0xD5:'conv.ovf.u',0xD6:'add.ovf',0xD7:'add.ovf.un',
               0xD8:'mul.ovf',0xD9:'mul.ovf.un',0xDA:'sub.ovf',0xDB:'sub.ovf.un'}.items(): ONE.setdefault(_o, _n)
for _o in range(0x90, 0xA3): ONE.setdefault(_o, 'ldelem/stelem.%02x' % _o)
for _o in range(0xB3, 0xBB): ONE.setdefault(_o, 'conv.ovf.%02x' % _o)
BR1.update({0x34: 'bge.un.s', 0x35: 'bgt.un.s', 0x36: 'ble.un.s', 0x37: 'blt.un.s'})
BR4.update({0x41: 'bge.un', 0x42: 'bgt.un', 0x43: 'ble.un', 0x44: 'blt.un'})
TOK.update({0x70: 'cpobj', 0x71: 'ldobj', 0x81: 'stobj', 0x8F: 'ldelema', 0xA3: 'ldelem', 0xA4: 'stelem', 0xC2: 'refanyval', 0xC6: 'mkrefany'})
TWO.update({0x03: 'cgt.un', 0x05: 'clt.un', 0x0F: 'localloc', 0x11: 'endfilter', 0x17: 'cpblk', 0x18: 'initblk', 0x1A: 'rethrow', 0x1D: 'refanytype', 0x1E: 'readonly.'})
FE_U2 = {0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E}

def tokname(m, tok, us):
    t, i = tok >> 24, tok & 0xFFFFFF
    if t == 0x70:
        o = m.st['#US'][0] + i; b = m.d[o]; o += 1 if b < 0x80 else 2
        n = (b if b < 0x80 else ((b & 0x3F) << 8) | m.d[o - 1]) - 1
        return repr(m.d[o:o + n].decode('utf-16le', 'replace'))
    if t == 0x0A:
        r = m.row(0xA, i); tg, ix = c.coded(r[0], c.MR); cls = '?'
        if tg == 1 and ix: q = m.row(1, ix); cls = (m.S(q[2]) + '.' + m.S(q[1])).lstrip('.')
        elif tg == 2 and ix: cls = tname(m, ix)
        return '%s::%s' % (cls, m.S(r[1]))
    if t == 0x06: return 'def:%s' % m.S(m.row(6, i)[3])
    if t == 0x04: return 'fielddef:%s' % m.S(m.row(4, i)[1])
    if t == 0x01: q = m.row(1, i); return 'typeref:' + (m.S(q[2]) + '.' + m.S(q[1])).lstrip('.')
    if t == 0x02: return 'typedef:' + tname(m, i)
    return '0x%08x' % tok

def disasm(m, rva):
    o = m.r2o(rva); h = m.d[o]
    if h & 3 == 2: size, code = h >> 2, o + 1
    else:
        hdr = (struct.unpack_from('<H', m.d, o)[0] >> 12) * 4; size = struct.unpack_from('<I', m.d, o + 4)[0]; code = o + hdr
    p, end, out = code, code + size, []
    while p < end:
        at = p - code; op = m.d[p]; p += 1
        if op == 0xFE:
            op2 = m.d[p]; p += 1; nm = TWO.get(op2, 'fe%02x' % op2)
            if op2 in (0x06, 0x07, 0x15, 0x16, 0x1C): tok = struct.unpack_from('<I', m.d, p)[0]; p += 4; out.append((at, nm, tokname(m, tok, 0)))
            elif op2 in FE_U2: out.append((at, 'fe_%02x' % op2, struct.unpack_from('<H', m.d, p)[0])); p += 2
            elif op2 == 0x12: out.append((at, 'unaligned.', m.d[p])); p += 1
            else: out.append((at, nm, ''))
        elif op == 0x45:
            n = struct.unpack_from('<I', m.d, p)[0]; p += 4 + 4 * n; out.append((at, 'switch', n))
        elif op in ONE: out.append((at, ONE[op], ''))
        elif op in U1: out.append((at, U1[op], m.d[p])); p += 1
        elif op == 0x1F: out.append((at, 'ldc.i4.s', struct.unpack_from('<b', m.d, p)[0])); p += 1
        elif op == 0x20: out.append((at, 'ldc.i4', struct.unpack_from('<i', m.d, p)[0])); p += 4
        elif op == 0x21: out.append((at, 'ldc.i8', struct.unpack_from('<q', m.d, p)[0])); p += 8
        elif op == 0x22: out.append((at, 'ldc.r4', struct.unpack_from('<f', m.d, p)[0])); p += 4
        elif op == 0x23: out.append((at, 'ldc.r8', struct.unpack_from('<d', m.d, p)[0])); p += 8
        elif op in BR1: out.append((at, BR1[op], 'IL_%04x' % (p + 1 - code + struct.unpack_from('<b', m.d, p)[0]))); p += 1
        elif op in BR4: out.append((at, BR4[op], 'IL_%04x' % (p + 4 - code + struct.unpack_from('<i', m.d, p)[0]))); p += 4
        elif op in TOK: tok = struct.unpack_from('<I', m.d, p)[0]; p += 4; out.append((at, TOK[op], tokname(m, tok, 0)))
        else: out.append((at, 'op_%02x(UNDECODED)' % op, '')); break
    return out

def main(a):
    if a[0] == 'enums':
        r = enums(a[1], a[2:])
        for t in sorted(r):
            print(t)
            for n, v, ty in sorted(r[t], key=lambda x: x[1]): print('   %-34s %d (0x%x)  [elem type 0x%02x]' % (n, v, v & 0xFFFFFFFF, ty))
    elif a[0] == 'il':
        m, _ = c.info(a[1]); flt = a[2] if len(a) > 2 else None; T = m.rows.get(2, 0)
        for t in range(1, T + 1):
            r = m.row(2, t); s = r[5]; e = m.row(2, t + 1)[5] if t < T else m.rows.get(6, 0) + 1
            tn = tname(m, t)
            for k in range(s, e):
                mr = m.row(6, k); full = tn + '::' + m.S(mr[3])
                if flt and flt not in full or not mr[0]: continue
                print('==', full)
                for at, nm, arg in disasm(m, mr[0]): print('  IL_%04x %-12s %s' % (at, nm, arg))
if __name__ == '__main__': main(sys.argv[1:])
