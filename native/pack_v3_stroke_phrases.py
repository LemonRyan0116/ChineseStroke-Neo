"""Export bounded, traceable v3 multi-glyph stroke entries from frozen observed counts."""
import argparse
import gzip
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("v3", "strokes", "baseline_model", "out"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    with gzip.open(args.v3, "rt", encoding="utf-8") as file:
        checkpoint = json.load(file)
    codes = dict(line.split("\t") for line in args.strokes.read_text(encoding="utf-8").splitlines())
    legacy, simplified = set(), set()
    for line in args.baseline_model.read_text(encoding="utf-8").splitlines():
        fields = line.split("\t")
        if fields[0] == "P":
            legacy.add(fields[1])
        elif fields[0] == "S":
            simplified.add(fields[1])
    counts = checkpoint["shared"]["domain_words"]
    rows = []
    for word in sorted(checkpoint["lexicon"], key=lambda word: (-counts.get(word, 0), word)):
        if not (2 <= len(word) <= 6 and counts.get(word, 0) >= 8) or word in legacy:
            continue
        if not all(glyph in codes and glyph not in simplified for glyph in word):
            continue
        code = "".join(codes[glyph] for glyph in word)
        if len(code) > 64:
            continue
        rows.append((word, code, len(rows)))
        if len(rows) == 4096:
            break
    rows.sort(key=lambda row: (row[1], row[2]))
    args.out.write_bytes("".join(f"{word}\t{code}\t{rank}\n" for word, code, rank in rows).encode("utf-8"))
    print(f"{len(rows)} v3 phrases; {args.out.stat().st_size} bytes")


if __name__ == "__main__":
    main()
