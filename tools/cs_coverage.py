#!/usr/bin/env python3
"""Branch coverage of VP2Media's C# (media/core, src/MediaApp) by the Mono tests, since Mono has no coverage tool here.

  tools/cs_coverage.py [FILE...]      list lines never run and one-line ifs never true / never false

Copies of the sources get a counter before every statement and inside every one-line if/else/case; the unit tests
(media/tests) and the rehearsal (src/MediaApp/rehearsal, all switches on) then run on the copies. MediaApp.cs and
ArtImages.cs need the unit's GUI assemblies or System.Drawing and are not covered here.
"""
import re
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app as app  # noqa: E402

FAKE = ROOT / "src" / "SvcProbe" / "fake"
COV = '''
using System; using System.Collections.Generic; using System.IO; using System.Threading;
public static class Cov
{
    static readonly int[] n = new int[100000];
    static Cov() { AppDomain.CurrentDomain.ProcessExit += delegate { Save(); }; }
    public static void H(int i) { Interlocked.Increment(ref n[i]); }
    static void Save()
    {
        using (StreamWriter w = new StreamWriter(Environment.GetEnvironmentVariable("COV_OUT"), true))
            for (int i = 0; i < n.Length; i++) if (n[i] > 0) w.WriteLine(i + " " + n[i]);
    }
}
'''
KEYWORDS = ("if", "for", "foreach", "while", "return", "throw", "switch", "break", "continue", "try", "lock", "using")
# a line that begins a statement: not a declaration of a member, not a continuation
STATEMENT = re.compile(r"^(\s{12,})(?!else\b|catch\b|finally\b|case\b|default\b|[{}\]|&?:+.]|//|/\*|#)(\S.*)$")


def closing(s, i):
    """Index after the parenthesis that closes the one at s[i]; strings are skipped."""
    depth, quote = 0, None
    while i < len(s):
        c = s[i]
        if quote:
            if c == "\\":
                i += 1
            elif c == quote:
                quote = None
        elif c in "\"'":
            quote = c
        elif c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return i + 1
        i += 1
    return -1


def instrument(text, name, points):
    """points gets (file, line, kind) per counter; kind: run | true (the body of a one-line if) with its condition's id."""
    out, prev = [], ""

    def new(line, kind, cond=None):
        points.append((name, line, kind, cond))
        return len(points) - 1

    table = False
    for no, line in enumerate(text.split("\n"), 1):
        code = re.sub(r"//.*$", "", line).rstrip()
        done = line
        starts = prev.endswith((";", "{", "}")) or prev == ""
        if re.search(r"\bnew \w+\[\] \{$|= \{$", code):
            table = True                      # array initializer over several lines
        if table:
            table = "};" not in code
            out.append(line)
            prev = code.strip() or prev
            continue
        m = STATEMENT.match(line)
        if m and starts and code.strip() and "=>" not in code and not re.match(r"\s*(public|private|internal|protected|static|const|readonly)\b", code):
            ind, body = m.groups()
            run = new(no, "run")
            k = re.match(r"(if|while|for|foreach)\s*\(", body)
            if k:
                e = closing(body, body.index("("))
                rest = body[e:] if e > 0 else ""
                stmt = re.sub(r"//.*$", "", rest).strip()
                els = re.match(r"(.*?;)\s*else (?!if)(.*;)$", stmt)
                if els and k.group(1) == "if" and not stmt.startswith("{"):
                    body = body[:e] + " { Cov.H(%d); %s } else { Cov.H(%d); %s }" % (new(no, "true", run), els.group(1), new(no, "run"), els.group(2))
                elif stmt.endswith(";") and not stmt.startswith("{") and k.group(1) == "if":
                    body = body[:e] + " { Cov.H(%d); " % new(no, "true", run) + stmt + " }"
                elif stmt.startswith("{") and stmt.endswith("}") and k.group(1) == "if":
                    body = body[:e] + " { Cov.H(%d); " % new(no, "true", run) + stmt[1:]
            done = f"{ind}Cov.H({run}); {body}"
        elif re.match(r"\s*else (?!if)\S.*;$", code) and not code.strip().startswith("else {"):
            i = code.index("else ") + 5
            done = code[:i] + "{ Cov.H(%d); " % new(no, "run") + code[i:] + " }"
        elif re.match(r"\s*else if\s*\(", code):
            i = code.index("(")
            e = closing(code, i)
            stmt = code[e:].strip()
            if stmt.endswith(";") and not stmt.startswith("{"):
                done = code[:e] + " { Cov.H(%d); " % new(no, "run") + stmt + " }"
            elif stmt.startswith("{") and stmt.endswith("}"):
                done = code[:e] + " { Cov.H(%d); " % new(no, "run") + stmt[1:]
        elif re.match(r"\s*(case [^;]*:|default:)\s*(return|break|throw|\w).*;$", code) and not code.rstrip().endswith(":"):
            j = re.match(r"(\s*(?:case (?:\"[^\"]*\"|[^:\"])+:\s*)+|\s*default:\s*)", code)
            done = code[:j.end()] + "Cov.H(%d); " % new(no, "run") + code[j.end():]
        out.append(done)
        if code.strip():
            prev = code.strip()
    return "\n".join(out)


def sh(*args, **kw):
    r = subprocess.run([str(a) for a in args], capture_output=True, text=True, **kw)
    if r.returncode:
        sys.exit(f"{args[0]} failed:\n{r.stdout[-3000:]}{r.stderr[-3000:]}")
    return r.stdout


def main():
    only = sys.argv[1:]
    points = []
    with tempfile.TemporaryDirectory(prefix="cov-") as tmp:
        t = Path(tmp)
        (t / "Cov.cs").write_text(COV)
        copies = []
        for f in map(Path, app.sources(app.PENDING)):
            if f.name in ("MediaApp.cs", "ArtImages.cs", "Pictures.cs", "Watchdog.cs"):
                continue
            d = t / f.name
            text = f.read_text()
            d.write_text(text if "navlink" in f.parts else instrument(text, str(f.relative_to(ROOT)), points))
            copies.append(d)
        win = f"-r:{t / 'FakeWin.dll'}"
        sh("mcs", "-target:library", f"-out:{t / 'FakeWin.dll'}", FAKE / "FakeWin.cs")
        sh("mcs", "-target:library", win, f"-out:{t / 'Continental.Media.dll'}", FAKE / "FakeMedia.cs")
        for n in ("Audio", "Broadcast"):
            sh("mcs", "-target:library", win, f"-define:FAKE_{n.upper()}", f"-out:{t / f'Continental.{n}.dll'}", FAKE / "FakeAudioBroadcast.cs")
        sh("mcs", f"-out:{t / 'All.exe'}", win, *[f"-define:{s}" for s in app.PENDING],
           *[f"-r:{t / f'Continental.{n}.dll'}" for n in ("Media", "Audio", "Broadcast")], t / "Cov.cs", *copies,
           *sorted((ROOT / "media" / "tests").glob("*.cs")), *sorted((ROOT / "src" / "MediaApp" / "rehearsal").glob("*.cs")),
           ROOT / "navlink" / "tests" / "TestFramework.cs")
        hits = {}
        import os
        out = t / "hits.txt"
        for cls in (".",):          # every test, the soak included
            r = subprocess.run(["mono", str(t / "All.exe"), ".", cls], cwd=tmp, env=dict(os.environ, COV_OUT=str(out)), capture_output=True, text=True)
            last = [l for l in r.stdout.splitlines() if l.startswith(("C# tests", "FAIL"))]
            print(*last, sep="\n", file=sys.stderr)
        for l in out.read_text().splitlines():
            i, n = map(int, l.split())
            hits[i] = hits.get(i, 0) + n
    missed = {}
    for i, (name, line, kind, cond) in enumerate(points):
        if kind == "run" and not hits.get(i):
            missed.setdefault(name, []).append((line, "never run"))
        elif kind == "true" and hits.get(cond):
            if not hits.get(i):
                missed.setdefault(name, []).append((line, "never true"))
            elif hits[i] == hits[cond]:
                missed.setdefault(name, []).append((line, "never false"))
    total = 0
    for name in sorted({p[0] for p in points}):
        if only and not any(o in name for o in only):
            continue
        src = (ROOT / name).read_text().split("\n")
        m = missed.get(name, [])
        n = sum(p[0] == name for p in points)
        total += len(m)
        print(f"{name}: {n - len(m)} of {n} covered")
        for line, why in m:
            print(f"  {line:4} {why:12} {src[line - 1].strip()[:130]}")
    print(f"{total} gaps")


if __name__ == "__main__":
    main()
