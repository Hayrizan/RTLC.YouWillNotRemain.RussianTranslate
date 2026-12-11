"""Validate the translation catalog and build a source-text-free runtime lookup."""

import argparse
import json
import re
from pathlib import Path


MENU_EXTRA_NEWLINES = {"003": 4, "012": 3}
TAG_PATTERN = re.compile(r"</?[A-Za-z][^>]*>")
SHA256_PATTERN = re.compile(r"[0-9a-f]{64}")


def compile_catalog(index, lines, allow_partial=False):
    catalog = {}
    seen = set()
    occurrences = 0

    for line_number, line in enumerate(lines, start=1):
        if not line:
            continue
        if "\t" not in line:
            raise ValueError(f"Line {line_number} is not a TSV entry")
        key, translation = line.split("\t", 1)
        if key not in index:
            raise ValueError(f"Unknown source ID {key} at line {line_number}")
        if key in seen or not translation.strip():
            raise ValueError(f"Duplicate or empty translation: {key}")

        entry = index[key]
        fingerprint = entry["sha256"]
        if not SHA256_PATTERN.fullmatch(fingerprint) or fingerprint in catalog:
            raise ValueError(f"Invalid or duplicate SHA-256: {key}")

        translation = translation.replace(r"\n", "\n")
        if translation.count("\n") != entry["newlines"] + MENU_EXTRA_NEWLINES.get(key, 0):
            raise ValueError(f"Changed newline count: {key}")
        if TAG_PATTERN.findall(translation) != entry["tags"]:
            raise ValueError(f"Formatting changed: {key}")

        catalog[fingerprint] = translation
        seen.add(key)
        occurrences += entry["occurrences"]

    missing = sorted(index.keys() - seen)
    if missing and not allow_partial:
        raise ValueError(f"Untranslated entries: {', '.join(missing)}")
    return catalog, occurrences


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--allow-partial", action="store_true")
    args = parser.parse_args()
    base = Path(__file__).resolve().parent
    folder = base / "localization"
    index = json.loads((folder / "source-hashes.json").read_text(encoding="utf-8"))
    lines = (folder / "ru-lines.tsv").read_text(encoding="utf-8").splitlines()
    catalog, occurrences = compile_catalog(index, lines, args.allow_partial)
    out = base / "obj" / "ru.json"
    out.parent.mkdir(exist_ok=True)
    out.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"{len(catalog)} translations for {occurrences} text occurrences")


if __name__ == "__main__":
    main()
