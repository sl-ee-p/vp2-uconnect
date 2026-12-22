import struct
import unittest
import sys
import os

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import vp2_platform_audit as vpa


class TestVp2PlatformAudit(unittest.TestCase):
    def test_parse_resource_file_synthetic(self):
        # Build a synthetic 2-section resource.file
        sec0 = struct.pack("<I", 1) + b"\x00" * 12
        sec1 = struct.pack("<I", 18) + b"\x00" * 20
        off0 = 8 + 2 * 8
        off1 = off0 + len(sec0)
        blob = struct.pack("<IIIIII", 0x33, 2, 1, off0, 2, off1) + sec0 + sec1
        info = vpa.parse_resource_file(blob)
        self.assertEqual(info["version"], 0x33)
        self.assertEqual(info["section_count"], 2)
        self.assertEqual(info["sections"][0]["id"], 1)
        self.assertEqual(info["sections"][0]["top_count"], 1)
        self.assertEqual(info["sections"][1]["id"], 2)
        self.assertEqual(info["sections"][1]["top_count"], 18)

    def test_extract_hmi_tokens_synthetic(self):
        blob = b"\x00<(MorePlusAppMgrMain)\x00>(AudioSettings)\x00[SYS]evSkMorePlusApps\x00evSkSettingsBtAddDevice\x00"
        res = vpa.extract_hmi_tokens(blob)
        self.assertEqual(res["screens"], ["AudioSettings", "MorePlusAppMgrMain"])
        self.assertEqual(res["events"], ["[SYS]evSkMorePlusApps", "evSkSettingsBtAddDevice"])

    def test_parse_xip_regions_synthetic(self):
        va_base = 0x80640000
        romhdr_phys = 0x100
        romhdr_va = va_base + romhdr_phys
        buf = bytearray(0x400)
        # ECEC at offset 0x40 (file_offset = 0)
        buf[0x40:0x44] = b"ECEC"
        struct.pack_into("<II", buf, 0x44, romhdr_va, romhdr_phys)
        # Name string at 0x200
        name_off = 0x200
        buf[name_off:name_off + 7] = b"nk.exe\x00"
        # ROMHDR at 0x100
        struct.pack_into("<IIIII", buf, 0x100, 0x01000000, 0x02000000, va_base, va_base + 0x400, 1)
        struct.pack_into("<IIIIIIII", buf, 0x100 + 20, 0x81950000, 0x819C0000, 0x8C07E000, 0, 0, 0, 0, 0)
        # 1 TOCentry at 0x154
        struct.pack_into("<IIIIIIII", buf, 0x154, 0, 0, 0, 4096, va_base + name_off, 0, 0, 0)
        regs = vpa.parse_xip_regions(bytes(buf))
        self.assertEqual(len(regs), 1)
        self.assertEqual(regs[0]["va_base"], va_base)
        self.assertEqual(regs[0]["modules"], [("nk.exe", 4096)])


if __name__ == "__main__":
    unittest.main()
