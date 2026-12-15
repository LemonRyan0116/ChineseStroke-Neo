"""Build bounded completion rows from the frozen v3 training vocabulary."""
import argparse
from collections import defaultdict
from pathlib import Path

from pack_language_v3 import read


def generate(artifact):
    shared = artifact["shared"]
    counts = shared["domain_words"]
    han = set(shared["char_inventory"])
    rows = defaultdict(dict)
    for word in artifact["lexicon"]:
        count = counts.get(word, 0)
        if count < 8 or not 2 <= len(word) <= 6 or not set(word) <= han:
            continue
        for length in range(1, min(2, len(word) - 1) + 1):
            prefix, suffix = word[:length], word[length:]
            rows[prefix][suffix] = count
            # A matching initial glyph can be selected independently of the rest.
            # Aggregate observed counts from lexical completions sharing that glyph.
    for prefix, suffixes in rows.items():
        mass = defaultdict(int)
        for suffix, count in suffixes.items():
            mass[suffix[0]] += count
        glyphs = sorted(mass, key=lambda glyph: (-mass[glyph], glyph))[:8]
        terms = sorted((suffix for suffix in suffixes if len(suffix) > 1),
                       key=lambda suffix: (-suffixes[suffix], suffix))[:4]
        # An established two-glyph completion is also a whole lexical continuation.
        # Alternate one-glyph and multi-glyph routes to reserve space for both.
        ranked = []
        for index, glyph in enumerate(glyphs):
            ranked.append(glyph)
            if index < len(terms):
                ranked.append(terms[index])
        yield prefix, ranked, sum(suffixes.values())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("v3", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = sorted(generate(read(args.v3)), key=lambda row: (-row[2], row[0]))[:4096]
    with args.output.open("w", encoding="utf-8", newline="\n") as out:
        for prefix, ranked, _ in sorted(rows):
            out.write(prefix + "\t" + "\t".join(ranked) + "\n")
    print(f"{len(rows)} rows; {args.output.stat().st_size} bytes")


if __name__ == "__main__":
    main()
