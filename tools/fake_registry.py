"""The unit's app-manager registry and \\Applications as A1 read them (2026-12-25), for rehearsals of src/AppReg under Mono: Mono keeps
HKLM below MONO_REGISTRY_PATH, one folder per key (lower case) with a values.xml."""
import base64
import os
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIVE = {"ExtendedInit": 255, "StartTimeout": 120, "AutoStartPriority": 50, "AppSCPosition": 1, "AppSCLabel": bytes([1, 99, 0, 0]), "CategoryID": 1,
        "AppLabel": b"\x01\x63" + "Uconnect LIVE\0".encode("utf-16-le"), "ConflictingApps": bytes(320), "RequiredMIPS": 0x13,
        "RequiredFlash": 0x2710, "RequiredRAM": 0x4A38, "RunstateOnShutdown": 0, "EntryVisibleByUser": 1, "StartAllowedWhileCarInMotion": 1,
        "StoppableByUser": 0, "StartableByUser": 1, "AutoStart": 1, "DeinstallByUser": 0, "InstallByUser": 0, "RequiredCoutryCode": "*",
        "RequiredCarline": "*", "RequiredBrand": "*", "RequiredManufacturer": "FGA", "RequiredFirmware": "8.0.44.1", "Version": 0x143E,
        "AppBIPID": b'UConnect\0App"' + bytes(5), "AppSWI": b"a35", "AppID": 0}
MANIFEST = "Application_Manifests/UConnectApp/APP_MANIFEST"


def compile_exe(out):
    r = subprocess.run(["mcs", "-define:REHEARSAL", f"-out:{out}", str(ROOT / "src" / "AppReg" / "AppReg.cs")], capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stdout + r.stderr)
    return out


class FakeUnit:
    def __init__(self, folder):
        self.home = Path(folder)
        self.hklm = self.home / "reg" / "LocalMachine"
        self.apps = self.home / "Applications"
        (self.apps / "UConnectApp" / "PROG").mkdir(parents=True)
        (self.apps / "UConnectApp" / "PROG" / "UConnectApp.exe").write_bytes(b"live")
        for n in (1, 2):
            (self.apps / f"AppsRegSave_{n}.reg").write_bytes(f"saved {n} UConnectApp".encode("utf-16-le"))
        for k in ("Applications", "Applications/UConnectApp", "Applications/UConnectApp/APP_PROG_ENTRIES", "Applications/UConnectApp/APP_USER_ENTRIES",
                  "Application_Manifests", "Application_Manifests/UConnectApp"):
            self.key(k, {})
        self.key(MANIFEST, LIVE)

    def key(self, path, values):
        d = self.hklm / path.lower()
        d.mkdir(parents=True, exist_ok=True)
        x = ET.Element("values")
        for n, v in values.items():
            e = ET.SubElement(x, "value", name=n, type="int" if isinstance(v, int) else "string" if isinstance(v, str) else "bytearray")
            e.text = base64.b64encode(v).decode() if isinstance(v, bytes) else str(v)
        ET.ElementTree(x).write(d / "values.xml")

    def values(self, path):
        f = self.hklm / path.lower() / "values.xml"
        if not f.exists():
            return {}
        read = {"int": int, "string": lambda s: s or "", "bytearray": lambda s: base64.b64decode(s or "")}
        return {e.get("name"): read[e.get("type")](e.text) for e in ET.parse(f).getroot()}

    def subkeys(self, path):
        d = self.hklm / path.lower()
        return sorted(p.name for p in d.iterdir() if p.is_dir()) if d.is_dir() else []

    def run(self, exe, out, *args, **env):
        e = dict(os.environ, MONO_REGISTRY_PATH=str(self.home / "reg"), FAKE_APPS=str(self.apps), HOME=str(self.home), **env)
        return subprocess.run(["mono", str(exe), str(out), *map(str, args)], env=e, capture_output=True, text=True, timeout=60).returncode
