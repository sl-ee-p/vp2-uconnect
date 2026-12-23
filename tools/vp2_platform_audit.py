#!/usr/bin/env python3
"""Read-only offline inspection tool for Continental Uconnect VP2 (12.00.24.01) artifacts.

Stdlib only. Parses bytes without executing firmware. Supports:
  xip FILE...          Parse WinCE multi-XIP ROMHDR regions (modules, files, RAM/phys bounds)
  resfile FILE...      Parse RESFIAT/resource.file section directory and font metrics
  hive FILE...         Parse WinCE 6.0 MIKE (FSREGHIVE) binary registry hives (.hv)
  hmi FILE...          Extract factory HMI screen tokens (<(Name)/ >(Name)) and events from HS_VP2HMI.DLL
"""

import os
import re
import struct
import sys


def parse_xip_regions(data):
    """Return list of dicts describing every resolvable WinCE XIP ROMHDR region in data."""
    regions = []
    pos = 0
    while True:
        idx = data.find(b"ECEC", pos)
        if idx == -1:
            break
        pos = idx + 4
        if idx < 0x40 or idx + 12 > len(data):
            continue
        base_off = idx - 0x40
        romhdr_va, romhdr_phys = struct.unpack_from("<II", data, idx + 4)
        # Candidate VA bases: direct (romhdr_va - romhdr_phys) first, then page scan
        candidates = []
        if romhdr_va > romhdr_phys:
            candidates.append(romhdr_va - romhdr_phys)
        for va in range(romhdr_va & 0xFF000000, romhdr_va, 0x10000):
            if va not in candidates:
                candidates.append(va)
        for va_base in candidates:
            fo = base_off + (romhdr_va - va_base)
            if base_off <= fo <= len(data) - 0x54:
                dllfirst, dlllast, physfirst, physlast, nummods = struct.unpack_from("<IIIII", data, fo)
                if physfirst == va_base and 0 <= nummods < 1000 and physlast > physfirst:
                    ramstart, ramfree, ramend, copyentries, copyoffset, proflen, profoff, numfiles = (
                        struct.unpack_from("<IIIIIIII", data, fo + 20)
                    )
                    cur = fo + 0x54
                    mods = []
                    for _ in range(nummods):
                        if cur + 32 > len(data):
                            break
                        attr, ft1, ft2, fsz, lpsz_va, e32_va, o32_va, loadoff = struct.unpack_from("<IIIIIIII", data, cur)
                        cur += 32
                        no = base_off + (lpsz_va - va_base)
                        if 0 <= no < len(data):
                            end = data.find(b"\x00", no, no + 128)
                            mods.append((data[no:end].decode("ascii", "replace"), fsz))
                    files = []
                    for _ in range(numfiles):
                        if cur + 28 > len(data):
                            break
                        attr, ft1, ft2, rsz, csz, lpsz_va, loadoff = struct.unpack_from("<IIIIIII", data, cur)
                        cur += 28
                        no = base_off + (lpsz_va - va_base)
                        if 0 <= no < len(data):
                            end = data.find(b"\x00", no, no + 128)
                            files.append((data[no:end].decode("ascii", "replace"), rsz, csz))
                    regions.append({
                        "file_offset": base_off,
                        "ecec_offset": idx,
                        "va_base": va_base,
                        "phys_first": physfirst,
                        "phys_last": physlast,
                        "ram_start": ramstart,
                        "ram_free": ramfree,
                        "ram_end": ramend,
                        "modules": mods,
                        "files": files,
                    })
                    break
    return regions


def parse_resource_file(data):
    """Parse RESFIAT/resource.file top-level header and 5 sections."""
    if len(data) < 16:
        raise ValueError("resource.file too short")
    version, nsec = struct.unpack_from("<II", data, 0)
    if nsec > 64 or 8 + nsec * 8 > len(data):
        raise ValueError(f"invalid section count {nsec}")
    raw_secs = [struct.unpack_from("<II", data, 8 + i * 8) for i in range(nsec)]
    sections = []
    for i, (sid, off) in enumerate(raw_secs):
        end = raw_secs[i + 1][1] if i + 1 < nsec else len(data)
        top_count = struct.unpack_from("<I", data, off)[0] if off + 4 <= end else 0
        sections.append({
            "index": i,
            "id": sid,
            "offset": off,
            "size": end - off,
            "top_count": top_count,
        })
    return {"version": version, "section_count": nsec, "total_size": len(data), "sections": sections}


def parse_resource_fonts(data):
    """Decode section 3 (fonts) 8-byte (id, rel_off) directory and 24-byte font headers."""
    info = parse_resource_file(data)
    sec3 = next((s for s in info["sections"] if s["id"] == 3), None)
    if sec3 is None:
        return []
    base = sec3["offset"]
    end = base + sec3["size"]
    if base + 4 > end:
        return []
    count = struct.unpack_from("<I", data, base)[0]
    fonts = []
    for i in range(count):
        entry_off = base + 4 + i * 8
        if entry_off + 8 > end:
            break
        fid, rel_off = struct.unpack_from("<II", data, entry_off)
        hdr_off = base + rel_off
        if hdr_off + 24 > end:
            continue
        height, num_glyphs, w2, w3, w4, w5 = struct.unpack_from("<IIIIII", data, hdr_off)
        fonts.append({
            "index": i,
            "id": fid,
            "rel_offset": rel_off,
            "height": height,
            "num_glyphs": num_glyphs,
            "hdr_words": (w2, w3, w4, w5),
        })
    return fonts


REG_TYPES = {
    0: "REG_NONE",
    1: "REG_SZ",
    2: "REG_EXPAND_SZ",
    3: "REG_BINARY",
    4: "REG_DWORD",
    7: "REG_MULTI_SZ",
    11: "REG_QWORD",
}


def parse_wince_hive(data):
    """Parse a decompressed WinCE 6.0 FSREGHIVE ('EKIM') binary registry hive (.hv)."""
    if len(data) < 16 or data[8:12] != b"EKIM":
        raise ValueError(f"Not a WinCE MIKE hive: {data[8:12]!r}")
    keys = {}
    vals = {}
    other_recs = {}
    root_handles = []

    start_off = None
    scan_start = 0x1000 if len(data) > 0x1010 else 0x10
    for off in range(scan_start, len(data) - 16, 4):
        w = struct.unpack_from("<I", data, off)[0]
        if (w >> 28) == 0xB and (w & 0x0FFFFFFF) in (0x1C, 0x20, 0x24, 0x28):
            if struct.unpack_from("<II", data, off + 4) == (0, 0):
                start_off = off
                break
    if start_off is None:
        raise ValueError("Could not find FSHEAP root record (0xB)")

    pos = start_off
    while pos + 12 <= len(data):
        hdr_word, _rsv, rec_id = struct.unpack_from("<III", data, pos)
        rtype = hdr_word >> 28
        rsize = hdr_word & 0x0FFFFFFF
        if hdr_word == 0:
            nxt = (pos + 0x1000) & ~0xFFF
            if nxt == pos:
                nxt += 0x1000
            found = False
            for p2 in range(pos + 4, min(nxt, len(data) - 12), 4):
                w2 = struct.unpack_from("<I", data, p2)[0]
                if (w2 >> 28) in (0x8, 0x9, 0xA, 0xB, 0xC, 0xD, 0xE, 0xF) and 0 < (w2 & 0x0FFFFFFF) < 0x100000:
                    pos = p2
                    found = True
                    break
            if not found:
                pos = nxt
            continue
        if rtype not in (0x8, 0x9, 0xA, 0xB, 0xC, 0xD, 0xE, 0xF) or rsize == 0 or pos + 12 + rsize > len(data):
            pos += 4
            continue
        payload = data[pos + 12 : pos + 12 + rsize]
        if rtype == 0xB:
            root_handles = list(struct.unpack_from("<" + "I" * (len(payload) // 4), payload, 0))
        elif rtype == 0xC and len(payload) >= 16:
            next_sib, first_child, first_val, name_len = struct.unpack_from("<IIII", payload, 0)
            name = payload[16 : 16 + name_len * 2].decode("utf-16le", errors="replace").rstrip("\x00")
            keys[rec_id] = {
                "id": rec_id,
                "name": name,
                "next_sib": next_sib,
                "first_child": first_child,
                "first_val": first_val,
            }
        elif rtype == 0xD and len(payload) >= 10:
            next_val, vtype, dlen, nlen = struct.unpack_from("<IHHH", payload, 0)
            name = payload[10 : 10 + nlen * 2].decode("utf-16le", errors="replace").rstrip("\x00")
            data_off = 10 + nlen * 2
            inline_avail = len(payload) - data_off
            if dlen <= inline_avail:
                vdata = payload[data_off : data_off + dlen]
                ext_h = None
            else:
                vdata = None
                ext_h = struct.unpack_from("<I", payload, data_off)[0] if data_off + 4 <= len(payload) else None
            vals[rec_id] = {
                "id": rec_id,
                "name": name,
                "next_val": next_val,
                "vtype": vtype,
                "dlen": dlen,
                "vdata": vdata,
                "ext_h": ext_h,
            }
        else:
            other_recs[rec_id] = (rtype, payload)
        pos += 12 + ((rsize + 3) & ~3)

    ext_hits = 0
    ext_miss = 0
    for v in vals.values():
        if v["vdata"] is None:
            eid = (v["ext_h"] & 0x0FFFFFFF) if v["ext_h"] else None
            if eid in other_recs:
                v["vdata"] = other_recs[eid][1][: v["dlen"]]
                ext_hits += 1
            else:
                ext_miss += 1

    # Root slot order, checked on the 12.00.24.01 hives: slot 0 holds CLSID (HKCR), slot 1 holds what only user.hv
    # carries (ControlPanel, keyboard layout: HKCU), slot 2 holds Drivers/System/init (HKLM).
    root_names = ["HKCR", "HKCU", "HKLM", "HKU", "ROOT4", "ROOT5", "ROOT6", "ROOT7"]
    tree = []
    visited = set()

    def decode_val(vtype, vdata):
        if vdata is None:
            return "<external-missing>"
        if vtype == 4 and len(vdata) >= 4:
            return struct.unpack_from("<I", vdata, 0)[0]
        if vtype in (1, 2):
            return vdata.decode("utf-16le", errors="replace").rstrip("\x00")
        if vtype == 7:
            parts = vdata.decode("utf-16le", errors="replace").split("\x00")
            while parts and parts[-1] == "":
                parts.pop()
            return parts
        if vtype == 11 and len(vdata) >= 8:
            return struct.unpack_from("<Q", vdata, 0)[0]
        return vdata.hex()

    def walk_key(handle, prefix):
        while handle:
            kid = handle & 0x0FFFFFFF
            if kid in visited or kid not in keys:
                break
            visited.add(kid)
            k = keys[kid]
            path = f"{prefix}\\{k['name']}" if prefix else k["name"]
            vlist = []
            vh = k["first_val"]
            vseen = set()
            while vh:
                vid = vh & 0x0FFFFFFF
                if vid in vseen or vid not in vals:
                    break
                vseen.add(vid)
                v = vals[vid]
                vlist.append((v["name"], REG_TYPES.get(v["vtype"], f"T{v['vtype']}"), decode_val(v["vtype"], v["vdata"])))
                vh = v["next_val"]
            tree.append((path, vlist))
            if k["first_child"]:
                walk_key(k["first_child"], path)
            handle = k["next_sib"]

    for idx, rh in enumerate(root_handles):
        if rh and (rh & 0x0FFFFFFF) in keys:
            rname = root_names[idx] if idx < len(root_names) else f"ROOT{idx}"
            walk_key(rh, rname)

    return {
        "keys": tree,
        "key_count": len(keys),
        "value_count": len(vals),
        "external_hits": ext_hits,
        "external_misses": ext_miss,
        "root_handles": root_handles,
    }


def extract_hmi_tokens(data):
    """Extract sorted screen/state names (<(Name) / >(Name)) and [SYS]/evHk/evSk events."""
    asc = [m.group(0).decode("ascii") for m in re.finditer(rb"[\x20-\x7e]{4,}", data)]
    joined = "\n".join(asc)
    screens = sorted(set(re.findall(r"[<>]\(([A-Za-z0-9_]+)\)", joined)))
    events = sorted(set(s for s in asc if s.startswith("[SYS]") or s.startswith("evHk") or s.startswith("evSk")))
    return {"screens": screens, "events": events}


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) < 2:
        print("Usage: vp2_platform_audit.py <xip|resfile|hive|hmi> FILE...", file=sys.stderr)
        return 2
    cmd, paths = argv[0], argv[1:]
    if cmd == "xip":
        for p in paths:
            regs = parse_xip_regions(open(p, "rb").read())
            print(f"{os.path.basename(p)}: {len(regs)} XIP region(s)")
            for r in regs:
                print(
                    f"  off=0x{r['file_offset']:x} va=0x{r['va_base']:08x} "
                    f"phys=[0x{r['phys_first']:08x}..0x{r['phys_last']:08x}] "
                    f"ram=[0x{r['ram_start']:08x}..0x{r['ram_end']:08x}] "
                    f"mods={len(r['modules'])} files={len(r['files'])}"
                )
    elif cmd == "resfile":
        for p in paths:
            raw = open(p, "rb").read()
            info = parse_resource_file(raw)
            fonts = parse_resource_fonts(raw)
            print(
                f"{os.path.basename(p)}: ver=0x{info['version']:x} sections={info['section_count']} "
                f"size={info['total_size']:,} fonts={len(fonts)}"
            )
            for s in info["sections"]:
                print(f"  sec[{s['index']}] id={s['id']} off=0x{s['offset']:x} size={s['size']:,} top_count={s['top_count']}")
    elif cmd == "hive":
        for p in paths:
            res = parse_wince_hive(open(p, "rb").read())
            print(
                f"{os.path.basename(p)}: keys={len(res['keys'])}/{res['key_count']} "
                f"vals={res['value_count']} ext={res['external_hits']}/{res['external_hits'] + res['external_misses']}"
            )
    elif cmd == "hmi":
        for p in paths:
            info = extract_hmi_tokens(open(p, "rb").read())
            print(f"{os.path.basename(p)}: screens={len(info['screens'])} events={len(info['events'])}")
    else:
        print(f"Unknown command: {cmd}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
