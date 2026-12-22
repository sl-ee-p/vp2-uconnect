#!/usr/bin/env python3
"""Read-only offline inspection tool for Continental Uconnect VP2 (12.00.24.01) artifacts.

Stdlib only. Parses bytes without executing firmware. Supports:
  xip FILE...          Parse WinCE multi-XIP ROMHDR regions (modules, files, RAM/phys bounds)
  resfile FILE         Parse RESFIAT/resource.file section directory and sub-tables
  hmi FILE             Extract factory HMI screen tokens (<(Name)/ >(Name)) and events from HS_VP2HMI.DLL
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
        print("Usage: vp2_platform_audit.py <xip|resfile|hmi> FILE...", file=sys.stderr)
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
            info = parse_resource_file(open(p, "rb").read())
            print(f"{os.path.basename(p)}: ver=0x{info['version']:x} sections={info['section_count']} size={info['total_size']:,}")
            for s in info["sections"]:
                print(f"  sec[{s['index']}] id={s['id']} off=0x{s['offset']:x} size={s['size']:,} top_count={s['top_count']}")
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
