#!/usr/bin/env python3
"""The car's signals for the driving data screen (docs/65 §2.1): numbers, scaling and what is known of them.

  car_signals.py list                the signals below as the N,N,... list for `vp2shot.py car read:` / `rec:`
  car_signals.py show READBACK_DIR   what a run of Car.exe read: values with their unit, and per recorded signal its range
                                     and how often it changed
  car_signals.py changes READBACK_DIR   every change of the recorded signals in order of time, to set against what was done in the car; those that change
                                     all the time are only counted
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
    341: ("VehicleSpeed", 0.06353, 0, "km/h"),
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
    234: ("ShiftLeverPosition", 1, 0, ""),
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
PRIVATE = {*range(22, 34), 305, 307, 308, 309, 311, 317, *range(318, 323), *range(327, 335)}
NOTES = {
    100: "0.16 V a step (another project; 12.0 V engine off, 14.1 V running fits)",
    105: "5 mbar a step fits (990 mbar)",
    **{n: "digits of the consumption at this moment, km/l: 65 tens, 64 units, 66 tenths (INFERRED)" for n in (64, 65, 66)},
    103: "2 engine off, 0 or 1 or 2 running: meaning unknown",
    **{n: "parking sensors: 1 while they beep (DEVICE, drive of 27 Dec)" for n in (114, 115)},
    116: "parking sensors by its name (NSP); 0 so far",
    117: "parking sensors: 3 at rest, 0 in R (DEVICE 27 Dec)",
    **{n: "parking sensors, pause between two tones: 15 none, then 10 down to 1 the nearer it gets; left and right the same so far (DEVICE, drive of 27 Dec)" for n in (118, 119)},
    128: "battery lamp: 1 engine off, 0 running",
    130: "DNA: 0 Natural, 2 Dynamic, 3 All Weather (docs/67); follows the switch (DEVICE 27 Dec)",
    131: "Start&Stop: 1 on, 0 switched off with its button (DEVICE 27 Dec)",
    143: "0 in every recording, pedal pressed too",
    144: "brake pedal: 1 pressed (DEVICE 27 Dec)",
    **{n: "did not move with the brake pedal: not sent" for n in (145, 285, 362)},
    150: "0 off, 2 running",
    163: "driver's seat belt: 1 open, 0 fastened (DEVICE 27 Dec)",
    180: "air conditioning: 1 on; went off by itself at full throttle",
    186: "probably Start&Stop allowed: came at 66 °C on the drive of 27 Dec (INFERRED)",
    198: "1 engine off, 0 running",
    213: "distance: one step 10 m, back to 0 after 255; agrees with the trip computer (drive of 27 Dec)",
    215: "2: the panel's arrow to change up? (manual mode, INFERRED)",
    189: "handbrake: 1 on, 0 off (DEVICE 27 Dec)",
    191: "driver's door: 1 open (DEVICE 27 Dec)",
    192: "front passenger's door: 1 open (DEVICE 27 Dec)",
    193: "rear left door: 1 open (DEVICE 27 Dec)",
    194: "rear right door: 1 open (DEVICE 27 Dec)",
    195: "boot: 1 open (DEVICE 27 Dec)",
    196: "stayed 0 with the bonnet open: not sent (DEVICE 27 Dec)",
    188: "1 together with the low beam (DEVICE 27 Dec)",
    199: "1 key out, 4 key on",
    207: "follows the pedal; full scale unknown",
    214: "0.01 bar a step, INFERRED (docs/65 §2.9)",
    232: "TCT: 1 automatic, 0 manual mode (DEVICE 27 Dec)",
    233: "1-6 forward gears, 14 R, 15 P and N alike (DEVICE 27 Dec); for P take 234",
    234: "lever: 1 P, 2 R, 3 N, 4 D, 0 manual (DEVICE 27 Dec)",
    240: "comes with the brake pedal while the lever is in P (DEVICE 27 Dec)",
    258: "cruise control: 1 switched on (DEVICE 27 Dec)",
    260: "1 for some seconds after key on, together with message 394 / 519; the instrument panel says \"Far controllare candelette\" (OWNER 27 Dec)",
    264: "oil pressure lamp: 1 engine off, 0 running (DEVICE, drive of 27 Dec)",
    269: "3 compressor on, 2 off",
    291: "heated rear window: 1 on? (whole drive of 27 Dec)",
    273: "1 in R (DEVICE 27 Dec)",
    286: "low beam: 1 on (DEVICE 27 Dec)",
    287: "high beam: 1 on (DEVICE 27 Dec)",
    288: "1 together with the low beam; parking lights alone not seen (DEVICE 27 Dec)",
    289: "stayed 0 with the lights on: not sent",
    292: "right indicator: every blink; with 293 the hazard lights (DEVICE 27 Dec)",
    293: "left indicator: every blink; with 292 the hazard lights (DEVICE 27 Dec)",
    **{n: "trip computer, trip A" for n in (329, 330, 331)},
    328: "trip computer, trip A: 0.1 km/l a step",
    332: "trip computer, trip A: 0.1 km a step; 0 after its reset",
    333: "km to the service: goes down with every km of 311 (DEVICE, drive of 27 Dec)",
    334: "days to the service: one less after the car's midnight (DEVICE, drive of 27 Dec)",
    **{n: "messages of the instrument panel, one after the other: 366 / 369 = 388 / 258 (also with the key out), 385 / 518 (key on), 394 / 519 (glow plugs, with 260)" for n in (366, 369)},
    367: "the same number as 366",
    368: "colour of the message: 3 with 388, 2 with 385 and 394",
    270: "raw - 40 °C (another project; rises plausibly while driving)",
    280: "1.6 Nm a step, INFERRED, about 10 % either way; the engine's own friction is in it: 47 cold, 30 warm without load (docs/65 §2.11)",
    99: "0.5 °C, offset -40; this car's sensor is faulty (owner)",
    312: "km",
    337: "0 in every recording",
    338: "0.02 m/s² around 2048, measured (docs/65 §2.9)",
    339: "0.02 m/s² around 2048, left turn positive, measured",
    340: "0.00145 rad/s around 2048, left turn positive, measured",
    341: "0.06353 km/h, so that speed times time is the trip computer's distance; the factory's table says 0.0625, which is 1.65 % less (docs/65 §2.13)",
    271: "32 rpm",
    345: "0.0022 a step; l/h fits: within 1.5 % of the trip computer (drive of 27 Dec, docs/65 §2.13)",
    202: "probably %",
    **{n: "as 341" for n in (346, 347, 348, 349)},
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


def changes(readback, most=40):
    """Lines: the signals with more than `most` changes, then every change of the others by time."""
    names, busy, events = catalogue(), [], []
    for rec in sorted(Path(readback).rglob("CAR_REC.TXT")):
        for n, rows in recording(rec.read_text(errors="replace")).items():
            have = [r for r in rows if r[1] is not None]
            moved = [(b[0], n, a[1], b[1]) for a, b in zip(have, have[1:]) if a[1] != b[1]]
            if len(moved) > most:
                busy.append(f"{n:4} {names.get(n, '?'):28} {len(moved)} changes, {min(v for _, v in have)} .. {max(v for _, v in have)}")
            else:
                events += moved
    return busy + [f"{ms / 1000:7.1f} s {n:4} {names.get(n, '?'):28} {a} -> {b}" for ms, n, a, b in sorted(events)]


if __name__ == "__main__":
    if sys.argv[1:] == ["list"]:
        print(",".join(map(str, SIGNALS)))
    elif sys.argv[1:] == ["list", "all"]:
        print(",".join(map(str, catalogue())))
    elif len(sys.argv) >= 3 and sys.argv[1] == "doc":
        write_doc(sys.argv[2:])
    elif len(sys.argv) == 3 and sys.argv[1] == "show":
        print("\n".join(report(sys.argv[2])))
    elif len(sys.argv) == 3 and sys.argv[1] == "changes":
        print("\n".join(changes(sys.argv[2])))
    else:
        sys.exit(__doc__)
