#!/usr/bin/env python3
"""frames.json → ../core/DnaFilms.cs: which picture stands when, for the player on the unit (docs/70). Called by build.sh; tested in media/tests/DnaTests.cs."""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE.parent / "core" / "DnaFilms.cs"
ORDER = ("natural", "dynamic", "weather", "warm", "turbo")              # as in PopupKind, after None


def source():
    plan = json.loads((HERE / "frames.json").read_text())
    films = []
    for name in ORDER:
        p = plan[name]
        rows = [[f["ms"], f.get("on", -1), len(f["patches"]) if "on" in f else 1] for f in p["pictures"]]
        parts = [r for f in p["pictures"] for r in (f["patches"] if "on" in f else [[0, 0, 400, 240]])]
        n = len(rows)
        films.append(f'            new DnaFilm("{p.get("prefix", "dna")}_{name}", {p.get("loop", n)}, {p.get("times", 1)},\n                new int[] {{ '
                     + ",  ".join(", ".join(map(str, r)) for r in rows) + " },\n                new int[] { "
                     + ",  ".join(", ".join(map(str, r)) for r in parts) + " })")
    return ("// Made by media/dna/films.py from media/dna/frames.json: do not change here.\n"
            "namespace Media.Core\n{\n    internal static class DnaFilms\n    {\n"
            "        /// <summary>By PopupKind. For each picture: how long it stands (ms), the picture it lies on (-1: none, it is a whole one), the number of its parts; then the places of all parts.</summary>\n"
            "        public static readonly DnaFilm[] All = {\n            null,\n" + ",\n".join(films) + " };\n    }\n}\n")


if __name__ == "__main__":
    OUT.write_text(source())
