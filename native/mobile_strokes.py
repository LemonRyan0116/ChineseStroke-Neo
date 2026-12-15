"""Read the attributed, pinned Conway Stroke Data snapshot."""

from collections import defaultdict
from hashlib import sha256

from cns_lexicon import TO_NEO


COMMIT = "9cc6aab87b41a7ffe81734520f2ae01a0fc898dc"
INPUTS = {
    "sequence-characters.txt": "1ce33d824df88505c78ef3c22991eeeee1581fa6be1b6aac0b4ef95ad72c7369",
    "ranking-traditional.txt": "77b71894b1f9188582382d4729e9a7c92ecf628299f89daa2cf632eb804c72b1",
}
NOTICE = (
    "\nConway Stroke Data, copyright 2021–2026 Conway (@yawnoc). "
    "Neo selects a bounded set of sequences, converts digits to Neo keys and filters duplicates. "
    "Sequence data: CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). "
    "Traditional ranking used for selection: CC0 1.0. "
    f"Snapshot: https://github.com/stroke-input/stroke-input-data/tree/{COMMIT}\n"
)
MAX_MOBILE_ALIASES = 12000
MAX_PER_GLYPH = 4


def read_conway(directory, is_han):
    sources = {}
    for name, expected in INPUTS.items():
        content = (directory / name).read_bytes()
        if sha256(content).hexdigest() != expected:
            raise ValueError(f"Unexpected Conway snapshot: {name}")
        sources[name] = [line for line in content.decode("utf-8").splitlines()
                         if line and not line.startswith("#")]
    codes = defaultdict(set)
    for line in sources["sequence-characters.txt"]:
        digits, glyphs = line.split("\t")
        if not 1 <= len(digits) <= 64 or set(digits) - set("12345"):
            raise ValueError(f"Unexpected stroke sequence: {digits}")
        code = digits.translate(TO_NEO)
        for glyph in glyphs:
            if is_han(glyph):
                codes[glyph].add(code)
    ranked = tuple(dict.fromkeys(glyph for line in sources["ranking-traditional.txt"]
                                for glyph in line if is_han(glyph)))
    return codes, ranked


def mobile_aliases(directory, keyed_rows, aliases, is_han, diversify=False):
    codes, ranked = read_conway(directory, is_han)
    primary = {glyph: digits.translate(TO_NEO) for _, glyph, digits in keyed_rows}
    known = defaultdict(set)
    for glyph, code in aliases:
        known[glyph].add(code)
    # Prefer common traditional characters, then the CNS first plane.
    eligible = dict.fromkeys((*ranked, *(glyph for key, glyph, _ in keyed_rows if key[0] == 1)))
    result = []
    for glyph in eligible:
        if glyph not in primary or glyph not in codes:
            continue
        canonical = primary[glyph]
        choices = codes[glyph] - known[glyph] - {canonical}
        ordered = sorted((code for code in choices if len(code) >= 3), key=lambda code: (
            abs(len(code) - len(canonical)), code))
        selected = ordered[:MAX_PER_GLYPH]
        if diversify:
            anchors = {code[:3] for code in (known[glyph] | {canonical} | set(selected))}
            extra = min((code for code in ordered if len(code) >= 5 and code[:3] not in anchors),
                        key=lambda code: (len(code), code), default=None)
            if extra:
                selected.append(extra)
        result.extend((glyph, code) for code in selected)
    if len(result) > MAX_MOBILE_ALIASES:
        raise ValueError(f"Mobile alias budget exceeded: {len(result):,} > {MAX_MOBILE_ALIASES:,}")
    return result
