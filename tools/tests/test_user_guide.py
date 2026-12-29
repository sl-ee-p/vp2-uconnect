"""docs/62 (Italian user guide): every text it quotes from the screen exists in the app, every message screen is explained, and
its pictures exist."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs" / "62-guida-vp2media.md"
# quoted, but not a text of the string tables
NOT_STRINGS = {"più avanti", "Indietro", "album sconosciuto", "1 di 4", "FM", "AM"}


def table(cs, name):
    """key constant -> (English, Italian) of MediaStrings / RadioStrings."""
    text = (ROOT / "media" / "core" / cs).read_text()
    body = re.search(r"string\[\] Table = new string\[\] \{(.*?)\n        \};", text[text.index(f"class {name}"):], re.S).group(1)
    return {k: (e, i) for k, e, i in re.findall(r'(\w+), "((?:[^"\\]|\\.)*)", "((?:[^"\\]|\\.)*)"', body)}


class Guide(unittest.TestCase):
    def setUp(self):
        self.doc = DOC.read_text()
        self.media, self.radio = table("MediaDisplay.cs", "MediaStrings"), table("RadioDisplay.cs", "RadioStrings")

    def test_quoted_texts_are_the_apps_own(self):
        italian = {i for t in (self.media, self.radio) for _, i in t.values()}
        italian |= set(re.findall(r'Lang\.It \? "([^"]+)"', (ROOT / "media" / "core" / "SavedTracks.cs").read_text()))
        quoted = set(re.findall(r"«([^»]+)»", self.doc)) - NOT_STRINGS
        self.assertGreater(len(quoted), 14)
        self.assertEqual(quoted - italian, set(), "texts the app does not have")

    def test_every_message_screen_is_explained(self):
        rows = {m for m in re.findall(r"^\| «([^»]+)»", self.doc, re.M)}
        for key in ("NoMedia", "BtIdle", "OtherSource", "OtherSourceRadio", "Waiting", "NoService", "UsbSilent", "BtLost", "UsbLost"):
            self.assertIn(self.media[key][1], rows, key)
        self.assertIn(self.radio["NoService"][1], rows)

    def test_pictures_and_links_exist(self):
        links = re.findall(r"\]\(([^)]+)\)", self.doc)
        self.assertGreater(len(links), 3)
        for l in links:
            self.assertTrue((DOC.parent / l).exists(), l)

    def test_buttons_and_bluetooth_are_as_the_app_has_them(self):
        """The guide says what the buttons and opening the app do: when that changes, so must the guide."""
        self.assertIn("CommandKinds = CommandKind.PlayPause | CommandKind.Skip | CommandKind.Source;", (ROOT / "src" / "MediaApp" / "Wiring.cs").read_text())
        self.assertIn("**I pulsanti** mettono in pausa", self.doc)
        self.assertIn("passa al Bluetooth da sola", self.doc)


if __name__ == "__main__":
    unittest.main()
