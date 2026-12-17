#!/usr/bin/env python3
"""Offline verifier for the VP2_CO_12.00.24.01 update medium (Phase W).

READ-ONLY. This script never writes inside --archive or --root; it only writes the
manifest file you name with --out. It never touches a device, never downloads, never
extracts the archive to disk. Run with `python3 -I` (isolated mode).

Subcommands
  build          verify the archive, hash every entry from inside the zip, write a manifest
  check-archive  verify the archive against a manifest (and optionally the project's older manifest)
  check-tree     verify a directory (an extracted copy or an already-prepared USB mount, read-only)
                 against a manifest: missing / extra / modified / hidden / wrapper-folder / FAT32 limits
  selftest       exercise every check on a tiny synthetic archive in a temp directory

Exit status: 0 = all checks passed, 1 = at least one FAIL, 2 = usage error.
"""
import argparse, hashlib, json, os, re, sys, tempfile, zipfile, zlib

ARCHIVE_SHA256 = "7790bfaaf135322dd2821b795f00875fef7fd53b22b1f99d7c3d626acf40664c"
ARCHIVE_SIZE = 375253450
PACKAGE_ID = "VP2_CO_12.00.24.01"
# files that must exist at the ROOT of the medium (the zip has no wrapper folder)
ROOT_REQUIRED = ["Version.txt", "version.txt.sig", "version.p.txt", "version.p.txt.sig",
                 "Dir.inf", "dir.inf.sig", "DONTINDX.MSA", "SWL_PUBKEY.DER",
                 "FGA_public_KEY.DER", "AUTO/EcuOrder.txt", "AUTO/EcuOrder.txt.sig"]
# names a PC/phone/OS routinely adds to a FAT32 stick; they are "extra" files and must not be present
JUNK_NAMES = {"system volume information", "$recycle.bin", ".trashes", ".spotlight-v100",
              ".fseventsd", "thumbs.db", "desktop.ini", ".ds_store", "found.000", "lost+found",
              "autorun.inf", ".android_secure", "android", "dcim"}
FAT32_MAX_FILE = 4 * 1024 ** 3 - 1
FAT32_MAX_PATH = 255


def sha256_stream(fh, chunk=1 << 20):
    h = hashlib.sha256()
    crc = 0
    n = 0
    while True:
        b = fh.read(chunk)
        if not b:
            break
        h.update(b)
        crc = zlib.crc32(b, crc)
        n += len(b)
    return h.hexdigest(), crc & 0xFFFFFFFF, n


def sha256_file(path):
    with open(path, "rb") as f:
        return sha256_stream(f)


class Report:
    def __init__(self):
        self.fails = []
        self.warns = []
        self.oks = 0

    def ok(self, msg=None):
        self.oks += 1
        if msg:
            print("  ok   ", msg)

    def fail(self, msg):
        self.fails.append(msg)
        print("  FAIL ", msg)

    def warn(self, msg):
        self.warns.append(msg)
        print("  warn ", msg)

    def finish(self, title):
        print("%s: %d ok, %d warning(s), %d FAIL" % (title, self.oks, len(self.warns), len(self.fails)))
        return 0 if not self.fails else 1


def verify_archive_identity(path, rep, expect_sha=ARCHIVE_SHA256, expect_size=ARCHIVE_SIZE):
    st = os.stat(path)
    if st.st_size != expect_size:
        rep.fail("archive size %d != expected %d" % (st.st_size, expect_size))
    else:
        rep.ok("archive size %d" % st.st_size)
    sha, _, _ = sha256_file(path)
    if sha != expect_sha:
        rep.fail("archive SHA-256 %s != expected %s" % (sha, expect_sha))
    else:
        rep.ok("archive SHA-256 %s" % sha)


def zip_entries(path):
    z = zipfile.ZipFile(path)
    files, dirs = {}, []
    for i in z.infolist():
        name = i.filename
        if name.endswith("/"):
            dirs.append(name.rstrip("/"))
            continue
        with z.open(i) as fh:
            sha, crc, n = sha256_stream(fh)
        if crc != i.CRC or n != i.file_size:
            raise SystemExit("zip entry CRC/size mismatch: " + name)
        files[name] = {"size": n, "sha256": sha, "crc32": "%08x" % crc}
    return files, sorted(dirs)


def cmd_build(a):
    rep = Report()
    print("verifying archive identity")
    verify_archive_identity(a.archive, rep, a.expect_sha256, a.expect_size)
    if rep.fails:
        return rep.finish("build aborted")
    print("hashing every entry from inside the zip (no extraction)")
    files, dirs = zip_entries(a.archive)
    bad = [n for n in files if not safe_rel(n)]
    if bad:
        rep.fail("unsafe path(s) in zip: %r" % bad[:3])
        return rep.finish("build aborted")
    man = {"package": PACKAGE_ID, "archive_sha256": a.expect_sha256, "archive_size": a.expect_size,
           "layout": "zip contents go to the ROOT of an empty FAT32 volume, no wrapper folder",
           "file_count": len(files), "dir_count": len(dirs),
           "total_bytes": sum(v["size"] for v in files.values()),
           "root_required": ROOT_REQUIRED, "dirs": dirs, "files": dict(sorted(files.items()))}
    with open(a.out, "w") as f:
        json.dump(man, f, indent=1, sort_keys=False)
    print("wrote %s (%d files, %d dirs, %d bytes)" % (a.out, man["file_count"], man["dir_count"], man["total_bytes"]))
    missing = [r for r in ROOT_REQUIRED if r not in files]
    if missing:
        rep.fail("required file(s) not in archive: %s" % missing)
    else:
        rep.ok("all %d root-required files present in archive" % len(ROOT_REQUIRED))
    if a.compare_old:
        old = json.load(open(a.compare_old))
        diff = [k for k in set(old) | set(files) if (old.get(k) or {}).get("sha256") != (files.get(k) or {}).get("sha256")]
        if diff:
            rep.fail("%d path(s) differ from %s, e.g. %s" % (len(diff), a.compare_old, sorted(diff)[:3]))
        else:
            rep.ok("identical to %s (%d paths)" % (a.compare_old, len(old)))
    return rep.finish("build")


def load_manifest(path):
    m = json.load(open(path))
    for k in ("files", "dirs", "archive_sha256"):
        if k not in m:
            raise SystemExit("manifest lacks " + k)
    return m


def cmd_check_archive(a):
    rep = Report()
    m = load_manifest(a.manifest)
    verify_archive_identity(a.archive, rep, m["archive_sha256"], m["archive_size"])
    files, dirs = zip_entries(a.archive)
    miss = sorted(set(m["files"]) - set(files))
    extra = sorted(set(files) - set(m["files"]))
    bad = sorted(k for k in set(files) & set(m["files"]) if files[k]["sha256"] != m["files"][k]["sha256"])
    rep.fail("%d manifest file(s) not in archive: %s" % (len(miss), miss[:3])) if miss else rep.ok("no missing files")
    rep.fail("%d archive file(s) not in manifest: %s" % (len(extra), extra[:3])) if extra else rep.ok("no unexpected files")
    rep.fail("%d hash mismatch(es): %s" % (len(bad), bad[:3])) if bad else rep.ok("all %d entry hashes match" % len(files))
    return rep.finish("check-archive")


def safe_rel(name):
    return not (name.startswith("/") or ".." in name.split("/") or "\\" in name or ":" in name)


def cmd_check_tree(a):
    rep = Report()
    m = load_manifest(a.manifest)
    root = a.root
    if not os.path.isdir(root):
        raise SystemExit("not a directory: " + root)
    top = sorted(os.listdir(root))
    print("scanning %s (read-only), %d top-level entries" % (root, len(top)))
    # wrapper folder: single top-level dir that contains Version.txt
    if len(top) == 1 and os.path.isdir(os.path.join(root, top[0])) and \
            any(n.lower() == "version.txt" for n in os.listdir(os.path.join(root, top[0]))):
        rep.fail("package is inside a wrapper folder '%s'; its CONTENTS must sit at the volume root" % top[0])
    seen, seen_dirs, lower = {}, set(), {}
    total = 0
    for dp, dn, fn in os.walk(root):
        rel_dir = os.path.relpath(dp, root).replace(os.sep, "/")
        if rel_dir == ".":
            rel_dir = ""
        if rel_dir:
            seen_dirs.add(rel_dir)
        for d in list(dn):
            if d.lower() in JUNK_NAMES:
                rep.fail("OS/junk folder present: %s" % ((rel_dir + "/" if rel_dir else "") + d))
        for f in fn:
            rel = (rel_dir + "/" if rel_dir else "") + f
            if f.lower() in JUNK_NAMES:
                rep.fail("OS/junk file present: %s" % rel)
            if f.startswith("._"):
                rep.fail("macOS resource-fork file present: %s" % rel)
            if len(rel) > FAT32_MAX_PATH:
                rep.fail("path longer than %d: %s" % (FAT32_MAX_PATH, rel))
            if re.search(r'[<>:"|?*\x00-\x1f]', rel):
                rep.fail("character illegal on FAT32 in: %r" % rel)
            if rel.lower() in lower and lower[rel.lower()] != rel:
                rep.fail("case-insensitive name collision: %s / %s" % (lower[rel.lower()], rel))
            lower[rel.lower()] = rel
            seen[rel] = os.path.join(dp, f)
    # names: FAT is case-insensitive, so compare case-insensitively but report real case
    exp_lower = {k.lower(): k for k in m["files"]}
    seen_lower = {k.lower(): k for k in seen}
    miss = sorted(exp_lower[k] for k in exp_lower if k not in seen_lower)
    extra = sorted(seen_lower[k] for k in seen_lower if k not in exp_lower)
    if miss:
        rep.fail("%d expected file(s) MISSING, e.g. %s" % (len(miss), miss[:5]))
    else:
        rep.ok("no missing files (%d expected)" % len(m["files"]))
    if extra:
        rep.fail("%d EXTRA file(s) not in the package, e.g. %s" % (len(extra), extra[:5]))
    else:
        rep.ok("no extra files")
    exp_dirs = {d.lower() for d in m["dirs"]}
    extra_dirs = sorted(d for d in seen_dirs if d.lower() not in exp_dirs)
    if extra_dirs:
        rep.fail("%d EXTRA folder(s), e.g. %s" % (len(extra_dirs), extra_dirs[:5]))
    else:
        rep.ok("no extra folders")
    have_dirs = {d.lower() for d in seen_dirs}
    miss_dirs = sorted(d for d in m["dirs"] if d.lower() not in have_dirs and d)
    if miss_dirs:
        rep.warn("%d empty/expected folder(s) absent (harmless only if they hold no files), e.g. %s" % (len(miss_dirs), miss_dirs[:3]))
    nbad = 0
    for lk, real in sorted(seen_lower.items()):
        if lk not in exp_lower:
            continue
        exp = m["files"][exp_lower[lk]]
        path = seen[real]
        sz = os.path.getsize(path)
        total += sz
        if sz > FAT32_MAX_FILE:
            rep.fail("file over FAT32 limit: " + real)
        if sz != exp["size"]:
            rep.fail("size mismatch %s: %d != %d" % (real, sz, exp["size"]))
            nbad += 1
            continue
        sha, _, _ = sha256_file(path)
        if sha != exp["sha256"]:
            rep.fail("HASH mismatch %s" % real)
            nbad += 1
    if not nbad and not miss:
        rep.ok("all %d file hashes match the manifest (%d bytes)" % (len(m["files"]), total))
    # root-required (case-insensitive)
    for r in m.get("root_required", ROOT_REQUIRED):
        if r.lower() not in seen_lower:
            rep.fail("required file missing at root: " + r)
    # case of the 'sig' siblings and DER names is preserved in the package; just inform
    if a.signatures:
        sig_check(root, seen, rep)
    return rep.finish("check-tree")


def sig_check(root, seen, rep):
    """Optional: RSA-1024 / PKCS#1 v1.5 / SHA-1 check of every fragment against SWL_PUBKEY.DER (needs openssl)."""
    import subprocess, shutil
    ossl = shutil.which("openssl")
    if not ossl:
        rep.warn("openssl not found; signature check skipped")
        return
    lower = {k.lower(): v for k, v in seen.items()}
    with tempfile.TemporaryDirectory() as t:
        pem = os.path.join(t, "k.pem")
        subprocess.run([ossl, "rsa", "-pubin", "-inform", "DER", "-in", lower["swl_pubkey.der"],
                        "-outform", "PEM", "-out", pem], check=True, capture_output=True)
        n = bad = 0
        for k, p in lower.items():
            if not k.endswith(".frg") and k != "version.txt":
                continue
            s = lower.get(k + ".sig")
            if not s:
                rep.fail("no signature file for " + k)
                continue
            r = subprocess.run([ossl, "dgst", "-sha1", "-verify", pem, "-signature", s, p], capture_output=True)
            n += 1
            if r.returncode != 0:
                bad += 1
                rep.fail("signature does not verify: " + k)
        if not bad:
            rep.ok("%d signed items (Version.txt + FRG fragments) verify against SWL_PUBKEY.DER" % n)


def cmd_selftest(a):
    rep = Report()
    with tempfile.TemporaryDirectory() as t:
        z = os.path.join(t, "pkg.zip")
        data = {"Version.txt": b"v", "version.txt.sig": b"s", "version.p.txt": b"p", "version.p.txt.sig": b"q",
                "Dir.inf": b"d", "dir.inf.sig": b"e", "DONTINDX.MSA": b"", "SWL_PUBKEY.DER": b"k",
                "FGA_public_KEY.DER": b"f", "AUTO/EcuOrder.txt": b"o", "AUTO/EcuOrder.txt.sig": b"x",
                "AUTO/4010101/x.FRG": b"frag"}
        with zipfile.ZipFile(z, "w") as zf:
            zf.writestr("AUTO/", b"")
            zf.writestr("AUTO/4010101/", b"")
            for k, v in data.items():
                zf.writestr(k, v)
        sha = sha256_file(z)[0]
        mp = os.path.join(t, "m.json")

        class A:  # noqa
            pass
        b = A(); b.archive = z; b.out = mp; b.expect_sha256 = sha; b.expect_size = os.path.getsize(z); b.compare_old = None
        if cmd_build(b) != 0:
            rep.fail("selftest: build failed")
        def tree(name, mutate=None):
            d = os.path.join(t, name)
            for k, v in data.items():
                p = os.path.join(d, k); os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "wb").write(v)
            if mutate: mutate(d)
            c = A(); c.root = d; c.manifest = mp; c.signatures = False
            return cmd_check_tree(c)
        def expect(label, rc, want):
            (rep.ok if rc == want else rep.fail)("selftest %-28s -> %s (expected %s)" % (label, "PASS" if rc == 0 else "FAIL", "PASS" if want == 0 else "FAIL"))
        import io, contextlib
        def quiet(fn, *x):
            with contextlib.redirect_stdout(io.StringIO()):
                return fn(*x)
        expect("clean tree", quiet(tree, "t1"), 0)
        expect("extra file", quiet(tree, "t2", lambda d: open(os.path.join(d, "notes.txt"), "w").write("x")), 1)
        expect("modified file", quiet(tree, "t3", lambda d: open(os.path.join(d, "Version.txt"), "wb").write(b"X")), 1)
        expect("missing file", quiet(tree, "t4", lambda d: os.remove(os.path.join(d, "AUTO/4010101/x.FRG"))), 1)
        expect("System Volume Information", quiet(tree, "t5", lambda d: os.makedirs(os.path.join(d, "System Volume Information"))), 1)
        # wrapper test builds its own layout
        d = os.path.join(t, "t6"); os.makedirs(os.path.join(d, "VP2_CO_12.00.24.01", "AUTO/4010101"))
        for k, v in data.items():
            open(os.path.join(d, "VP2_CO_12.00.24.01", k), "wb").write(v)
        c = A(); c.root = d; c.manifest = mp; c.signatures = False
        expect("wrapper folder", quiet(cmd_check_tree, c), 1)
        expect("mac ._ file", quiet(tree, "t7", lambda d: open(os.path.join(d, "._Version.txt"), "wb").write(b"")), 1)
        ca = A(); ca.archive = z; ca.manifest = mp
        expect("archive vs manifest", quiet(cmd_check_archive, ca), 0)
    return rep.finish("selftest")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("build"); b.add_argument("--archive", required=True); b.add_argument("--out", required=True)
    b.add_argument("--compare-old", help="older {path:{size,sha256}} manifest to cross-check")
    b.add_argument("--expect-sha256", default=ARCHIVE_SHA256); b.add_argument("--expect-size", type=int, default=ARCHIVE_SIZE)
    c = sub.add_parser("check-archive"); c.add_argument("--archive", required=True); c.add_argument("--manifest", required=True)
    t = sub.add_parser("check-tree"); t.add_argument("--root", required=True); t.add_argument("--manifest", required=True)
    t.add_argument("--signatures", action="store_true", help="also verify RSA signatures with openssl")
    sub.add_parser("selftest")
    a = ap.parse_args()
    return {"build": cmd_build, "check-archive": cmd_check_archive, "check-tree": cmd_check_tree, "selftest": cmd_selftest}[a.cmd](a)


if __name__ == "__main__":
    sys.exit(main())
