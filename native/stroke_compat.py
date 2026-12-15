"""Generate bounded input aliases from licensed CNS stroke sequences and component IDs."""

from collections import Counter
from zipfile import ZipFile

from cns_lexicon import position

MAX_ALIASES_PER_GLYPH = 4
MAX_ALIASES = 20000

# Component IDs come from CNS_component.txt. Digits use the provider's five-stroke order.
# The transformations are Neo input conventions, with the mobile-style choice first.
# 'edge' follows a component at the start/end of the CNS list; 'unique' requires one span.
RULES = (
    ("heart", ("259",), "424", ("442",), "edge"),
    ("water-side", ("277",), "444", ("441",), "edge"),
    ("sweet", ("358", "50", "15"), "122111355", ("122111345",), "unique"),
    ("cave", ("139", "50"), "44535", ("44534",), "unique"),
    ("finished", ("93",), "55", ("52",), "edge"),
    ("child", ("162",), "551", ("521",), "edge"),
    ("child-side", ("163",), "551", ("521",), "edge"),
    ("go", ("254",), "4134", ("454",), "unique"),
    ("learn-top", ("395", "54", "54", "72"), "3434321151145", ("3211343451145",), "unique"),
    ("grass", ("204",), "2112", ("122", "1212"), "edge"),
    ("grass-with-heavy", ("204", "480"), "2112", ("122", "1212"), "unique"),
    ("heavy", ("480",), "312511121", ("312511211",), "unique"),
    ("village-top", ("339", "429"), "414312511121", ("414312511211",), "unique"),
    ("mother", ("274",), "55441", ("55414",), "unique"),
    ("tooth", ("203",), "1553", ("1523",), "unique"),
    ("bend", ("142", "152", "80"), "51325252", ("51352252",), "unique"),
    ("hand-side", ("220",), "151", ("121",), "edge"),
    ("mound", ("166",), "552", ("52",), "edge"),
    ("green", ("178", "238"), "11213511", ("11212511",), "unique"),
    ("hook", ("10",), "5", ("2",), "whole"),
    ("nail", ("32",), "15", ("12",), "edge"),
    ("can", ("32", "119"), "12515", ("12512",), "unique"),
    ("small", ("159",), "534", ("234",), "edge"),
    ("water", ("275",), "5534", ("2534",), "edge"),
    ("hand", ("218",), "3115", ("3112",), "unique"),
    ("at", ("96",), "115", ("112",), "edge"),
    ("talent", ("116",), "153", ("123",), "edge"),
    ("inch", ("113",), "154", ("124",), "edge"),
    ("affair", ("452",), "12515115", ("12515112",), "unique"),
    ("contend", ("234", "263"), "34435115", ("34435112",), "unique"),
)


# These rules are evaluated after the beta.2 aliases so a new edit cannot displace one.
# Joining/separating the first strokes of 以 and 求 uses a specific component ID.
# The third stroke of the left-hand form is vertical in the alternate 有／冇 convention.
# The alternate walking radical uses one turn, and the alternate 戈 ends with a dot.
ADDITIONAL_RULES = (
    ("by-means-of", ("297",), "21434", ("5434",), "edge"),
    ("seek", ("427",), "1544344", ("1214344",), "edge"),
    ("left-hand-with-moon", ("23", "238"), "133511", ("132511",), "edge"),
    ("left-hand-with-opening", ("23", "40"), "1335", ("1325",), "edge"),
    ("walking", ("253",), "4554", ("454",), "edge"),
    ("heavy-side", ("481",), "312511121", ("312511211",), "edge"),
    ("halberd", ("202",), "1543", ("1534",), "edge"),
    ("give", ("89", "16", "10"), "5455", ("5452",), "edge"),
)


def find_span(components, code, signature, stroke, anchor):
    matches = [index for index in range(len(components)) if components[index:index + len(signature)] == signature]
    if len(matches) != 1:
        return None
    index = matches[0]
    if anchor == "whole":
        return 0 if components == signature and code == stroke else None
    if anchor == "edge":
        if index == 0 and code.startswith(stroke):
            return 0
        if index + len(signature) == len(components) and code.endswith(stroke):
            return len(code) - len(stroke)
        return None
    start = code.find(stroke)
    return start if start >= 0 and code.find(stroke, start + 1) < 0 else None


def stroke_edits(components, code, rules=RULES):
    result = []
    for name, signature, stroke, choices, anchor in rules:
        start = find_span(components, code, signature, stroke, anchor)
        if start is not None and all(start >= end or start + len(stroke) <= left for left, end, _, _ in result):
            result.append((start, start + len(stroke), choices, name))
    return sorted(result)


def apply_edits(code, changes, choice=0):
    for start, end, options, _ in reversed(changes):
        code = code[:start] + options[min(choice, len(options) - 1)] + code[end:]
    return code


def cns_aliases(directory, keyed_rows, to_neo):
    with ZipFile(directory / "Properties.zip") as archive:
        rows = (row.split("\t", 1) for row in archive.read("CNS_component.txt").decode("ascii").splitlines())
        components = {position(key): value for key, value in rows}
    result = []
    family_counts = Counter()
    for key, glyph, code in keyed_rows:
        parts = components.get(key)
        if not parts:
            continue
        parts = tuple(parts.split(","))
        edits = stroke_edits(parts, code)
        generated = []
        if edits:
            generated.append(apply_edits(code, edits))
            if any(len(choices) > 1 for _, _, choices, _ in edits):
                generated.append(apply_edits(code, edits, choice=1))
            # Also accept mixing the official and alternate conventions within a character.
            generated.extend(apply_edits(code, [edit]) for edit in edits)

        additional = stroke_edits(parts, code, ADDITIONAL_RULES)
        generated.extend(apply_edits(code, [edit]) for edit in additional)
        if additional:
            combined = sorted(edits + [edit for edit in additional
                if all(edit[0] >= end or edit[1] <= start for start, end, _, _ in edits)])
            generated.append(apply_edits(code, combined))
            if any(len(choices) > 1 for _, _, choices, _ in combined):
                generated.append(apply_edits(code, combined, choice=1))
        aliases = list(dict.fromkeys(alias for alias in generated if alias != code and 1 <= len(alias) <= 64))
        result.extend((glyph, alias.translate(to_neo)) for alias in aliases[:MAX_ALIASES_PER_GLYPH])
        family_counts.update(name for _, _, _, name in edits + additional)
    if len(result) > MAX_ALIASES:
        raise ValueError(f"Stroke-alias budget exceeded: {len(result):,} > {MAX_ALIASES:,}")
    print(f"CNS compatibility: {len(result):,} aliases for {len({glyph for glyph, _ in result}):,} glyphs")
    print("CNS compatibility component counts:", dict(sorted(family_counts.items())))
    return result
