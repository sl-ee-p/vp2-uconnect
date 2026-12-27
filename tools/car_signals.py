#!/usr/bin/env python3
"""The car's signals for the driving data screen (docs/65 §2.1): numbers, scaling and what is known of them.

  car_signals.py list                the signals below as the N,N,... list for `vp2shot.py car read:` / `rec:`
  car_signals.py show READBACK_DIR   what a run of Car.exe read: values with their unit, and per recorded signal its range
                                     and how often it changed
  car_signals.py list all            every signal the unit knows by name (car_signals_classb.txt), for a full scan
  car_signals.py doc READBACK...     writes the table of docs/66 anew from the recordings in these folders, the later one to the right; a folder may be
                                     given a heading: "drive 26 Dec=DIR"

Numbers: VecAccRxNetClassBSignalId (Continental.VehicleBus, 12.00.24.01). Factor and offset: table A940 of ecoDriveDataMap.xml where
it has the signal; None = unknown, the raw number is shown.
"""
import re
import sys
from pathlib import Path

# number: (name, factor, offset, unit)
SIGNALS = {
    341: ("VehicleSpeed", 0.0625, 0, "km/h"),
    271: ("EngineSpeed", 32, 0, "rpm"),
    274: ("EngineSpeedValidData", 1, 0, ""),
    214: ("BoostPressureIndication", 0.01, 0, "bar"),
    280: ("EngineTorque", 1.6, 0, "Nm, own friction included"),
    143: ("ThrottlePosition", None, 0, ""),
    207: ("GasPedalPosition", None, 0, ""),
    208: ("GasPedalPositionValidData", 1, 0, ""),
    338: ("LongAcceleration", 0.02, -40.96, "m/s²"),
    339: ("LatAcceleration", 0.02, -40.96, "m/s²"),
    340: ("YawRate", None, 0, ""),
    337: ("LwsAngle", None, 0, ""),
    209: ("AYSStat", 1, 0, ""),
    210: ("AXSStat", 1, 0, ""),
    211: ("YRSStat", 1, 0, ""),
    270: ("EngineWaterTemp", 1, -40, "°C"),
    105: ("AtmosphericPressure", None, 0, ""),
    100: ("BatteryVoltageLevel", None, 0, ""),
    99: ("ExternalTemperature", 0.5, -40, "°C"),
    130: ("DriveStyleSts", 1, 0, ""),
    345: ("FuelConsumption", 0.0022, 0, "?"),
    202: ("FuelLevel", 1, 0, "?"),
    312: ("AutonomyDistance", 1, 0, "km"),
    233: ("ActualGearForDisplay", 1, 0, ""),
    150: ("EngineSts", 1, 0, ""),
    199: ("KeySts", 1, 0, ""),
    346: ("RHRWheelSpeed", None, 0, ""),
    347: ("LHRWheelSpeed", None, 0, ""),
    348: ("RHFWheelSpeed", None, 0, ""),
    349: ("LHFWheelSpeed", None, 0, ""),
}


CATALOGUE = Path(__file__).with_name("car_signals_classb.txt")
DOC = Path(__file__).resolve().parents[1] / "docs" / "66-car-signals.md"
BEGIN, END = "<!-- table: car_signals.py doc -->", "<!-- end of table -->"
# marked Present for car type A940 in the factory's ecoDriveDataMap.xml
LISTED = {0, 2, 67, 83, 84, 86, 88, 99, 101, 109, 130, 190, 200, 202, 212, 213, 217, 232, 257, 269, 271, 272, 274, 275, 276, 311, 312, 328, 329, 332, 333, 341, 345}
# never with their values in the public repo: how far and when the car has been driven
PRIVATE = {*range(22, 34), 305, 307, 308, 309, 311, 317, 322, 327, 332}
NOTES = {
    100: "0.16 V a step (another project; 12.0 V engine off, 14.1 V running fits)",
    105: "5 mbar a step fits (990 mbar)",
    130: "DNA: 0 Natural, 2 Dynamic, 3 All Weather (docs/67); follows the switch (DEVICE 27 Dec), 0 in every recording",
    143: "0 in every recording, pedal pressed too",
    150: "0 off, 2 running",
    199: "1 key out, 4 key on",
    207: "follows the pedal; full scale unknown",
    214: "0.01 bar a step, INFERRED (docs/65 §2.9)",
    **{n: "parking sensors by its name (NSP); the car has them (owner)" for n in range(114, 118)},
    **{n: "parking sensors by its name: pause between two tones?" for n in (118, 119)},
    232: "TCT: automatic or manual mode?",
    233: "1-6 forward gears; 14 before moving off and while manoeuvring (R or N), 15 parked (P); the car is a TCT",
    270: "raw - 40 °C (another project; rises plausibly while driving)",
    280: "1.6 Nm a step, INFERRED, about 10 % either way; the engine's own friction is in it: 47 cold, 30 warm without load (docs/65 §2.11)",
    99: "0.5 °C, offset -40; this car's sensor is faulty (owner)",
    312: "km",
    337: "0 in every recording",
    338: "0.02 m/s² around 2048, measured (docs/65 §2.9)",
    339: "0.02 m/s² around 2048, left turn positive, measured",
    340: "0.00145 rad/s around 2048, left turn positive, measured",
    341: "0.0625 km/h",
    271: "32 rpm",
    345: "0.0022 a step; l/h fits (7.2 l/100 km on the drive)",
    202: "probably %",
    **{n: "0.0625 km/h" for n in (346, 347, 348, 349)},
}


def catalogue():
    """{number: name} of every signal of the Giulietta's network that the unit can receive."""
    return {int(n): name for n, name in (line.split() for line in CATALOGUE.read_text().splitlines())}


def table(folders):
    """The Markdown table of docs/66. folders: [(heading, readback folder)]."""
    runs = []
    for heading, folder in folders:
        got = {}
        for rec in sorted(Path(folder).rglob("CAR_REC.TXT")):
            for n, rows in recording(rec.read_text(errors="replace")).items():
                got.setdefault(n, []).extend(v for _, v in rows if v is not None)
        runs.append((heading, got))
    lines = ["| No. | Signal | Listed | " + " | ".join(h for h, _ in runs) + " | Meaning, scale |", "|---|---|---|" + "---|" * (len(runs) + 1)]
    for n, name in sorted(catalogue().items()):
        cells = []
        for _, got in runs:
            v = got.get(n)
            cells.append("" if not v else "withheld" if n in PRIVATE else f"{min(v)}" if min(v) == max(v) else f"**{min(v)}–{max(v)}**")
        lines.append(f"| {n} | `{name}` | {'yes' if n in LISTED else ''} | " + " | ".join(cells) + f" | {NOTES.get(n, '')} |")
    return "\n".join(lines)


def write_doc(args):
    folders = [(a.split("=", 1) if "=" in a else [Path(a).name, a]) for a in args]
    text = DOC.read_text()
    head, rest = text.split(BEGIN)
    DOC.write_text(head + BEGIN + "\n" + table(folders) + "\n" + END + rest.split(END)[1])


def shown(number, raw):
    """`raw` with its unit where the scaling is known, e.g. '1600 = 100 km/h'."""
    name, factor, offset, unit = SIGNALS.get(number, ("?", None, 0, ""))
    if factor is None or (factor, offset, unit) == (1, 0, ""):
        return f"{raw}"
    return f"{raw} = {round(raw * factor + offset, 3):g} {unit}"


def values(log):
    """{number: raw value or None} from CAR_LOG.TXT."""
    found = re.findall(r"signal (\d+) \(\d+ ms\) = (\d+|none)", log)
    return {int(n): None if v == "none" else int(v) for n, v in found}


def recording(text):
    """({number: [(ms, raw or None), ...]}) from CAR_REC.TXT; a last line cut off by a power loss is left out."""
    lines = text.replace("\r", "").split("\n")
    numbers, out = [], {}
    for line in lines[:-1]:
        cells = line.split(" ")
        if cells[0] == "ms":
            numbers = [int(n) for n in cells[1:]]
        elif len(cells) == len(numbers) + 1:
            for n, v in zip(numbers, cells[1:]):
                out.setdefault(n, []).append((int(cells[0]), None if v == "-" else int(v)))
    return out


def report(readback):
    lines = []
    for log in sorted(Path(readback).rglob("CAR_LOG.TXT")):
        for n, v in values(log.read_text(errors="replace")).items():
            lines.append(f"{n:4} {SIGNALS.get(n, ('?',))[0]:26} {'none' if v is None else shown(n, v)}")
    for rec in sorted(Path(readback).rglob("CAR_REC.TXT")):
        for n, rows in recording(rec.read_text(errors="replace")).items():
            have = [v for _, v in rows if v is not None]
            changes = sum(a != b for a, b in zip(have, have[1:]))
            seconds = (rows[-1][0] - rows[0][0]) / 1000 or 1
            what = f"{shown(n, min(have))} .. {shown(n, max(have))}, {changes / seconds:.1f} changes/s" if have else "none"
            lines.append(f"{n:4} {SIGNALS.get(n, ('?',))[0]:26} {len(have)}/{len(rows)} rows, {what}")
    return lines


if __name__ == "__main__":
    if sys.argv[1:] == ["list"]:
        print(",".join(map(str, SIGNALS)))
    elif sys.argv[1:] == ["list", "all"]:
        print(",".join(map(str, catalogue())))
    elif len(sys.argv) >= 3 and sys.argv[1] == "doc":
        write_doc(sys.argv[2:])
    elif len(sys.argv) == 3 and sys.argv[1] == "show":
        print("\n".join(report(sys.argv[2])))
    else:
        sys.exit(__doc__)
