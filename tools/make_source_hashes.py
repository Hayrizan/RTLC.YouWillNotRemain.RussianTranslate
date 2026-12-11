"""Generate public source hashes from a locally held, non-distributable game index."""

import argparse
import hashlib
import json
import re
from pathlib import Path


def normalize(source):
    return source.replace("\r\n", "\n").replace("\r", "\n").strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_index", type=Path, help="Private JSON source index")
    parser.add_argument("--output", type=Path, default=Path("localization/source-hashes.json"))
    args = parser.parse_args()
    index = json.loads(args.source_index.read_text(encoding="utf-8"))
    result = {}
    digests = set()
    for key, entry in index.items():
        source = entry["source"]
        if not source or normalize(source) != source:
            raise ValueError(f"Empty or unnormalized game text: {key}")
        digest = hashlib.sha256(source.encode("utf-8")).hexdigest()
        if digest in digests:
            raise ValueError(f"Duplicate game text: {key}")
        digests.add(digest)
        result[key] = {
            "sha256": digest,
            "newlines": source.count("\n"),
            "tags": re.findall(r"</?[A-Za-z][^>]*>", source),
            "occurrences": len(entry["locations"]),
        }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Generated {len(result)} source fingerprints: {args.output}")


if __name__ == "__main__":
    main()
