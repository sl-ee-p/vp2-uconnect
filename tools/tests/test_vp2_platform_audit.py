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

    def test_parse_resource_fonts_synthetic(self):
        # Section 3 (fonts) with 2 font entries: 4-byte count + 2*(id, rel_off) + 2*24-byte headers
        rel0 = 4 + 2 * 8
        rel1 = rel0 + 24
        hdr0 = struct.pack("<IIIIII", 14, 256, 0x10, 0x18, 0, 0)
        hdr1 = struct.pack("<IIIIII", 22, 300, 0x14, 0x18, 0, 0)
        sec3 = struct.pack("<IIIII", 2, 0, rel0, 1, rel1) + hdr0 + hdr1
        off3 = 8 + 8
        blob = struct.pack("<IIII", 0x33, 1, 3, off3) + sec3
        fonts = vpa.parse_resource_fonts(blob)
        self.assertEqual(len(fonts), 2)
        self.assertEqual(fonts[0]["height"], 14)
        self.assertEqual(fonts[0]["num_glyphs"], 256)
        self.assertEqual(fonts[1]["height"], 22)
        self.assertEqual(fonts[1]["num_glyphs"], 300)

    def test_parse_wince_hive_synthetic(self):
        # Build a minimal valid WinCE MIKE ('EKIM') hive with HKLM\Test -> DWORD baud=3250000 + external SZ
        buf = bytearray(0x1000)
        buf[8:12] = b"EKIM"

        def add_rec(rtype, rec_id, payload):
            hdr = struct.pack("<III", (rtype << 28) | len(payload), 0, rec_id)
            pad = (-len(payload)) & 3
            buf.extend(hdr + payload + b"\x00" * pad)

        # Root 0xB: 7 DWORD slots (0x1C bytes), slot[1]=HKCU -> key 0x11, slot[2]=HKLM -> key 0x10
        add_rec(0xB, 0, struct.pack("<7I", 0, 0xC0000011, 0xC0000010, 0, 0, 0, 0))
        # Key 0x10: "Test", first_val = 0xD0000020
        kname = "Test".encode("utf-16le")
        add_rec(0xC, 0x10, struct.pack("<IIII", 0, 0, 0xD0000020, 4) + kname)
        add_rec(0xC, 0x11, struct.pack("<IIII", 0, 0, 0, 12) + "ControlPanel".encode("utf-16le"))
        # Value 0x20: inline DWORD "baud" = 3250000, next_val = 0xD0000021
        vname1 = "baud".encode("utf-16le")
        add_rec(0xD, 0x20, struct.pack("<IHHH", 0xD0000021, 4, 4, 4) + vname1 + struct.pack("<I", 3250000))
        # Value 0x21: external REG_SZ "dll" -> external record 0x30
        vname2 = "dll".encode("utf-16le")
        ext_val = "ssw_bthcsruart.dll\x00".encode("utf-16le")
        add_rec(0xD, 0x21, struct.pack("<IHHH", 0, 1, len(ext_val), 3) + vname2 + struct.pack("<I", 0xE0000030))
        # External payload record 0x30
        add_rec(0xE, 0x30, ext_val)

        res = vpa.parse_wince_hive(bytes(buf))
        self.assertEqual(res["key_count"], 2)
        self.assertEqual(res["value_count"], 2)
        self.assertEqual(res["external_hits"], 1)
        self.assertEqual(res["external_misses"], 0)
        self.assertEqual(res["keys"][0], ("HKCU\\ControlPanel", []))
        self.assertEqual(res["keys"][1][0], "HKLM\\Test")
        self.assertEqual(
            res["keys"][1][1],
            [("baud", "REG_DWORD", 3250000), ("dll", "REG_SZ", "ssw_bthcsruart.dll")],
        )


if __name__ == "__main__":
    unittest.main()
