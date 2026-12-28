"""Every link between the repository's own documents leads somewhere."""
import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class Links(unittest.TestCase):
    def test_no_dead_links(self):
        files = subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "*.md"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.split("\n")
        dead = []
        for f in (ROOT / name for name in files if name):
            if not f.exists():
                continue
            text = re.sub(r"```.*?```|`[^`\n]*`", "", f.read_text(errors="replace"), flags=re.S)
            for target in re.findall(r"\]\(([^)\s]+)\)", text):
                path = target.split("#")[0]
                if path and not re.match(r"[a-z]+:", path) and not (f.parent / path).exists():
                    dead.append(f"{f.relative_to(ROOT)}: {target}")
        self.assertEqual(dead, [])


if __name__ == "__main__":
    unittest.main()
