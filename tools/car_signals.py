#!/usr/bin/env python3
"""The car's signals for the driving data screen (docs/65 §2.1): numbers, scaling and what is known of them.

  car_signals.py list                the signals below as the N,N,... list for `vp2shot.py car read:` / `rec:`
  car_signals.py show READBACK_DIR   what a run of Car.exe read: values with their unit, and per recorded signal its range
                                     and how often it changed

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
    214: ("BoostPressureIndication", 0.015, 0, "bar"),
    280: ("EngineTorque", None, 0, ""),
    143: ("ThrottlePosition", None, 0, ""),
    207: ("GasPedalPosition", None, 0, ""),
    208: ("GasPedalPositionValidData", 1, 0, ""),
    338: ("LongAcceleration", 0.01, -20.48, "m/s²"),
    339: ("LatAcceleration", 0.01, -20.48, "m/s²"),
    340: ("YawRate", None, 0, ""),
    337: ("LwsAngle", None, 0, ""),
    209: ("AYSStat", 1, 0, ""),
    210: ("AXSStat", 1, 0, ""),
    211: ("YRSStat", 1, 0, ""),
    270: ("EngineWaterTemp", None, 0, ""),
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
    elif len(sys.argv) == 3 and sys.argv[1] == "show":
        print("\n".join(report(sys.argv[2])))
    else:
        sys.exit(__doc__)
