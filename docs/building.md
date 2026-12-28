# Building the apps

Everything is built on Linux with Mono. The compiler needs the .NET assemblies of the radio's own software as references. They are proprietary, so you have to take
them from a copy of the software package 12.00.24.01 that you obtained yourself.

## What you need

- `mono`, `mcs` and `monodis`, with `libgdiplus` and `libmono-system-drawing4.0-cil`; Python 3.11 or later; `ffmpeg`
- For the screen pictures: Node 20, and `npm install --prefix /tmp/pw playwright-core@1.57.0` with a Chromium
- For the DNA animations, only if you want to render them again: Blender 4.5 ([70](70-dna-popups.md))
- The reference assemblies (`GAC_*.DLL`) in `~/research/vp2/phaseZ/refs/`. `tools/wince_xip_extract.py` lists and unpacks the files of the package's images. How the package is
  organised: [19](19-firmware-and-update-architecture.md)

## Building

```
media/build_mockups.sh            # icons and pictures (once)
python3 tools/build_media_app.py  # VP2Media
python3 tools/build_drive_app.py  # VP2Drive
python3 tools/make_release.py     # the two USB sticks, as folders and ZIP files, in ~/research/vp2/release
```

## Testing

```
media/run_tests.sh                                # the logic of MEDIA, no radio files needed
media/drive/build.sh                              # the logic of DRIVE, no radio files needed
python3 -m unittest discover -s tools/tests       # tools and installer; what needs the radio's files is skipped without them
```

## The installer

`tools/make_release.py` makes two sticks. AutoLauncher works through `Autolaunch.txt` from top to bottom and waits for each program ([44](44-bootloaders-swl-recovery-and-autolauncher.md) §4):

1. `UnitMedia.exe` and `UnitDrive.exe` (`src/AppReg`) each install, update or remove one app, or leave it alone if the same files are already there.
2. `Finish.exe` (`src/Finish`) writes `RESULT.txt` and restarts the radio, but only if an app was added or removed. A stick that stays plugged in therefore can't restart it again and again.

If two runs in a row die halfway, the installer doesn't try a third time.

It is rehearsed against a simulated registry (`tools/fake_registry.py`), including power cuts in the middle of a step.

## Where things are

| Folder | What is in it |
|---|---|
| `src/MediaApp`, `src/DriveApp`, `src/Common` | The two apps as they run on the radio |
| `media/core`, `media/drive/core` | Their logic and layout, which also run off the car |
| `src/AppReg`, `src/Finish` | The installer |
| `src/*Probe`, `src/Drive`, `src/ProcTool` | Small test programs used to find out how the radio behaves |
| `src/PluginKit`, `src/HelloApp`, `src/HelloNav` | Plugins for Uconnect LIVE ([guide](02-plugin-guide.md)) |
| `navlink`, `android/VP2Companion` | Navigation from the phone over Bluetooth: protocol and Android app, an experiment that is on hold |
| `tools` | Build scripts, stick builders, firmware analysis ([list](../tools/README.md)) |
