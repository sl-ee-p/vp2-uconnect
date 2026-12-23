# 44 — Bootloaders, SWL Recovery, `DeleteFolder.exe`, and AutoLauncher Disassembly

> **Evidence note:** All findings below are **STATIC** ARM disassembly of `VP2_CO_12.00.24.01` binaries (`image_0001.bin`, `image_000b.bin`, `SSW_SWLMEDIADETECTOR.DLL`, `SSW_AUTOLAUNCHER.DLL`). **None of the bootloader fallback paths have been exercised on the owner's unit; do NOT rely on automatic recovery.** Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter provides exact instruction-level proof for four previously unresolved platform components: `SecBL` boot-failure fallback (`image_0001.bin`), SWL `DeleteFolder.exe` (`image_000b.bin`), the `192.168.1.100:50001` probe (`SSW_SWLMEDIADETECTOR.DLL`), and `SSW_AUTOLAUNCHER.DLL`.

---

## 1. Secure Bootloader (`image_0001.bin` / `image_000d.bin`) Fallback State Machine (**STATIC**)

`image_0001.bin` (458,752 B, VA base `0x80100000`, file offset `0x30`, `.data` copied `0x80160000` → `0x80200000`, `csz = 0x1a38`) is the primary/backup Secure Bootloader (`SecBL`).

### 1.1 Boot Failure Counter (`BL_get_nofBootfailure`, `0x80134cc8`–`0x80134d58`)
- Reads current subsystem ID (`[0x80201a40]`, `0` or `0x200`) and fetches the PIC-reported boot-failure counter byte from the PIC handshake struct at `0x80202698` (`+0x04` for subsystem `0`, `+0x06` for subsystem `0x200`).
- If the byte equals `0xFF` (`cmp r4, #255`), logs `"BL_get_nofBootfailure: Got 0xFF, setting ErrorCounter to zero..."` and resets `r4 = 0`.
- Helper functions at `0x80134df0` and `0x80134e24` inspect bits `0x02` and `0x01` of `[0x80202698 + 0x08]` (PIC startup reason flags, e.g., `ForcedSWL` / `ForcedTSW`).

### 1.2 Exact Fallback Escalation Function (`BL_FallbackEval`, `0x8015a9c4`–`0x8015ad70`)
Inputs: `r0 = origBootMode`, `r1 = nofBootFailure`.
1. **Level Computation (`0x8015a9e0`):** `lsr r5, r4, #1` → **`FallbackLevel = nofBootFailure >> 1`** (each fallback level spans **2** consecutive boot failures).
2. **Level Clamp (`0x8015aa20`–`0x8015aa54`):** Reads `max_fallback_level = *(uint8*)0x802001e4 = 5`. If `FallbackLevel > 5`, logs `"FallbackLevel exceeds maximum. Setting level back to %d"` and clamps `r5 = 5`.
3. **Exact 6 × 5 Fallback Table (`0x802001e8`, 20 bytes/row — `add r3, r5, r5, lsl #2; lsl #2`):**

| `FallbackLevel` (`r5`) | `nofBootFailure` | Col 0 (`+0x00`, `TSW=2`) | Col 1 (`+0x04`, `KernelNB0=3`) | Col 2 (`+0x08`, `EBOOT=0x63`) | **Col 3 (`+0x0C`, `STD=0` Main OS)** | Col 4 (`+0x10`, `SWL=1`) |
|---:|---|---|---|---|---|---|
| **0** | 0–1 | `0x02` (`TSW`) | `0x03` (`Kernel`) | `0x63` (`EBOOT`) | **`0x00` (`STD` — Main XIP `0x19`)** | `0x01` (`SWL` `0x0B`) |
| **1** | 2–3 | `0x00` (`STD`) | `0x00` (`STD`) | `0x00` (`STD`) | **`0x01` (`SWL` — SWL OS `0x0B`)** | `0x61` (`SWLB` `0x18`) |
| **2** | 4–5 | `0x01` (`SWL`) | `0x01` (`SWL`) | `0x01` (`SWL`) | **`0x61` (`SWLB` — Backup SWL `0x18`)** | `0x00` (`STD`) |
| **3** | 6–7 | `0x61` (`SWLB`) | `0x61` (`SWLB`) | `0x61` (`SWLB`) | **`0x00` (`STD` — Retry Main OS)** | `0x62` (`SLEEP`) |
| **4** | 8–9 | `0x00` (`STD`) | `0x00` (`STD`) | `0x00` (`STD`) | **`0x62` (`SLEEP` + save `BM_SWL`)** | `0x62` (`SLEEP`) |
| **5** | 10+ | `0x62` (`SLEEP`) | `0x62` (`SLEEP`) | `0x62` (`SLEEP`) | **`0x62` (`SLEEP` + save `BM_SWL`)** | `0x62` (`SLEEP`) |

4. **Missing-Image Auto-Advance (`0x8015ab54`–`0x8015acd0`):** For the candidate `BootMode`, `BL_FallbackEval` verifies whether its NOR image ID (`0x19`, `0x0B`, `0x18`, `0x0A`, `0x02`) exists via `0x801294ac`. If missing, it increments `FallbackLevel` and loops until a valid image is found or `BootMode == 0x62` (`SLEEP`).
5. **Sleep & Persist `BM_SWL` (`BL_ReqSleepCheck`, `0x8015ada4`–`0x8015ae58`):** When the resolved mode is `0x62` (`cmp r0, #98`), `SecBL` persists `BM_SWL` (`1`) into InfoLog (`0x8015b3b4`), prints `"Saved 'BM_SWL' in InfoLog."`, and calls `BL_request_sleep` (`0x80134e8c`) to put the unit to sleep via PIC SPI.

> **Verification Warning:** While the exact fallback escalation table above is **CONFIRMED STATIC** in `image_0001.bin`, we do **not** know statically which OS/user-mode failure conditions actually increment the PIC `nofBootFailure` counter (e.g., whether a hung `HS_VP2HMI` increments it via `NOH0` watchdog reset vs. booting cleanly enough to clear it). **Never rely on bootloader fallback as a recovery plan.**

---

## 2. Exact Behavior of `DeleteFolder.exe` in SWL OS (`image_000b.bin`) (**STATIC**)

Previously listed as **UNKNOWN** in [docs/18](18-storage-registry-and-persistence.md) §4 and [docs/24](24-evidence-and-unknowns.md) §3 ("whether `PLUG_*` survives a firmware re-flash"). Full disassembly of `DeleteFolder.exe` extracted from `image_000b.bin` (`wWinMain` at `0x11614`–`0x116e8`, helpers `0x113a4`, `0x11428`, `0x114b0`) proves its **entire** action list:

1. **Marks 7 Navigation Folders Read-Only (`0x11428` → `0x113a4`, `attr |= 0x01` from `[0x12060]`):**
   - `\MMC_Card\art` (`0x11120`)
   - `\MMC_Card\artwork` (`0x1113c`)
   - `\MMC_Card\content` (`0x11160`)
   - `\MMC_Card\Home_images` (`0x11184`)
   - `\MMC_Card\SceneRenderer` (`0x111b0`)
   - `\MMC_Card\sounds` (`0x111e0`)
   - `\MMC_Card\Speech` (`0x11204`)
2. **Recursively Deletes One Folder (`0x114b0` on `0x112ec`):**
   - **`\MMC_Card\Art\Cars`**
3. **Deletes One Legacy DLL (`0x11760` `DeleteFileW` on `0x11318`):**
   - **`\NAND Flash\WINDOWS\DABAPPDEVICEDRIVER_DTC.DLL`**

**Verdict (**STATIC**):** `DeleteFolder.exe` does **NOT** delete `\Applications\` or `PLUG_*` folders during a `12.00.24.01` update. However, fragment `4010140` executes `SET_CLEAN_HIVE_FLAG 1`, which wipes the live WinCE registry hive on next boot (after which AppManager re-imports `\Applications\AppsRegSave_1/2.reg`). Live re-flash behavior is not tested (Hard Rule #2).

---

## 3. Exact Origin of `192.168.1.100:50001` (`SSW_SWLMEDIADETECTOR.DLL`) (**STATIC + DEVICE**)

Inspection of `SSW_SWLMEDIADETECTOR.DLL` (24,064 B, hosted in `servicesd.exe` as `SMD0:`) proves the exact mechanism behind the live car Stage B2 TCP SYN (`192.168.1.2:49155 → 192.168.1.100:50001`):

- **Hardcoded Default Address:** `"192.168.1.100"`, registry overrides `ServerAddress`, `ServerPort`, `SMBEnable`, `SWL_SHARE`.
- **Protocol:** Connects via TCP to `192.168.1.100:50001` (`SWLInfoServer`), expects a remote SMB share name (`"SMD: Received sharename: %s"`), mounts the SMB share (`"SMD: SMB connected to %s/%s"`), checks `/Auto/EcuOrder.txt`, activates `SWL1:` (`\DRIVERS\SWL`), and triggers a software-loading update. If no server responds, logs `"SMD: No SWLInfoServer found, giving up"`.
- **USB Media Detection:** Independently watches `/Hard Disk` for `/Auto/EcuOrder.txt` (firmware), map updates, and tokens; can also issue `IOCTL_USB_BUS_RESET` on the USB host controller and display the SWL recovery screen via `ssw_SWLBasicGUI.dll`.
- **Operational Confirmation:** Directly justifies **Hard Rule #6** — never answer `192.168.1.100` or port `50001` on the phone companion.

---

## 4. `SSW_AUTOLAUNCHER.DLL` Internals (**STATIC + DEVICE**)

`SSW_AUTOLAUNCHER.DLL` (20,480 B, `ALA1:`, `Order = 4280`, hosted in dedicated `ssw_AutoLauncher.exe`, `ProcGroup 0x0020`):

- **Watched Mount Points:** Subscribes via `RequestDeviceNotifications` (`CreateMsgQueue`) for **`Hard Disk`** (USB) and **`Storage Card`** (PCMCIA/CF) attach/detach (`ALaunchDevDetach`).
- **Script Discovery:** Opens `<Mount>\AutoLaunch\Autolaunch.txt` (`"ALA: Valid Autolauncher medium attached."`).
- **Macro Expansion:** Reads/increments persistent counter file **`COUNT`** in `<Mount>\AutoLaunch\`, replacing **`%COUNT%`** in command lines with zero-padded 4-digit decimal (`"%s%04d%s"`).
- **Custom-IV SHA-256 Gate:** Contains standard SHA-256 round constants `K[0..63]` (`0x428a2f98` at file offset `0x1ef8`), while the standard FIPS 180-4 initial hash vector (`0x6a09e667…`) is **absent** — confirming Continental's custom IV (matching the verified `d00e2ff5…` digest for `CMD.EXE` in `tools/s2/autolaunch.py`).
- **Execution Model:** Validates each line's executable against its expected digest (`"ALA: Not allowed to launch '%S'!"`), launches via `CreateProcessW`, and blocks synchronously (`"ALA: Waiting for application to return..."`) before parsing the next line.
