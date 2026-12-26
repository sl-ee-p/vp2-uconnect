"""The unit's app-manager registry and \\Applications as A1 read them (2026-12-25), for rehearsals of src/AppReg under Mono: Mono keeps
HKLM below MONO_REGISTRY_PATH, one folder per key (lower case) with a values.xml."""
import base64
import os
import shutil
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


def compile_exe(out, *defines):
    r = subprocess.run(["mcs", "-define:" + ";".join(("REHEARSAL", *defines)), f"-out:{out}", str(ROOT / "src" / "AppReg" / "AppReg.cs")], capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stdout + r.stderr)
    return out


def proper(path):
    """Mono stores key names in lower case; the unit's files have them as they were made."""
    known = {k.lower(): k for k in ("Applications", "Application_Manifests", "UConnectApp", "VP2Media", "VP2Drive", "APP_PROG_ENTRIES", "APP_USER_ENTRIES", "APP_MANIFEST")}
    return "\\".join(known.get(k.lower(), k) for k in path.split("/"))


class FakeUnit:
    def __init__(self, folder):
        self.home = Path(folder)
        self.hklm = self.home / "reg" / "LocalMachine"
        self.apps = self.home / "Applications"
        (self.apps / "UConnectApp" / "PROG").mkdir(parents=True)
        (self.apps / "UConnectApp" / "PROG" / "UConnectApp.exe").write_bytes(b"live")
        for k in ("Applications", "Applications/UConnectApp", "Applications/UConnectApp/APP_PROG_ENTRIES", "Applications/UConnectApp/APP_USER_ENTRIES",
                  "Application_Manifests", "Application_Manifests/UConnectApp"):
            self.key(k, {})
        self.key(MANIFEST, LIVE)
        self.export("Applications", 1)
        self.export("Application_Manifests", 2)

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

    # ---- what AppManager does with it (CVTOAPPMANAGERDRV.DLL: 0x1002dbc0 export, 0x1002dd60 import, 0x10030170 old scheme, 0x1003ddd0 list)

    def text(self, path):
        """One key and everything below it, in the format of the unit's own files."""
        s = f"[HKEY_LOCAL_MACHINE\\{proper(path)}]\n"
        for n, v in self.values(path).items():
            s += f'"{n}"=' + (f"dword:{v:08x}" if isinstance(v, int) else f'"{v}"' if isinstance(v, str) else "hex:\\\n\t\t" + ",".join(f"{b:02x}" for b in v)) + "\n"
        return s + "\n" + "".join(self.text(path + "/" + k) for k in self.subkeys(path))

    def export(self, root, n):
        t = "ssw_RegistryAccessLib exported\n\n" + self.text(root) + "end ssw_RegistryAccessLib exported\n"
        (self.apps / f"AppsRegSave_{n}.reg").write_bytes(t.encode("utf-16-le"))

    def load(self, n):
        path = None
        for line in (self.apps / f"AppsRegSave_{n}.reg").read_bytes().decode("utf-16-le").replace("\\\n\t\t", "").split("\n"):
            if line.startswith("["):
                path = line[len("[HKEY_LOCAL_MACHINE\\"):-1].replace("\\", "/")
                self.key(path, {})
            elif line.startswith('"'):
                name, v = line[1:].split('"=', 1)
                v = int(v[6:], 16) if v.startswith("dword:") else v[1:-1] if v.startswith('"') else bytes(int(x, 16) for x in v[4:].split(","))
                self.key(path, {**self.values(path), name: v})

    def restart(self, backwards=False):
        """Shutdown and boot. Returns the applications AppManager then knows, name -> manifest; `backwards`: the other order of enumeration."""
        self.export("Applications", 1)                    # at shutdown the manifests are not saved
        return self.boot(backwards)

    def boot(self, backwards=False):
        shutil.rmtree(self.hklm, ignore_errors=True)       # the registry does not survive (seen 2026-12-25)
        self.load(1)
        self.load(2)
        moved = False
        for app in self.subkeys("Applications"):
            old = f"Applications/{app}/APP_MANIFEST"
            if (self.hklm / old.lower()).is_dir():
                self.key(f"Application_Manifests/{app}", {})
                self.key(f"Application_Manifests/{app}/APP_MANIFEST", self.values(old))
                shutil.rmtree(self.hklm / old.lower())
                moved = True
        if moved:
            self.export("Applications", 1)
            self.export("Application_Manifests", 2)
        manifests = sorted(self.subkeys("Application_Manifests"), reverse=backwards)
        return {m: self.values(f"Application_Manifests/{m}/APP_MANIFEST") for m in manifests[:len(self.subkeys("Applications"))]}
