import hashlib
import json
import sys
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from build_catalog import compile_catalog  # noqa: E402


class CatalogTests(unittest.TestCase):
    def setUp(self):
        source = "Hello <b>world</b>"
        self.index = {
            "001": {
                "sha256": hashlib.sha256(source.encode()).hexdigest(),
                "newlines": 0,
                "tags": ["<b>", "</b>"],
                "occurrences": 2,
            }
        }

    def test_hash_based_translation(self):
        lookup, occurrences = compile_catalog(self.index, ["001\tПривет <b>мир</b>"])
        self.assertEqual(list(lookup.values()), ["Привет <b>мир</b>"])
        self.assertEqual(occurrences, 2)
        self.assertNotIn("Hello", json.dumps(lookup))

    def test_rejects_modified_markup(self):
        with self.assertRaisesRegex(ValueError, "Formatting changed"):
            compile_catalog(self.index, ["001\tПривет <i>мир</i>"])

    def test_rejects_modified_newline_count(self):
        with self.assertRaisesRegex(ValueError, "Changed newline count"):
            compile_catalog(self.index, ["001\tПривет\\n<b>мир</b>"])

    def test_rejects_duplicate_ids(self):
        with self.assertRaisesRegex(ValueError, "Duplicate or empty"):
            compile_catalog(self.index, ["001\tПривет <b>мир</b>"] * 2)

    def test_rejects_unknown_ids(self):
        with self.assertRaisesRegex(ValueError, "Unknown source ID"):
            compile_catalog(self.index, ["999\tПривет"])

    def test_real_catalog(self):
        index = json.loads((ROOT / "localization/source-hashes.json").read_text(encoding="utf-8"))
        lines = (ROOT / "localization/ru-lines.tsv").read_text(encoding="utf-8").splitlines()
        catalog, occurrences = compile_catalog(index, lines)
        self.assertEqual(len(catalog), len(index))
        self.assertEqual(occurrences, sum(e["occurrences"] for e in index.values()))


if __name__ == "__main__":
    unittest.main()
